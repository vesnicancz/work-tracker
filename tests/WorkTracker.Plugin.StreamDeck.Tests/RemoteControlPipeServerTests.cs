using System.IO.Pipes;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Plugin.StreamDeck.Tests;

public sealed class RemoteControlPipeServerTests : IAsyncLifetime
{
	private static readonly RemoteWorkEntry Work = new(1, "PROJ-1", "Coding", new DateTimeOffset(2026, 11, 4, 9, 30, 0, TimeSpan.FromHours(1)), null);

	private static readonly RemoteWorkEntry StartedEntry = new(2, "PROJ-1", "Coding", new DateTimeOffset(2026, 11, 4, 9, 30, 0, TimeSpan.FromHours(1)), null);

	private static readonly RemotePomodoroState Pomodoro = new(StatusIndicatorState.ShortBreak, TimeSpan.FromSeconds(90), 2, 4);

	private static readonly RemoteWorkedTime WorkedTime = new(TimeSpan.FromHours(2), TimeSpan.FromHours(10), true, TimeSpan.FromHours(7.5), TimeSpan.FromHours(37.5));

	private static readonly TimeSpan MaxAge = TimeSpan.FromDays(3);

	// Short: on macOS the path of the socket behind the pipe can have at most 104 characters
	private readonly string _pipeName = $"wt-{Guid.NewGuid():N}"[..11];
	private readonly Mock<IRemoteControlHost> _host = new();
	private readonly CancellationTokenSource _timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
	private RemoteControlPipeServer _server = null!;
	private NamedPipeClientStream _client = null!;
	private StreamReader _reader = null!;

	public async ValueTask InitializeAsync()
	{
		_timeout.CancelAfter(TimeSpan.FromSeconds(30));
		SetState(new RemoteControlState(Work, null, null, WorkedTime, Pomodoro));

		_server = new RemoteControlPipeServer(_pipeName, _host.Object, () => MaxAge, NullLogger.Instance);
		_server.Start();
		(_client, _reader) = await ConnectAsync();
	}

	public async ValueTask DisposeAsync()
	{
		_reader.Dispose();
		await _client.DisposeAsync();
		await _server.DisposeAsync();
		_timeout.Dispose();
	}

	[Fact]
	public async Task Connect_PushesCurrentState()
	{
		var state = await ReadMessageAsync();

		state.GetProperty("type").GetString().Should().Be("state");

		var activeWork = state.GetProperty("activeWork");
		activeWork.GetProperty("ticketId").GetString().Should().Be("PROJ-1");
		activeWork.GetProperty("description").GetString().Should().Be("Coding");
		activeWork.GetProperty("startedAt").GetDateTimeOffset().Should().Be(Work.StartTime);
		state.GetProperty("lastWork").ValueKind.Should().Be(JsonValueKind.Null);

		var workedTime = state.GetProperty("workedTime");
		workedTime.GetProperty("todaySeconds").GetInt32().Should().Be(7200);
		workedTime.GetProperty("weekSeconds").GetInt32().Should().Be(36000);
		workedTime.GetProperty("running").GetBoolean().Should().BeTrue();
		workedTime.GetProperty("dailyTargetSeconds").GetInt32().Should().Be(27000);
		workedTime.GetProperty("weeklyTargetSeconds").GetInt32().Should().Be(135000);

		var pomodoro = state.GetProperty("pomodoro");
		pomodoro.GetProperty("phase").GetString().Should().Be("shortBreak");
		pomodoro.GetProperty("remainingSeconds").GetInt32().Should().Be(90);
		pomodoro.GetProperty("completedPomodoros").GetInt32().Should().Be(2);
		pomodoro.GetProperty("pomodorosBeforeLongBreak").GetInt32().Should().Be(4);
	}

