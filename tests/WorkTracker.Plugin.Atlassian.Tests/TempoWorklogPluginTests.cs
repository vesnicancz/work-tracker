using System.Net;
using System.Net.Http;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Plugin.Atlassian.Tests;

public class TempoWorklogPluginTests : IAsyncDisposable
{
    private readonly MockHttpHandler _httpHandler = new();
    private readonly TempoWorklogPlugin _plugin;

    private static readonly Dictionary<string, string> ValidConfig = new()
    {
        ["TempoBaseUrl"] = "https://api.eu.tempo.io/4",
        ["TempoApiToken"] = "tempo-token",
        [JiraConfigFields.JiraBaseUrl] = "https://test.atlassian.net",
        [JiraConfigFields.JiraEmail] = "user@example.com",
        [JiraConfigFields.JiraApiToken] = "jira-token",
        ["JiraAccountId"] = "account-123"
    };

    public TempoWorklogPluginTests()
    {
        _plugin = new TempoWorklogPlugin(
            new MockHttpClientFactory(_httpHandler),
            NullLogger<TempoWorklogPlugin>.Instance)
        {
            RetryDelayStrategy = _ => TimeSpan.Zero
        };
    }

    public async ValueTask DisposeAsync()
    {
        await _plugin.DisposeAsync();
        _httpHandler.Dispose();
    }

    private async Task InitializePluginAsync()
    {
        var initialized = await _plugin.InitializeAsync(ValidConfig);
        initialized.Should().BeTrue("plugin initialization should succeed for the test configuration");
    }

    private static PluginWorklogEntry CreateWorklog(
        string ticketId = "PROJ-123",
        int durationMinutes = 60,
        DateTime? startTime = null) => new()
    {
        TicketId = ticketId,
        Description = "Test work",
        StartTime = startTime ?? new DateTime(2026, 4, 1, 9, 0, 0),
        EndTime = (startTime ?? new DateTime(2026, 4, 1, 9, 0, 0)).AddMinutes(durationMinutes),
        DurationMinutes = durationMinutes
    };

    private static string JiraIssueJson(string issueKey, int id) =>
        JsonSerializer.Serialize(new { id = id.ToString(), key = issueKey });

    #region UploadWorklogAsync

