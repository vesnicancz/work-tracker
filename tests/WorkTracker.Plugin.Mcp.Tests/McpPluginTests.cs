using System.Net;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Moq;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Plugin.Mcp.Tests;

public sealed class McpPluginTests : IAsyncLifetime
{
	private const string Token = "0123456789abcdef";
	private const string Initialize = """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""";
	private const string Initialized = """{"jsonrpc":"2.0","method":"notifications/initialized"}""";

	private readonly int _port = FindFreePort();
	private readonly Mock<IRemoteControlHost> _host = new();
	private readonly HttpClient _http = new();
	private readonly McpPlugin _plugin = new(NullLogger<McpPlugin>.Instance);

	private static CancellationToken TestToken => TestContext.Current.CancellationToken;

	private Uri Endpoint => new($"http://localhost:{_port}/mcp");

	public ValueTask InitializeAsync() => ValueTask.CompletedTask;

	public async ValueTask DisposeAsync()
	{
		await _plugin.DisposeAsync();
		_http.Dispose();
	}

	private static int FindFreePort()
	{
		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		return ((IPEndPoint)listener.LocalEndpoint).Port;
	}

	private Dictionary<string, string> Configuration(bool allowSubmission = false, bool allowDestructive = false, bool allowManaging = false) => new()
	{
		["port"] = _port.ToString(),
		["access_token"] = Token,
		["allow_worklog_submission"] = allowSubmission.ToString(),
		["allow_destructive_changes"] = allowDestructive.ToString(),
		["allow_managing_favorites_and_rules"] = allowManaging.ToString()
	};

	[Fact]
	public async Task AccessToken_DefaultIsRandomAndValid()
	{
		string GetDefault() => _plugin.GetConfigurationFields().Single(f => f.Key == "access_token").DefaultValue!;
		var token = GetDefault();

		GetDefault().Should().NotBe(token);
		var configuration = Configuration();
		configuration["access_token"] = token;
		(await _plugin.ValidateConfigurationAsync(configuration, TestToken)).IsValid.Should().BeTrue();
	}

	[Fact]
	public void ConnectionDetails_ContainUrlAndHeader()
	{
		_plugin.GetConnectionDetails(Configuration()).Should().BeEquivalentTo(
		[
			new PluginConnectionDetail("URL (Streamable HTTP)", Endpoint.ToString()),
			new PluginConnectionDetail("HTTP header (Authorization)", $"Authorization: Bearer {Token}", IsSecret: true)
		]);
	}

	[Fact]
	public void ConnectionDetails_WithoutToken_ContainOnlyUrl()
	{
		_plugin.GetConnectionDetails(new Dictionary<string, string>()).Should().ContainSingle()
			.Which.Value.Should().Be("http://localhost:47821/mcp");
	}

	private async Task AttachAsync(bool allowSubmission = false, bool allowDestructive = false, bool allowManaging = false)
	{
		(await _plugin.InitializeAsync(Configuration(allowSubmission, allowDestructive, allowManaging), TestToken)).Should().BeTrue();
		await _plugin.AttachAsync(_host.Object, TestToken);
	}

	private Task<McpClient> ConnectAsync()
	{
		var transport = new HttpClientTransport(new HttpClientTransportOptions
		{
			Endpoint = Endpoint,
			TransportMode = HttpTransportMode.StreamableHttp,
			AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {Token}" }
		});
		return McpClient.CreateAsync(transport, cancellationToken: TestToken);
	}