	[Fact]
	public async Task StateChanged_PushesNewState()
	{
		await ReadMessageAsync();
		SetState(new RemoteControlState(null, null, Work, WorkedTime, Pomodoro));

		_host.Raise(h => h.StateChanged += null, EventArgs.Empty);

		var state = await ReadMessageAsync();
		state.GetProperty("activeWork").ValueKind.Should().Be(JsonValueKind.Null);
		state.GetProperty("lastWork").GetProperty("ticketId").GetString().Should().Be("PROJ-1");
	}

	[Fact]
	public async Task ToggleWork_WhileTracking_StopsWork()
	{
		_host.Setup(h => h.StopWorkAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult<RemoteWorkEntry?>.Success(null));

		var response = await SendAsync("""{"id":7,"command":"toggleWork"}""");

		response.GetProperty("id").GetInt64().Should().Be(7);
		response.GetProperty("success").GetBoolean().Should().BeTrue();
		_host.Verify(h => h.StopWorkAsync(It.IsAny<CancellationToken>()), Times.Once);
		_host.Verify(h => h.ResumeLastWorkAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task ToggleWork_DuringScheduledWork_StopsIt()
	{
		var meeting = new RemoteScheduledWork(2, null, "Standup", Work.StartTime, Work.StartTime.AddMinutes(30));
		SetState(new RemoteControlState(null, meeting, Work, WorkedTime, Pomodoro));
		_host.Setup(h => h.StopWorkAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult<RemoteWorkEntry?>.Success(null));

		var response = await SendAsync("""{"id":1,"command":"toggleWork"}""");

		response.GetProperty("success").GetBoolean().Should().BeTrue();
		_host.Verify(h => h.StopWorkAsync(It.IsAny<CancellationToken>()), Times.Once);
		_host.Verify(h => h.ResumeLastWorkAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task ToggleWork_WhileIdle_ResumesLastWork()
	{
		SetState(new RemoteControlState(null, null, Work, WorkedTime, Pomodoro));
		_host.Setup(h => h.ResumeLastWorkAsync(MaxAge, It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult<RemoteWrittenEntry>.Success(new RemoteWrittenEntry(StartedEntry, [])));

		var response = await SendAsync("""{"id":1,"command":"toggleWork"}""");

		response.GetProperty("success").GetBoolean().Should().BeTrue();
		_host.Verify(h => h.ResumeLastWorkAsync(MaxAge, It.IsAny<CancellationToken>()), Times.Once);
		_host.Verify(h => h.StopWorkAsync(It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task GetWorkedTime_ReturnsTheSummaryWithTheTargetOfThePeriod()
	{
		_host
			.Setup(h => h.GetWorkedTimeAsync(new DateOnly(2026, 11, 4), RemoteWorkedTimePeriod.Week, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new RemoteWorkedTimeSummary(new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 8), TimeSpan.FromHours(20), TimeSpan.FromHours(37.5)));

		var response = await SendAsync("""{"id":1,"command":"getWorkedTime","date":"2026-11-04","period":"week"}""");

		response.GetProperty("success").GetBoolean().Should().BeTrue();
		var workedTime = response.GetProperty("workedTime");
		workedTime.GetProperty("firstDay").GetString().Should().Be("2026-11-02");
		workedTime.GetProperty("lastDay").GetString().Should().Be("2026-11-08");
		workedTime.GetProperty("seconds").GetInt32().Should().Be(72000);
		workedTime.GetProperty("targetSeconds").GetInt32().Should().Be(135000);
	}

	[Fact]
	public async Task GetWorkedTime_ForADay_HasTheDailyTarget()
	{
		_host
			.Setup(h => h.GetWorkedTimeAsync(It.IsAny<DateOnly>(), RemoteWorkedTimePeriod.Day, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new RemoteWorkedTimeSummary(new DateOnly(2026, 11, 4), new DateOnly(2026, 11, 4), TimeSpan.FromHours(6), TimeSpan.FromHours(7.5)));

		var response = await SendAsync("""{"id":1,"command":"getWorkedTime","date":"2026-11-04","period":"day"}""");

		response.GetProperty("workedTime").GetProperty("targetSeconds").GetInt32().Should().Be(27000);
	}

	[Fact]
	public async Task GetWorkedTime_WithoutDate_Fails()
	{
		var response = await SendAsync("""{"id":1,"command":"getWorkedTime","period":"day"}""");

		response.GetProperty("success").GetBoolean().Should().BeFalse();
		_host.Verify(h => h.GetWorkedTimeAsync(It.IsAny<DateOnly>(), It.IsAny<RemoteWorkedTimePeriod>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task HostFailure_IsReportedToClient()
	{
		_host.Setup(h => h.StopWorkAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult<RemoteWorkEntry?>.Failure("Nope."));

		var response = await SendAsync("""{"id":1,"command":"stopWork"}""");

		response.GetProperty("success").GetBoolean().Should().BeFalse();
		response.GetProperty("error").GetString().Should().Be("Nope.");
	}

	[Fact]
	public async Task HostException_IsReportedToClientAndConnectionSurvives()
	{
		_host.Setup(h => h.StopWorkAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("Boom."));
		_host.Setup(h => h.StartPomodoroAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult.Success());

		var failed = await SendAsync("""{"id":1,"command":"stopWork"}""");
		var succeeded = await SendAsync("""{"id":2,"command":"startPomodoro"}""");

		failed.GetProperty("error").GetString().Should().Be("Boom.");
		succeeded.GetProperty("success").GetBoolean().Should().BeTrue();
	}

	[Fact]
	public async Task ShiftStart_PassesMinutesToHost()
	{
		_host.Setup(h => h.ShiftActiveWorkStartAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult.Success());

		await SendAsync("""{"id":1,"command":"shiftStart","minutes":-5}""");

		_host.Verify(h => h.ShiftActiveWorkStartAsync(TimeSpan.FromMinutes(-5), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StartWork_PassesTicketAndDescriptionToHost()
	{
		_host.Setup(h => h.StartWorkAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult<RemoteWrittenEntry>.Success(new RemoteWrittenEntry(StartedEntry, [])));

		await SendAsync("""{"id":1,"command":"startWork","ticketId":"PROJ-2","description":"Review"}""");

		_host.Verify(h => h.StartWorkAsync("PROJ-2", "Review", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task AddWork_PassesTimesToHost()
	{
		var start = new DateTimeOffset(2026, 11, 4, 10, 0, 0, TimeSpan.FromHours(1));
		_host.Setup(h => h.AddWorkEntryAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(), It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult<RemoteWrittenEntry>.Success(new RemoteWrittenEntry(new RemoteWorkEntry(1, null, "Standup", start, start.AddMinutes(30)), [])));

		var response = await SendAsync("""{"id":1,"command":"addWork","description":"Standup","startTime":"2026-11-04T10:00:00+01:00","endTime":"2026-11-04T10:30:00+01:00"}""");

		response.GetProperty("success").GetBoolean().Should().BeTrue();
		_host.Verify(h => h.AddWorkEntryAsync(null, "Standup", start, start.AddMinutes(30), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task AddWork_WithoutStartTime_FailsWithoutCallingHost()
	{
		var response = await SendAsync("""{"id":1,"command":"addWork","description":"Standup"}""");

		response.GetProperty("success").GetBoolean().Should().BeFalse();
		_host.Verify(h => h.AddWorkEntryAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task GetSuggestions_ReturnsThemInTheResponse()
	{
		var start = new DateTimeOffset(2026, 11, 4, 10, 0, 0, TimeSpan.FromHours(1));
		_host.Setup(h => h.GetSuggestionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new RemoteSuggestions(
			[new RemoteSuggestion("Standup", null, start, start.AddMinutes(15), "O365 Calendar"), new RemoteSuggestion("Fix login", "PROJ-1", null, null, "Jira")],
			[new RemoteFailedSource("GitHub", "Not signed in.")]));

		var response = await SendAsync("""{"id":3,"command":"getSuggestions"}""");

		response.GetProperty("id").GetInt64().Should().Be(3);
		response.GetProperty("success").GetBoolean().Should().BeTrue();

		var suggestions = response.GetProperty("suggestions");
		suggestions.GetProperty("failedSources")[0].GetString().Should().Be("GitHub");

		var items = suggestions.GetProperty("items");
		items[0].GetProperty("title").GetString().Should().Be("Standup");
		items[0].GetProperty("startTime").GetDateTimeOffset().Should().Be(start);
		items[0].GetProperty("endTime").GetDateTimeOffset().Should().Be(start.AddMinutes(15));
		items[0].GetProperty("source").GetString().Should().Be("O365 Calendar");
		items[1].GetProperty("ticketId").GetString().Should().Be("PROJ-1");
		items[1].GetProperty("startTime").ValueKind.Should().Be(JsonValueKind.Null);
	}

	[Fact]
	public async Task GetSuggestions_StillLoading_DoesNotHoldUpACommand()
	{
		var suggestions = new TaskCompletionSource<RemoteSuggestions>();
		_host.Setup(h => h.GetSuggestionsAsync(It.IsAny<CancellationToken>())).Returns(suggestions.Task);
		_host.Setup(h => h.StopWorkAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult<RemoteWorkEntry?>.Success(null));
		await ReadMessageAsync();

		await _client.WriteAsync("""{"id":1,"command":"getSuggestions"}"""u8.ToArray().Concat("\n"u8.ToArray()).ToArray(), _timeout.Token);
		await _client.FlushAsync(_timeout.Token);

		var commandResponse = await SendAsync("""{"id":2,"command":"stopWork"}""");
		commandResponse.GetProperty("id").GetInt64().Should().Be(2);

		suggestions.SetResult(new RemoteSuggestions([], []));
		var suggestionsResponse = await ReadMessageAsync();
		suggestionsResponse.GetProperty("id").GetInt64().Should().Be(1);
	}

	[Fact]
	public async Task GetSuggestions_ClientLeavesWhileLoading_ServerServesTheNextClient()
	{
		_host.Setup(h => h.GetSuggestionsAsync(It.IsAny<CancellationToken>()))
			.Returns(async (CancellationToken token) =>
			{
				await Task.Delay(Timeout.Infinite, token);
				return new RemoteSuggestions([], []);
			});
		await ReadMessageAsync();
		await _client.WriteAsync("""{"id":1,"command":"getSuggestions"}"""u8.ToArray().Concat("\n"u8.ToArray()).ToArray(), _timeout.Token);
		await _client.FlushAsync(_timeout.Token);

		var state = await ReconnectAsync();

		state.GetProperty("type").GetString().Should().Be("state");
	}

	[Fact]
	public async Task GetSuggestions_HostException_IsReportedToClient()
	{
		_host.Setup(h => h.GetSuggestionsAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException("Too slow."));

		var response = await SendAsync("""{"id":1,"command":"getSuggestions"}""");

		response.GetProperty("success").GetBoolean().Should().BeFalse();
		response.GetProperty("error").GetString().Should().Be("Too slow.");
	}

	[Fact]
	public async Task GetFavorites_ReturnsThemInTheResponse()
	{
		_host.Setup(h => h.GetFavorites()).Returns(
			[new RemoteFavorite(Guid.NewGuid(), "Support", "PROJ-2", null, false), new RemoteFavorite(Guid.NewGuid(), "Meeting", null, "Weekly", true)]);

		var response = await SendAsync("""{"id":4,"command":"getFavorites"}""");

		response.GetProperty("id").GetInt64().Should().Be(4);
		response.GetProperty("success").GetBoolean().Should().BeTrue();

		var favorites = response.GetProperty("favorites");
		favorites[0].GetProperty("name").GetString().Should().Be("Support");
		favorites[0].GetProperty("ticketId").GetString().Should().Be("PROJ-2");
		favorites[0].GetProperty("description").ValueKind.Should().Be(JsonValueKind.Null);
		favorites[0].GetProperty("showAsTemplate").GetBoolean().Should().BeFalse();
		favorites[1].GetProperty("description").GetString().Should().Be("Weekly");
		favorites[1].GetProperty("showAsTemplate").GetBoolean().Should().BeTrue();
	}

	[Fact]
	public async Task ShowNewWorkDialog_PassesTheValuesToHost()
	{
		_host.Setup(h => h.ShowNewWorkEntryDialogAsync("PROJ-1", "Coding", It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult.Success());

		var response = await SendAsync("""{"id":1,"command":"showNewWorkDialog","ticketId":"PROJ-1","description":"Coding"}""");

		response.GetProperty("success").GetBoolean().Should().BeTrue();
		_host.Verify(h => h.ShowNewWorkEntryDialogAsync("PROJ-1", "Coding", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Theory]
	[InlineData("not json")]
	[InlineData("""{"id":1,"command":"selfDestruct"}""")]
	[InlineData("""{"id":1}""")]
	public async Task InvalidRequest_ReportsFailureAndKeepsConnection(string line)
	{
		_host.Setup(h => h.StartPomodoroAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PluginResult.Success());

		var failed = await SendAsync(line);
		var succeeded = await SendAsync("""{"id":2,"command":"startPomodoro"}""");

		failed.GetProperty("success").GetBoolean().Should().BeFalse();
		succeeded.GetProperty("success").GetBoolean().Should().BeTrue();
	}

	[Fact]
	public async Task ClientReconnect_IsServedAgainWithCurrentState()
	{
		await ReadMessageAsync();

		var state = await ReconnectAsync();

		state.GetProperty("type").GetString().Should().Be("state");
	}

	[Fact]
	public async Task Dispose_DisconnectsClient()
	{
		await ReadMessageAsync();

		await _server.DisposeAsync();
		_server = new RemoteControlPipeServer(_pipeName + "-unused", _host.Object, () => MaxAge, NullLogger.Instance);

		var line = await _reader.ReadLineAsync(_timeout.Token);
		line.Should().BeNull();
	}

	private void SetState(RemoteControlState state)
	{
		_host.Setup(h => h.GetStateAsync(MaxAge, It.IsAny<CancellationToken>())).ReturnsAsync(state);
	}

	private async Task<(NamedPipeClientStream Client, StreamReader Reader)> ConnectAsync()
	{
		var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
		await client.ConnectAsync(_timeout.Token);
		return (client, new StreamReader(client, leaveOpen: true));
	}

	/// <summary>
	/// Keeps trying, as the real client does. On Unix, connecting right after a disconnect can reach the
	/// socket of the previous connection just as the server closes it, which resets the new connection.
	/// </summary>
	private async Task<JsonElement> ReconnectAsync()
	{
		while (true)
		{
			_reader.Dispose();
			await _client.DisposeAsync();
			(_client, _reader) = await ConnectAsync();

			try
			{
				if (await _reader.ReadLineAsync(_timeout.Token) is { } line)
				{
					return JsonSerializer.Deserialize<JsonElement>(line);
				}
			}
			catch (IOException)
			{
				// Reset, try again
			}
		}
	}

	/// <summary>
	/// Sends a raw line and returns its response, skipping the state pushes in between.
	/// </summary>
	private async Task<JsonElement> SendAsync(string line)
	{
		await using var writer = new StreamWriter(_client, leaveOpen: true) { NewLine = "\n" };
		await writer.WriteLineAsync(line.AsMemory(), _timeout.Token);
		await writer.FlushAsync(_timeout.Token);

		while (true)
		{
			var message = await ReadMessageAsync();
			if (message.GetProperty("type").GetString() == "result")
			{
				return message;
			}
		}
	}

	private async Task<JsonElement> ReadMessageAsync()
	{
		var line = await _reader.ReadLineAsync(_timeout.Token);
		line.Should().NotBeNull("the server should still be connected");
		return JsonSerializer.Deserialize<JsonElement>(line!);
	}
}