    [Fact]
    public async Task UploadWorklogAsync_CallerCancels_Throws()
    {
        await InitializePluginAsync();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = () => _plugin.UploadWorklogAsync(CreateWorklog(), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task UploadWorklogAsync_Success_ReturnsSuccess()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-123?fields=id", JiraIssueJson("PROJ-123", 10001));
        _httpHandler.SetupPost("/4/worklogs", HttpStatusCode.OK, """{"tempoWorklogId": 1}""");
        await InitializePluginAsync();

        var result = await _plugin.UploadWorklogAsync(CreateWorklog(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task UploadWorklogAsync_EmptyTicketId_ReturnsFailure()
    {
        await InitializePluginAsync();

        var worklog = CreateWorklog();
        worklog.TicketId = "";
        var result = await _plugin.UploadWorklogAsync(worklog, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Ticket ID");
    }

    [Fact]
    public async Task UploadWorklogAsync_NullTicketId_ReturnsFailure()
    {
        await InitializePluginAsync();

        var worklog = CreateWorklog();
        worklog.TicketId = null;
        var result = await _plugin.UploadWorklogAsync(worklog, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Ticket ID");
    }

    [Fact]
    public async Task UploadWorklogAsync_ZeroDuration_ReturnsFailure()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-123?fields=id", JiraIssueJson("PROJ-123", 10001));
        await InitializePluginAsync();

        var worklog = CreateWorklog(durationMinutes: 0);
        var result = await _plugin.UploadWorklogAsync(worklog, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("duration");
    }

    [Fact]
    public async Task UploadWorklogAsync_NegativeDuration_ReturnsFailure()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-123?fields=id", JiraIssueJson("PROJ-123", 10001));
        await InitializePluginAsync();

        var worklog = CreateWorklog(durationMinutes: -5);
        var result = await _plugin.UploadWorklogAsync(worklog, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("duration");
    }

    [Fact]
    public async Task UploadWorklogAsync_IssueNotFound_ReturnsFailure()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/UNKNOWN-999?fields=id", HttpStatusCode.NotFound, """{"errorMessages":["Issue not found"]}""");
        await InitializePluginAsync();

        var result = await _plugin.UploadWorklogAsync(CreateWorklog("UNKNOWN-999"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("UNKNOWN-999");
    }

    [Fact]
    public async Task UploadWorklogAsync_ClientError_NoRetry()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-123?fields=id", JiraIssueJson("PROJ-123", 10001));
        _httpHandler.SetupPost("/4/worklogs", HttpStatusCode.BadRequest, "Bad request");
        await InitializePluginAsync();

        var result = await _plugin.UploadWorklogAsync(CreateWorklog(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        _httpHandler.GetPostCallCount("/4/worklogs").Should().Be(1);
    }

    [Fact]
    public async Task UploadWorklogAsync_AllRetriesExhausted_ReturnsFailure()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-123?fields=id", JiraIssueJson("PROJ-123", 10001));
        _httpHandler.SetupPostSequence("/4/worklogs",
            (HttpStatusCode.ServiceUnavailable, "Unavailable"),
            (HttpStatusCode.ServiceUnavailable, "Unavailable"),
            (HttpStatusCode.ServiceUnavailable, "Unavailable"));
        await InitializePluginAsync();

        var result = await _plugin.UploadWorklogAsync(CreateWorklog(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        _httpHandler.GetPostCallCount("/4/worklogs").Should().Be(3);
    }

    [Fact]
    public async Task UploadWorklogAsync_NotInitialized_Throws()
    {
        var act = () => _plugin.UploadWorklogAsync(CreateWorklog(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    #endregion

    #region TestConnectionAsync

    [Fact]
    public async Task TestConnectionAsync_Success_ReturnsSuccess()
    {
        _httpHandler.SetupGet("/rest/api/3/myself", """{"accountId":"abc"}""");
        await InitializePluginAsync();

        var result = await _plugin.TestConnectionAsync(null, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task TestConnectionAsync_JiraError_ReturnsFailure()
    {
        _httpHandler.SetupGet("/rest/api/3/myself", HttpStatusCode.Unauthorized, "Unauthorized");
        await InitializePluginAsync();

        var result = await _plugin.TestConnectionAsync(null, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task TestConnectionAsync_NotInitialized_Throws()
    {
        var act = () => _plugin.TestConnectionAsync(null, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    #endregion

    #region SupportedModes / UploadWorklogsAsync

    [Fact]
    public void SupportedModes_AdvertisesBothTimedAndAggregated()
    {
        _plugin.SupportedModes.Should().Be(WorklogSubmissionMode.Timed | WorklogSubmissionMode.Aggregated);
    }

    [Fact]
    public void RequiredFields_RequiresTheTicket()
    {
        _plugin.RequiredFields.Should().Be(WorklogFields.Ticket);
    }

    [Fact]
    public async Task UploadWorklogsAsync_Aggregated_PostsPayloadWithoutStartTime()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-1?fields=id", JiraIssueJson("PROJ-1", 10001));
        _httpHandler.SetupPost("/4/worklogs", HttpStatusCode.OK, """{"tempoWorklogId": 1}""");
        await InitializePluginAsync();

        // Simulate pre-aggregated input: one entry per (code, description, day).
        var aggregated = new[]
        {
            new PluginWorklogEntry
            {
                TicketId = "PROJ-1",
                Description = "Work",
                StartTime = new DateTime(2026, 4, 1, 9, 0, 0),
                EndTime = new DateTime(2026, 4, 1, 9, 0, 0),
                DurationMinutes = 150 // 2h30m = aggregated total (no end-start relationship)
            }
        };

        var result = await _plugin.UploadWorklogsAsync(aggregated, WorklogSubmissionMode.Aggregated, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.SuccessfulEntries.Should().Be(1);
        _httpHandler.GetPostCallCount("/4/worklogs").Should().Be(1);

        // Verify the payload: startTime must be absent, but startDate + timeSpentSeconds present
        var body = _httpHandler.GetPostBodies("/4/worklogs").Should().ContainSingle().Subject;
        var json = JsonSerializer.Deserialize<JsonElement>(body);
        json.TryGetProperty("startTime", out _).Should().BeFalse("aggregated mode must omit startTime");
        json.GetProperty("startDate").GetString().Should().Be("2026-04-01");
        json.GetProperty("timeSpentSeconds").GetInt32().Should().Be(150 * 60);
        json.GetProperty("issueId").GetInt32().Should().Be(10001);
    }

    [Fact]
    public async Task UploadWorklogsAsync_OneFails_ReportsItsPosition()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-1?fields=id", JiraIssueJson("PROJ-1", 10001));
        _httpHandler.SetupPost("/4/worklogs", HttpStatusCode.OK, """{"tempoWorklogId": 1}""");
        await InitializePluginAsync();

        var worklogs = new[] { CreateWorklog("PROJ-1"), CreateWorklog(""), CreateWorklog("PROJ-1") };

        var result = await _plugin.UploadWorklogsAsync(worklogs, WorklogSubmissionMode.Timed, CancellationToken.None);

        result.Value!.SuccessfulEntries.Should().Be(2);
        result.Value.Errors.Should().ContainSingle().Which.WorklogIndex.Should().Be(1);
    }

    [Fact]
    public async Task UploadWorklogsAsync_TokenRefused_FailsTheRestWithoutSendingThem()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-1?fields=id", JiraIssueJson("PROJ-1", 10001));
        _httpHandler.SetupPost("/4/worklogs", HttpStatusCode.Unauthorized, "");
        await InitializePluginAsync();

        var worklogs = new[] { CreateWorklog("PROJ-1"), CreateWorklog("PROJ-1"), CreateWorklog("PROJ-1") };

        var result = await _plugin.UploadWorklogsAsync(worklogs, WorklogSubmissionMode.Timed, CancellationToken.None);

        _httpHandler.GetPostCallCount("/4/worklogs").Should().Be(1);
        result.Value!.FailedEntries.Should().Be(3);
        result.Value.Errors.Select(e => e.WorklogIndex).Should().Equal(0, 1, 2);
        result.Value.Errors.Should().OnlyContain(e => e.ErrorMessage.Contains("401 Unauthorized") && e.ErrorMessage.Contains("API token") && !e.ErrorMessage.EndsWith(" -"));
    }

    [Fact]
    public async Task UploadWorklogsAsync_OneForbidden_StillSendsTheRest()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-1?fields=id", JiraIssueJson("PROJ-1", 10001));
        _httpHandler.SetupPostSequence("/4/worklogs",
            (HttpStatusCode.OK, """{"tempoWorklogId": 1}"""),
            (HttpStatusCode.Forbidden, "No permission"),
            (HttpStatusCode.OK, """{"tempoWorklogId": 2}"""));
        await InitializePluginAsync();

        var worklogs = new[] { CreateWorklog("PROJ-1"), CreateWorklog("PROJ-1"), CreateWorklog("PROJ-1") };

        var result = await _plugin.UploadWorklogsAsync(worklogs, WorklogSubmissionMode.Timed, CancellationToken.None);

        Assert.Equal(3, _httpHandler.GetPostCallCount("/4/worklogs"));
        Assert.Equal(2, result.Value!.SuccessfulEntries);
        Assert.Equal(1, result.Value.FailedEntries);
        var error = Assert.Single(result.Value.Errors);
        Assert.Equal(1, error.WorklogIndex);
        Assert.Contains("403 Forbidden", error.ErrorMessage);
    }

    [Fact]
    public async Task UploadWorklogAsync_Forbidden_IsAnAuthenticationFailure()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-123?fields=id", JiraIssueJson("PROJ-123", 10001));
        _httpHandler.SetupPost("/4/worklogs", HttpStatusCode.Forbidden, "No permission");
        await InitializePluginAsync();

        var result = await _plugin.UploadWorklogAsync(CreateWorklog(), CancellationToken.None);

        result.ErrorCategory.Should().Be(PluginErrorCategory.Authentication);
        result.Error.Should().Contain("403 Forbidden").And.EndWith(" - No permission");
    }

    [Fact]
    public async Task UploadWorklogAsync_ClientError_TellsTheStatusAndTheBody()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-123?fields=id", JiraIssueJson("PROJ-123", 10001));
        _httpHandler.SetupPost("/4/worklogs", HttpStatusCode.BadRequest, "Bad request");
        await InitializePluginAsync();

        var result = await _plugin.UploadWorklogAsync(CreateWorklog(), CancellationToken.None);

        result.Error.Should().Be("Upload failed: 400 BadRequest - Bad request");
    }

    [Fact]
    public async Task UploadWorklogsAsync_Timed_PostsPayloadIncludingStartTime()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-1?fields=id", JiraIssueJson("PROJ-1", 10001));
        _httpHandler.SetupPost("/4/worklogs", HttpStatusCode.OK, """{"tempoWorklogId": 1}""");
        await InitializePluginAsync();

        var timed = new[] { CreateWorklog("PROJ-1", 60, new DateTime(2026, 4, 1, 9, 30, 0)) };

        var result = await _plugin.UploadWorklogsAsync(timed, WorklogSubmissionMode.Timed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var body = _httpHandler.GetPostBodies("/4/worklogs").Should().ContainSingle().Subject;
        var json = JsonSerializer.Deserialize<JsonElement>(body);
        json.GetProperty("startTime").GetString().Should().Be("09:30:00");
        json.GetProperty("startDate").GetString().Should().Be("2026-04-01");
    }

    [Fact]
    public async Task UploadWorklogsAsync_Timed_PostsOnePerEntry()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-1?fields=id", JiraIssueJson("PROJ-1", 10001));
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-2?fields=id", JiraIssueJson("PROJ-2", 10002));
        _httpHandler.SetupPost("/4/worklogs", HttpStatusCode.OK, """{"tempoWorklogId": 1}""");
        await InitializePluginAsync();

        var timed = new[]
        {
            CreateWorklog("PROJ-1"),
            CreateWorklog("PROJ-2")
        };

        var result = await _plugin.UploadWorklogsAsync(timed, WorklogSubmissionMode.Timed, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.SuccessfulEntries.Should().Be(2);
        _httpHandler.GetPostCallCount("/4/worklogs").Should().Be(2);
    }

    #endregion

    #region Issue ID caching

    [Fact]
    public async Task UploadWorklogAsync_SecondCall_UsesCachedIssueId()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-123?fields=id", JiraIssueJson("PROJ-123", 10001));
        _httpHandler.SetupPost("/4/worklogs", HttpStatusCode.OK, """{"tempoWorklogId": 1}""");
        await InitializePluginAsync();

        await _plugin.UploadWorklogAsync(CreateWorklog(), CancellationToken.None);
        await _plugin.UploadWorklogAsync(CreateWorklog(), CancellationToken.None);

        _httpHandler.GetGetCallCount("/rest/api/3/issue/PROJ-123?fields=id").Should().Be(1);
    }

    [Fact]
    public async Task UploadWorklogAsync_DifferentTickets_FetchesBoth()
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-1?fields=id", JiraIssueJson("PROJ-1", 10001));
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-2?fields=id", JiraIssueJson("PROJ-2", 10002));
        _httpHandler.SetupPost("/4/worklogs", HttpStatusCode.OK, """{"tempoWorklogId": 1}""");
        await InitializePluginAsync();

        await _plugin.UploadWorklogAsync(CreateWorklog("PROJ-1"), CancellationToken.None);
        await _plugin.UploadWorklogAsync(CreateWorklog("PROJ-2"), CancellationToken.None);

        _httpHandler.GetGetCallCount("/rest/api/3/issue/PROJ-1?fields=id").Should().Be(1);
        _httpHandler.GetGetCallCount("/rest/api/3/issue/PROJ-2?fields=id").Should().Be(1);
    }

    #endregion

    #region Initialization

    [Fact]
    public async Task InitializeAsync_AutoDetectsAccountId()
    {
        var configWithoutAccountId = new Dictionary<string, string>(ValidConfig);
        configWithoutAccountId.Remove("JiraAccountId");

        _httpHandler.SetupGet("/rest/api/3/myself", """{"accountId":"auto-detected-id"}""");

        var plugin = new TempoWorklogPlugin(
            new MockHttpClientFactory(_httpHandler),
            NullLogger<TempoWorklogPlugin>.Instance)
        {
            RetryDelayStrategy = _ => TimeSpan.Zero
        };

        var result = await plugin.InitializeAsync(configWithoutAccountId, TestContext.Current.CancellationToken);

        result.Should().BeTrue();
        await plugin.DisposeAsync();
    }

    [Fact]
    public async Task InitializeAsync_AutoDetectFails_ReturnsFalse()
    {
        var configWithoutAccountId = new Dictionary<string, string>(ValidConfig);
        configWithoutAccountId.Remove("JiraAccountId");

        _httpHandler.SetupGet("/rest/api/3/myself", """{"displayName":"Test User"}""");

        var plugin = new TempoWorklogPlugin(
            new MockHttpClientFactory(_httpHandler),
            NullLogger<TempoWorklogPlugin>.Instance)
        {
            RetryDelayStrategy = _ => TimeSpan.Zero
        };

        var result = await plugin.InitializeAsync(configWithoutAccountId, TestContext.Current.CancellationToken);

        result.Should().BeFalse();
        await plugin.DisposeAsync();
    }

    #endregion

    #region Retry status codes

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task UploadWorklogAsync_RequestTurnedAway_RetriesAndSucceeds(HttpStatusCode transientCode)
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-123?fields=id", JiraIssueJson("PROJ-123", 10001));
        _httpHandler.SetupPostSequence("/4/worklogs",
            (transientCode, "Transient error"),
            (HttpStatusCode.OK, """{"tempoWorklogId": 1}"""));
        await InitializePluginAsync();

        var result = await _plugin.UploadWorklogAsync(CreateWorklog(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _httpHandler.GetPostCallCount("/4/worklogs").Should().Be(2);
    }

    [Theory]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task UploadWorklogAsync_WorklogMayAlreadyExist_DoesNotRetry(HttpStatusCode statusCode)
    {
        _httpHandler.SetupGet("/rest/api/3/issue/PROJ-123?fields=id", JiraIssueJson("PROJ-123", 10001));
        _httpHandler.SetupPost("/4/worklogs", statusCode, "Error");
        await InitializePluginAsync();

        var result = await _plugin.UploadWorklogAsync(CreateWorklog(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        _httpHandler.GetPostCallCount("/4/worklogs").Should().Be(1);
    }

    #endregion
}

internal sealed class MockHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
}

/// <summary>
/// Simple HTTP handler that returns pre-configured responses based on request URL and method.
/// </summary>
internal sealed class MockHttpHandler : HttpMessageHandler
{
    private readonly Dictionary<string, string> _getResponses = new();
    private readonly Dictionary<string, HttpStatusCode> _getStatusCodes = new();
    private readonly List<(string Prefix, string Body, HttpStatusCode Status)> _getPrefixResponses = new();
    private readonly Dictionary<string, Queue<(HttpStatusCode Status, string Body)>> _postSequences = new();
    private readonly HashSet<string> _postRepeatLast = new();
    private readonly Dictionary<string, int> _getCallCounts = new();
    private readonly Dictionary<string, int> _postCallCounts = new();
    private readonly Dictionary<string, List<string>> _postBodies = new();

    public void SetupGet(string pathAndQuery, string responseBody, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        _getResponses[pathAndQuery] = responseBody;
        _getStatusCodes[pathAndQuery] = statusCode;
    }

    public void SetupGet(string pathAndQuery, HttpStatusCode statusCode, string responseBody)
    {
        SetupGet(pathAndQuery, responseBody, statusCode);
    }

    public void SetupGetPrefix(string pathPrefix, string responseBody, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        _getPrefixResponses.Add((pathPrefix, responseBody, statusCode));
    }

    public void SetupGetPrefix(string pathPrefix, HttpStatusCode statusCode, string responseBody)
    {
        _getPrefixResponses.Add((pathPrefix, responseBody, statusCode));
    }

    public void SetupPost(string pathAndQuery, HttpStatusCode statusCode, string responseBody)
    {
        _postSequences[pathAndQuery] = new Queue<(HttpStatusCode, string)>(
            [(statusCode, responseBody)]);
        _postRepeatLast.Add(pathAndQuery);
    }

    public void SetupPostSequence(string pathAndQuery, params (HttpStatusCode Status, string Body)[] responses)
    {
        _postSequences[pathAndQuery] = new Queue<(HttpStatusCode, string)>(responses);
    }

    public int GetGetCallCount(string pathAndQuery) =>
        _getCallCounts.GetValueOrDefault(pathAndQuery, 0);

    public int GetPostCallCount(string pathAndQuery) =>
        _postCallCounts.GetValueOrDefault(pathAndQuery, 0);

    public IReadOnlyList<string> GetPostBodies(string pathAndQuery) =>
        _postBodies.TryGetValue(pathAndQuery, out var list) ? list : [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var pathAndQuery = request.RequestUri!.PathAndQuery;

        if (request.Method == HttpMethod.Get)
        {
            _getCallCounts[pathAndQuery] = _getCallCounts.GetValueOrDefault(pathAndQuery, 0) + 1;

            if (_getResponses.TryGetValue(pathAndQuery, out var body))
            {
                var statusCode = _getStatusCodes.GetValueOrDefault(pathAndQuery, HttpStatusCode.OK);
                return new HttpResponseMessage(statusCode)
                {
                    Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
                };
            }

            var prefixMatch = _getPrefixResponses.FirstOrDefault(p => pathAndQuery.StartsWith(p.Prefix, StringComparison.Ordinal));
            if (prefixMatch != default)
            {
                return new HttpResponseMessage(prefixMatch.Status)
                {
                    Content = new StringContent(prefixMatch.Body, System.Text.Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent("Not found")
            };
        }

        if (request.Method == HttpMethod.Post)
        {
            _postCallCounts[pathAndQuery] = _postCallCounts.GetValueOrDefault(pathAndQuery, 0) + 1;

            if (request.Content != null)
            {
                var body = await request.Content.ReadAsStringAsync(cancellationToken);
                if (!_postBodies.TryGetValue(pathAndQuery, out var bodies))
                {
                    bodies = new List<string>();
                    _postBodies[pathAndQuery] = bodies;
                }
                bodies.Add(body);
            }

            if (_postSequences.TryGetValue(pathAndQuery, out var queue) && queue.Count > 0)
            {
                var (status, responseBody) = queue.Dequeue();
                if (queue.Count == 0 && _postRepeatLast.Contains(pathAndQuery))
                {
                    queue.Enqueue((status, responseBody));
                }

                return new HttpResponseMessage(status)
                {
                    Content = new StringContent(responseBody, System.Text.Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent("No response configured")
            };
        }

        return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
    }
}