	private async Task<HttpStatusCode> SendAsync(Action<HttpRequestMessage>? change = null, string body = Initialize)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
		request.Content = new StringContent(body, Encoding.UTF8, "application/json");
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
		request.Headers.Accept.ParseAdd("application/json, text/event-stream");
		change?.Invoke(request);
		using var response = await _http.SendAsync(request, TestToken);
		return response.StatusCode;
	}

	private static string TextOf(CallToolResult result) => result.Content.OfType<TextContentBlock>().Single().Text;

	private async Task<CallToolResult> CallAsync(string tool, Dictionary<string, object?> arguments)
	{
		await using var client = await ConnectAsync();
		return await client.CallToolAsync(tool, arguments, cancellationToken: TestToken);
	}

	[Fact]
	public async Task Request_OverANetworkAddress_IsForbiddenDespiteTheToken()
	{
		Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere the listener is bound to the loopback address only");
		var address = NetworkInterface.GetAllNetworkInterfaces()
			.Where(n => n.OperationalStatus == OperationalStatus.Up)
			.SelectMany(n => n.GetIPProperties().UnicastAddresses)
			.Select(a => a.Address)
			.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a));
		Assert.SkipWhen(address == null, "The computer has no network address");
		await AttachAsync();

		var status = await SendAsync(r =>
		{
			r.RequestUri = new UriBuilder(Endpoint) { Host = address!.ToString() }.Uri;
			r.Headers.Host = Endpoint.Authority;
		});

		status.Should().Be(HttpStatusCode.Forbidden);
	}

	[Fact]
	public void PublicConstructor_IsTheOnlyOneThePluginLoaderCanUse()
	{
		typeof(McpPlugin).GetConstructors().Should().ContainSingle()
			.Which.GetParameters().Should().ContainSingle();
	}

	[Fact]
	public async Task Initialize_WithoutToken_Fails()
	{
		(await _plugin.InitializeAsync(new Dictionary<string, string>(), TestToken)).Should().BeFalse();
	}

	[Fact]
	public async Task Initialize_DoesNotListen()
	{
		// The CLI initializes plugins too, and must not start listening
		await _plugin.InitializeAsync(Configuration(), TestToken);

		await this.Invoking(t => t.SendAsync()).Should().ThrowAsync<HttpRequestException>();
	}

	[Fact]
	public async Task Attach_Twice_KeepsServing()
	{
		await AttachAsync();
		await _plugin.AttachAsync(_host.Object, TestToken);

		(await SendAsync()).Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task Shutdown_StopsListening()
	{
		await AttachAsync();

		await _plugin.ShutdownAsync();

		await this.Invoking(t => t.SendAsync()).Should().ThrowAsync<HttpRequestException>();
	}

	[Fact]
	public async Task Attach_PortTaken_SaysWhichOne()
	{
		using var other = new HttpListener();
		other.Prefixes.Add($"http://localhost:{_port}/");
		other.Start();

		await this.Invoking(t => t.AttachAsync()).Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{_port}*");
	}

	[Fact]
	public async Task Request_IsAnswered()
	{
		await AttachAsync();

		(await SendAsync()).Should().Be(HttpStatusCode.OK);
		(await SendAsync(body: Initialized)).Should().Be(HttpStatusCode.Accepted);
		(await SendAsync(r => r.Headers.Add("Origin", "http://localhost:3000"))).Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task Request_ThatIsWrong_IsRejected()
	{
		await AttachAsync();

		(await SendAsync(r => r.Headers.Authorization = null)).Should().Be(HttpStatusCode.Unauthorized);
		(await SendAsync(r => r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "wrong"))).Should().Be(HttpStatusCode.Unauthorized);
		(await SendAsync(r => r.Headers.Add("Origin", "https://example.com"))).Should().Be(HttpStatusCode.Forbidden);
		(await SendAsync(r => r.RequestUri = new Uri(Endpoint, "/other"))).Should().Be(HttpStatusCode.NotFound);
		(await SendAsync(r => r.Headers.Accept.Clear())).Should().Be(HttpStatusCode.NotAcceptable);
		(await SendAsync(body: "{")).Should().Be(HttpStatusCode.BadRequest);
		(await SendAsync(r =>
		{
			r.Method = HttpMethod.Get;
			r.Content = null;
		})).Should().Be(HttpStatusCode.MethodNotAllowed);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Tools_IncludeSubmissionOnlyWhenAllowed(bool allowed)
	{
		await AttachAsync(allowed);
		await using var client = await ConnectAsync();

		var tools = await client.ListToolsAsync(cancellationToken: TestToken);

		tools.Should().HaveCount(allowed ? 14 : 13);
		tools.Any(t => t.Name == "submit_worklogs").Should().Be(allowed);
		client.ServerInstructions.Should().NotBeNullOrEmpty();
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Tools_IncludeDeletingAndChangingTimesOnlyWhenAllowed(bool allowed)
	{
		await AttachAsync(allowDestructive: allowed);
		await using var client = await ConnectAsync();

		var tools = await client.ListToolsAsync(cancellationToken: TestToken);

		tools.Should().HaveCount(allowed ? 14 : 13);
		tools.Any(t => t.Name == "delete_work_entry").Should().Be(allowed);
		var update = tools.Single(t => t.Name == "update_work_entry").JsonSchema.GetProperty("properties");
		update.TryGetProperty("start", out _).Should().Be(allowed);
		update.TryGetProperty("end", out _).Should().Be(allowed);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Tools_IncludeManagingFavoritesAndTicketRulesOnlyWhenAllowed(bool allowed)
	{
		await AttachAsync(allowManaging: allowed);
		await using var client = await ConnectAsync();

		var tools = await client.ListToolsAsync(cancellationToken: TestToken);

		tools.Should().HaveCount(allowed ? 18 : 13);
		foreach (var name in new[] { "add_favorite", "update_favorite", "remove_favorite", "set_ticket_rule", "remove_ticket_rule" })
		{
			tools.Any(t => t.Name == name).Should().Be(allowed, name);
		}

		tools.Select(t => t.Name).Should().Contain(["get_favorites", "list_ticket_rules"], "reading needs no switch");
		tools.Any(t => t.Name == "delete_work_entry").Should().BeFalse("deleting entries has a switch of its own");
	}

	[Theory]
	[InlineData(false, "once the user turns on \"Allow managing favorites and ticket rules\" in the settings of its MCP plugin")]
	[InlineData(true, "update_favorite")]
	public async Task GetFavorites_SaysHowFavoritesChange(bool allowed, string expected)
	{
		await AttachAsync(allowManaging: allowed);
		await using var client = await ConnectAsync();

		var tools = await client.ListToolsAsync(cancellationToken: TestToken);

		tools.Single(t => t.Name == "get_favorites").Description.Should().Contain(expected);
	}

	[Theory]
	[InlineData(false, "once the user turns on \"Allow managing favorites and ticket rules\" in the settings of its MCP plugin")]
	[InlineData(true, "set_ticket_rule and remove_ticket_rule change them")]
	public async Task ListTicketRules_SaysHowRulesChange(bool allowed, string expected)
	{
		await AttachAsync(allowManaging: allowed);
		await using var client = await ConnectAsync();

		var tools = await client.ListToolsAsync(cancellationToken: TestToken);

		tools.Single(t => t.Name == "list_ticket_rules").Description.Should().Contain(expected);
	}

	[Fact]
	public async Task GetFavorites_ReturnsThemWithTheirIds()
	{
		var id = Guid.Parse("3f2504e0-4f89-41d3-9a0c-0305e82c3301");
		_host.Setup(h => h.GetFavorites()).Returns([new RemoteFavorite(id, "Support", "PROJ-2", null, true)]);
		await AttachAsync();

		var result = await CallAsync("get_favorites", []);

		var favorite = JsonDocument.Parse(TextOf(result)).RootElement[0];
		favorite.GetProperty("id").GetGuid().Should().Be(id);
		favorite.GetProperty("name").GetString().Should().Be("Support");
		favorite.GetProperty("showAsTemplate").GetBoolean().Should().BeTrue();
	}

	[Fact]
	public async Task ListTicketRules_NamesTheMatch()
	{
		_host.Setup(h => h.GetTicketRules()).Returns(
			[new RemoteTicketRule(RemoteTicketRuleMatch.Contains, "Standup", "ARCH-42"), new RemoteTicketRule(RemoteTicketRuleMatch.Exact, "New Core status", "ITO-55")]);
		await AttachAsync();

		var result = await CallAsync("list_ticket_rules", []);

		var rules = JsonDocument.Parse(TextOf(result)).RootElement;
		rules[0].GetProperty("match").GetString().Should().Be("Contains");
		rules[0].GetProperty("text").GetString().Should().Be("Standup");
		rules[1].GetProperty("match").GetString().Should().Be("Exact");
		rules[1].GetProperty("ticketId").GetString().Should().Be("ITO-55");
	}

	[Fact]
	public async Task AddFavorite_PassesTheValuesAndReturnsTheFavoriteWithItsId()
	{
		var id = Guid.NewGuid();
		_host
			.Setup(h => h.AddFavoriteAsync("Support", "PROJ-2", null, false, 1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteFavorite>.Success(new RemoteFavorite(id, "Support", "PROJ-2", null, false)));
		await AttachAsync(allowManaging: true);

		var result = await CallAsync("add_favorite", new() { ["name"] = "Support", ["ticketId"] = "PROJ-2", ["position"] = 1 });

		result.IsError.Should().NotBe(true);
		JsonDocument.Parse(TextOf(result)).RootElement.GetProperty("id").GetGuid().Should().Be(id);
	}

	[Fact]
	public async Task UpdateFavorite_PassesOnlyWhatIsGiven()
	{
		var id = Guid.NewGuid();
		_host
			.Setup(h => h.UpdateFavoriteAsync(id, new RemoteFavoriteChanges(null, "", null, null, 2), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteFavorite>.Success(new RemoteFavorite(id, "Support", null, "Helping out", false)));
		await AttachAsync(allowManaging: true);

		var result = await CallAsync("update_favorite", new() { ["id"] = id.ToString(), ["ticketId"] = "", ["position"] = 2 });

		result.IsError.Should().NotBe(true);
		TextOf(result).Should().Contain("Helping out");
	}

	[Fact]
	public async Task RemoveFavorite_PassesTheIdAndReturnsTheFavorite()
	{
		var id = Guid.NewGuid();
		_host
			.Setup(h => h.RemoveFavoriteAsync(id, It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteFavorite>.Success(new RemoteFavorite(id, "Support", "PROJ-2", null, false)));
		await AttachAsync(allowManaging: true);

		var result = await CallAsync("remove_favorite", new() { ["id"] = id.ToString() });

		result.IsError.Should().NotBe(true);
		TextOf(result).Should().Contain("Support");
	}

	[Fact]
	public async Task FavoriteSwitch_ThatIsNotTrueOrFalse_IsRefusedWithWhatItTakes()
	{
		await AttachAsync(allowManaging: true);

		var result = await CallAsync("add_favorite", new() { ["name"] = "Standup", ["showAsTemplate"] = "yes" });

		result.IsError.Should().BeTrue();
		TextOf(result).Should().Be("'showAsTemplate' must be true or false.");
		_host.VerifyNoOtherCalls();
	}

	[Fact]
	public async Task FavoriteId_ThatIsNotOne_IsRefusedWithWhatItTakes()
	{
		await AttachAsync(allowManaging: true);

		var result = await CallAsync("remove_favorite", new() { ["id"] = "Support" });

		result.IsError.Should().BeTrue();
		TextOf(result).Should().StartWith("'id' must be an id as the tools return it");
		_host.VerifyNoOtherCalls();
	}

	[Fact]
	public async Task SetTicketRule_PassesTheRuleWithTheMatchByName()
	{
		_host
			.Setup(h => h.SetTicketRuleAsync(new RemoteTicketRule(RemoteTicketRuleMatch.Exact, "Standup", "arch-42"), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteTicketRule>.Success(new RemoteTicketRule(RemoteTicketRuleMatch.Exact, "Standup", "ARCH-42")));
		await AttachAsync(allowManaging: true);

		var result = await CallAsync("set_ticket_rule", new() { ["match"] = "Exact", ["text"] = "Standup", ["ticketId"] = "arch-42" });

		result.IsError.Should().NotBe(true);
		TextOf(result).Should().Contain("ARCH-42").And.Contain("\"match\":\"Exact\"");
	}

	[Fact]
	public async Task RemoveTicketRule_PassesTheMatchAndTheText_AndAFailureComesBackAsAnError()
	{
		_host
			.Setup(h => h.RemoveTicketRuleAsync(RemoteTicketRuleMatch.Contains, "Standup", It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteTicketRule>.Failure("There is no such ticket rule for 'Standup'.", PluginErrorCategory.NotFound));
		await AttachAsync(allowManaging: true);

		var result = await CallAsync("remove_ticket_rule", new() { ["match"] = "Contains", ["text"] = "Standup" });

		result.IsError.Should().BeTrue();
		TextOf(result).Should().Be("There is no such ticket rule for 'Standup'.");
	}

	[Fact]
	public async Task UpdateWorkEntry_WithDestructiveChanges_PassesTheTimes()
	{
		var start = new DateTimeOffset(2026, 11, 4, 9, 0, 0, TimeSpan.FromHours(1));
		_host
			.Setup(h => h.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(null, null, start, null), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteWrittenEntry>.Success(new RemoteWrittenEntry(new RemoteWorkEntry(7, "PROJ-1", null, start, null), [])));
		await AttachAsync(allowDestructive: true);

		var result = await CallAsync("update_work_entry", new() { ["id"] = 7, ["start"] = "2026-11-04T09:00:00+01:00" });

		result.IsError.Should().NotBe(true);
		TextOf(result).Should().Contain("PROJ-1").And.Contain("\"id\":7");
	}

	[Fact]
	public async Task DeleteWorkEntry_PassesTheIdAndReturnsTheEntry()
	{
		var start = new DateTimeOffset(2026, 11, 4, 9, 0, 0, TimeSpan.FromHours(1));
		_host
			.Setup(h => h.DeleteWorkEntryAsync(7, It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteWorkEntry>.Success(new RemoteWorkEntry(7, "PROJ-1", "Coding", start, start.AddHours(1))));
		await AttachAsync(allowDestructive: true);

		var result = await CallAsync("delete_work_entry", new() { ["id"] = 7 });

		var deleted = JsonDocument.Parse(TextOf(result)).RootElement;
		deleted.GetProperty("ticketId").GetString().Should().Be("PROJ-1");
		deleted.GetProperty("startTime").GetDateTimeOffset().Should().Be(start);
		_host.Verify(h => h.DeleteWorkEntryAsync(7, It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task WorklogTools_ListTheModes()
	{
		await AttachAsync(true);
		await using var client = await ConnectAsync();

		var tools = await client.ListToolsAsync(cancellationToken: TestToken);

		foreach (var name in new[] { "preview_worklogs", "submit_worklogs" })
		{
			var mode = tools.Single(t => t.Name == name).JsonSchema.GetProperty("properties").GetProperty("mode");
			mode.GetProperty("enum").EnumerateArray().Select(v => v.GetString()).Should().Equal("Timed", "Aggregated");
		}
	}

	[Theory]
	[InlineData(false, "Only the user can submit them, in the application. These tools can do it once the user turns on \"Allow submitting worklogs\"")]
	[InlineData(true, "submit_worklogs submits them")]
	public async Task WorklogTools_SayHowWorklogsAreSubmitted(bool allowed, string expected)
	{
		await AttachAsync(allowed);
		await using var client = await ConnectAsync();

		var tools = await client.ListToolsAsync(cancellationToken: TestToken);

		tools.Single(t => t.Name == "list_worklog_providers").Description.Should().Contain(expected);
		tools.Single(t => t.Name == "preview_worklogs").Description.Should().Contain(expected);
	}

	[Theory]
	[InlineData(false, "Only the user can change the times or delete entries, in the application. These tools can do it once the user turns on \"Allow destructive changes\"")]
	[InlineData(true, "Changes the ticket, the description or the times")]
	public async Task UpdateWorkEntry_SaysHowTimesChange(bool allowed, string expected)
	{
		await AttachAsync(allowDestructive: allowed);
		await using var client = await ConnectAsync();

		var tools = await client.ListToolsAsync(cancellationToken: TestToken);

		tools.Single(t => t.Name == "update_work_entry").Description.Should().Contain(expected);
	}

	[Fact]
	public async Task Tools_RequireOnlyWhatHasNoDefault()
	{
		await AttachAsync();
		await using var client = await ConnectAsync();

		var tools = await client.ListToolsAsync(cancellationToken: TestToken);

		Required("update_work_entry").Should().Equal("id");
		Required("add_work_entry").Should().Equal("start");
		Required("list_work_entries").Should().Equal("from", "to");
		Required("start_work").Should().BeEmpty();

		IEnumerable<string?> Required(string name)
		{
			var schema = tools.Single(t => t.Name == name).JsonSchema;
			return schema.TryGetProperty("required", out var required) ? required.EnumerateArray().Select(r => r.GetString()).ToList() : [];
		}
	}

	[Fact]
	public async Task GetStatus_HasTheTimesInWholeMinutesRoundedDown()
	{
		_host
			.Setup(h => h.GetStateAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new RemoteControlState(
				null,
				null,
				null,
				new RemoteWorkedTime(new TimeSpan(2, 5, 59), TimeSpan.FromHours(10), false, TimeSpan.FromHours(7.5), TimeSpan.FromHours(37.5)),
				new RemotePomodoroState(StatusIndicatorState.Idle, TimeSpan.Zero, 0, 4)));
		await AttachAsync();

		var text = TextOf(await CallAsync("get_status", []));

		text.Should().Contain("\"workedTodayMinutes\":125")
			.And.Contain("\"workedThisWeekMinutes\":600")
			.And.Contain("\"dailyTargetMinutes\":450")
			.And.Contain("\"weeklyTargetMinutes\":2250");
	}

	[Fact]
	public async Task GetWorkedTime_HasTheTimesInWholeMinutesRoundedDown()
	{
		var day = new DateOnly(2026, 11, 4);
		_host
			.Setup(h => h.GetWorkedTimeAsync(day, RemoteWorkedTimePeriod.Day, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new RemoteWorkedTimeSummary(day, day, new TimeSpan(3, 20, 45), TimeSpan.FromHours(8)));
		await AttachAsync();

		var text = TextOf(await CallAsync("get_worked_time", new() { ["date"] = "2026-11-04", ["period"] = "Day" }));

		text.Should().Contain("\"workedMinutes\":200").And.Contain("\"targetMinutes\":480");
	}

	[Theory]
	[InlineData("2026-11-04", "2026-11-02", "The last day is before the first")]
	[InlineData("2026-01-01", "2026-03-04", "62 days")]
	public async Task ListWorkEntries_RefusesAReversedOrTooLongRange(string from, string to, string expected)
	{
		await AttachAsync();

		var result = await CallAsync("list_work_entries", new() { ["from"] = from, ["to"] = to });

		result.IsError.Should().BeTrue();
		TextOf(result).Should().Contain(expected);
		_host.Verify(h => h.GetWorkEntriesAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task ListWorkEntries_TakesSixtyTwoDays()
	{
		_host.Setup(h => h.GetWorkEntriesAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
		await AttachAsync();

		var result = await CallAsync("list_work_entries", new() { ["from"] = "2026-01-01", ["to"] = "2026-03-03" });

		result.IsError.Should().NotBe(true);
	}

	[Fact]
	public async Task ListWorkEntries_PassesTheDaysAndReturnsTheEntries()
	{
		var start = new DateTimeOffset(2026, 11, 4, 9, 0, 0, TimeSpan.FromHours(1));
		_host
			.Setup(h => h.GetWorkEntriesAsync(new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 4), It.IsAny<CancellationToken>()))
			.ReturnsAsync([new RemoteWorkEntry(7, "PROJ-1", null, start, null)]);
		await AttachAsync();

		var result = await CallAsync("list_work_entries", new() { ["from"] = "2026-11-02", ["to"] = "2026-11-04" });

		result.IsError.Should().NotBe(true);
		TextOf(result).Should().Contain("PROJ-1").And.Contain("\"id\":7");
	}

	[Fact]
	public async Task AddWorkEntry_PassesTheTimesAndReturnsTheEntry()
	{
		var start = new DateTimeOffset(2026, 11, 4, 9, 0, 0, TimeSpan.FromHours(1));
		_host
			.Setup(h => h.AddWorkEntryAsync("PROJ-1", null, start, start.AddHours(1), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteWrittenEntry>.Success(new RemoteWrittenEntry(new RemoteWorkEntry(7, "PROJ-1", null, start, start.AddHours(1)), [])));
		await AttachAsync();

		var result = await CallAsync("add_work_entry", new() { ["ticketId"] = "PROJ-1", ["start"] = "2026-11-04T09:00:00+01:00", ["end"] = "2026-11-04T10:00:00+01:00" });

		result.IsError.Should().NotBe(true);
		TextOf(result).Should().Contain("\"id\":7");
	}

	[Fact]
	public async Task UpdateWorkEntry_PassesOnlyWhatIsGiven()
	{
		_host
			.Setup(h => h.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(null, "Review", null, null), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteWrittenEntry>.Success(new RemoteWrittenEntry(new RemoteWorkEntry(7, null, "Review", DateTimeOffset.UnixEpoch, null), [])));
		await AttachAsync();

		var result = await CallAsync("update_work_entry", new() { ["id"] = 7, ["description"] = "Review" });

		result.IsError.Should().NotBe(true);
		TextOf(result).Should().Contain("Review");
	}

	[Fact]
	public async Task StartWork_ReturnsTheNewEntry()
	{
		var start = new DateTimeOffset(2026, 11, 4, 9, 0, 0, TimeSpan.FromHours(1));
		_host
			.Setup(h => h.StartWorkAsync("PROJ-1", null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteWrittenEntry>.Success(new RemoteWrittenEntry(new RemoteWorkEntry(7, "PROJ-1", null, start, null), [])));
		await AttachAsync();

		var result = await CallAsync("start_work", new() { ["ticketId"] = "PROJ-1" });

		result.IsError.Should().NotBe(true);
		TextOf(result).Should().Contain("\"id\":7");
	}

	[Fact]
	public async Task StartWork_ReturnsTheWorkItEnded()
	{
		var start = new DateTimeOffset(2026, 11, 4, 9, 0, 0, TimeSpan.FromHours(1));
		_host
			.Setup(h => h.StartWorkAsync("PROJ-2", null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteWrittenEntry>.Success(new RemoteWrittenEntry(
				new RemoteWorkEntry(8, "PROJ-2", null, start, null),
				[new RemoteWorkEntry(7, "PROJ-1", null, start.AddHours(-1), start)])));
		await AttachAsync();

		var result = await CallAsync("start_work", new() { ["ticketId"] = "PROJ-2" });

		using var json = JsonDocument.Parse(TextOf(result));
		json.RootElement.GetProperty("entry").GetProperty("id").GetInt32().Should().Be(8);
		json.RootElement.GetProperty("endedWork")[0].GetProperty("id").GetInt32().Should().Be(7);
	}

	[Fact]
	public async Task ResumeLastWork_ReturnsTheNewEntry()
	{
		var start = new DateTimeOffset(2026, 11, 4, 9, 0, 0, TimeSpan.FromHours(1));
		_host
			.Setup(h => h.ResumeLastWorkAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteWrittenEntry>.Success(new RemoteWrittenEntry(new RemoteWorkEntry(8, "PROJ-1", null, start, null), [])));
		await AttachAsync();

		var result = await CallAsync("resume_last_work", []);

		result.IsError.Should().NotBe(true);
		TextOf(result).Should().Contain("\"id\":8");
	}

	public static TheoryData<string, string, string> WrongArguments => new()
	{
		{ "list_work_entries", """{"from":"yesterday","to":"2026-11-04"}""", "'from' must be a date, yyyy-MM-dd." },
		{ "get_worked_time", """{"date":"2026-11-04","period":"Month"}""", "'period' must be one of Day, Week." },
		{ "get_worked_time", """{"date":"2026-11-04"}""", "Missing argument 'period'." },
		{ "get_suggestions", """{"date":"2026-11-04"}""", "Unknown argument 'date'. This tool takes no arguments." },
		{ "update_work_entry", """{"id":7,"start":"2026-11-04T09:00:00+01:00"}""", "Unknown argument 'start'. This tool takes id, ticketId, description." },
		{ "update_work_entry", """{"id":"seven"}""", "'id' must be a whole number." },
		{ "add_work_entry", """{"start":"9am"}""", "'start' must be a date and time, ISO 8601 with an offset." },
		{ "add_work_entry", """{"start":"2026-11-04"}""", "'start' must be a date and time, not only a date." },
		{ "add_work_entry", """{"start":null}""", "Missing argument 'start'." },
	};

	[Theory]
	[MemberData(nameof(WrongArguments))]
	public async Task WrongArgument_IsRefusedWithWhatTheToolTakes(string tool, string arguments, string expected)
	{
		await AttachAsync();

		var result = await CallAsync(tool, JsonSerializer.Deserialize<Dictionary<string, object?>>(arguments)!);

		result.IsError.Should().BeTrue();
		TextOf(result).Should().Be(expected);
		_host.VerifyNoOtherCalls();
	}

	[Fact]
	public async Task EnumArgument_IsReadRegardlessOfCase()
	{
		_host
			.Setup(h => h.GetWorkedTimeAsync(new DateOnly(2026, 11, 4), RemoteWorkedTimePeriod.Week, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new RemoteWorkedTimeSummary(new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 8), TimeSpan.FromHours(10), TimeSpan.FromHours(40)));
		await AttachAsync();

		var result = await CallAsync("get_worked_time", new() { ["date"] = "2026-11-04", ["period"] = "week" });

		result.IsError.Should().NotBe(true);
	}

	[Fact]
	public async Task Tools_RefuseArgumentsTheirSchemaDoesNotList()
	{
		await AttachAsync();
		await using var client = await ConnectAsync();

		var tools = await client.ListToolsAsync(cancellationToken: TestToken);

		tools.Should().OnlyContain(t => t.ProtocolTool.InputSchema.GetProperty("additionalProperties").GetBoolean() == false);
	}

	[Fact]
	public async Task Results_KeepDiacritics()
	{
		_host.Setup(h => h.GetFavorites()).Returns([new RemoteFavorite(Guid.NewGuid(), "Získání dat", "PROJ-1", null, false)]);
		await AttachAsync();

		var result = await CallAsync("get_favorites", []);

		TextOf(result).Should().Contain("Získání dat");
	}

	[Fact]
	public async Task Failure_ComesBackAsAnErrorWithTheReason()
	{
		_host
			.Setup(h => h.StartWorkAsync(null, null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteWrittenEntry>.Failure("Needs a ticket", PluginErrorCategory.Validation));
		await AttachAsync();

		var result = await CallAsync("start_work", []);

		result.IsError.Should().BeTrue();
		TextOf(result).Should().Be("Needs a ticket");
	}

	[Fact]
	public async Task StopWork_WithNothingToStop_SaysSo()
	{
		_host.Setup(h => h.StopWorkAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult<RemoteWorkEntry?>.Success(null));
		await AttachAsync();

		var result = await CallAsync("stop_work", []);

		result.IsError.Should().NotBe(true);
		TextOf(result).Should().Be("There was no work to stop.");
	}

	[Fact]
	public async Task StopWork_ReturnsTheEntryWithItsEnd()
	{
		var start = new DateTimeOffset(2026, 11, 4, 9, 0, 0, TimeSpan.FromHours(1));
		_host
			.Setup(h => h.StopWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteWorkEntry?>.Success(new RemoteWorkEntry(7, "PROJ-1", null, start, start.AddHours(1))));
		await AttachAsync();

		var result = await CallAsync("stop_work", []);

		result.IsError.Should().NotBe(true);
		TextOf(result).Should().Contain("\"id\":7").And.Contain("\"endTime\":\"2026-11-04T10:00:00+01:00\"");
	}

	[Fact]
	public async Task ListWorklogProviders_NamesTheModes()
	{
		_host.Setup(h => h.GetWorklogProviders()).Returns([new RemoteWorklogProvider("goran", "Goran", WorklogSubmissionMode.Timed | WorklogSubmissionMode.Aggregated, WorklogFields.None)]);
		await AttachAsync();

		TextOf(await CallAsync("list_worklog_providers", [])).Should().Contain("\"supportedModes\":[\"Timed\",\"Aggregated\"]").And.Contain("\"requiredFields\":[]");
	}

	[Fact]
	public async Task ListWorklogProviders_NamesTheRequiredFields()
	{
		_host.Setup(h => h.GetWorklogProviders()).Returns([new RemoteWorklogProvider("tempo", "Tempo", WorklogSubmissionMode.Timed, WorklogFields.Ticket)]);
		await AttachAsync();

		TextOf(await CallAsync("list_worklog_providers", [])).Should().Contain("\"supportedModes\":[\"Timed\"]").And.Contain("\"requiredFields\":[\"Ticket\"]");
	}

	[Fact]
	public async Task SubmitWorklogs_PassesTheModeByNameAndMarksRefusedWorklogs()
	{
		_host
			.Setup(h => h.SubmitWorklogsAsync(new DateOnly(2026, 11, 4), RemoteWorkedTimePeriod.Week, WorklogSubmissionMode.Aggregated, "goran", It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<RemoteSubmissionResult>.Success(new RemoteSubmissionResult(2, 1, 1, [new RemoteSubmissionError(1, "No ticket")])));
		await AttachAsync(allowSubmission: true);

		var result = await CallAsync("submit_worklogs", new() { ["date"] = "2026-11-04", ["period"] = "Week", ["mode"] = "Aggregated", ["providerId"] = "goran" });

		result.IsError.Should().BeTrue();
		TextOf(result).Should().Contain("No ticket");
	}
}
