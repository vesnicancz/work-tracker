using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Application.Common;
using WorkTracker.Application.DTOs;
using WorkTracker.Application.Services;
using WorkTracker.Domain.Entities;
using WorkTracker.Domain.Services;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Tests.Common.Builders;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public sealed class RemoteControlHostTests : IDisposable
{
	private static readonly DateTime Now = new(2026, 11, 4, 12, 0, 0);
	private static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);

	private readonly Mock<IWorklogStateService> _worklogState = new();
	private readonly Mock<IPomodoroService> _pomodoro = new();
	private readonly Mock<IWorkEntryService> _workEntries = new();
	private readonly Mock<IWorkSuggestionOrchestrator> _suggestions = new();
	private readonly Mock<IWorklogSubmissionService> _submission = new();
	private readonly Mock<IDialogService> _dialogs = new();
	private readonly Mock<IActionFeedbackService> _feedback = new();
	private readonly Mock<ILocalizationService> _localization = new();
	private readonly RecordingUiDispatcher _uiDispatcher = new();
	private readonly FixedTimeProvider _timeProvider = new();
	private readonly ApplicationSettings _settings = new();
	private readonly Mock<ISettingsService> _settingsService = new();
	private readonly Mock<ITrayIconService> _trayIcon = new();
	private readonly Mock<IWorkSuggestionCache> _suggestionCache = new();
	private readonly RemoteControlHost _host;

	private static CancellationToken TestToken => TestContext.Current.CancellationToken;

	public RemoteControlHostTests()
	{
		_settingsService.Setup(s => s.Settings).Returns(_settings);

		// Like the real service, an update makes the change on the settings in use
		_settingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.Returns((Action<ApplicationSettings> change, CancellationToken _) =>
			{
				change(_settings);
				return Task.FromResult(_settings);
			});

		_localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
		_localization
			.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
			.Returns((string key, object[] args) => $"{key}: {string.Join(", ", args)}");

		_pomodoro.Setup(p => p.GetSnapshot()).Returns(new PomodoroSnapshot(PomodoroPhase.Idle, TimeSpan.Zero, TimeSpan.Zero, 0, 4, false));
		SetRecentEntries();

		_host = new RemoteControlHost(
			_worklogState.Object,
			_pomodoro.Object,
			_settingsService.Object,
			new SettingsUpdater(_settingsService.Object, _trayIcon.Object, _suggestionCache.Object),
			_suggestions.Object,
			_dialogs.Object,
			_feedback.Object,
			_localization.Object,
			_workEntries.Object,
			new DateRangeService(),
			_submission.Object,
			_uiDispatcher,
			_timeProvider,
			NullLogger<RemoteControlHost>.Instance);
	}

	public void Dispose() => _host.Dispose();

	private static WorkEntry Entry(string? ticketId, DateTime start, string? description = null) =>
		new WorkEntryBuilder().WithTicketId(ticketId).WithStartTime(start).WithDescription(description).Active().Build();

	private static WorkEntry Finished(string? ticketId, DateTime start, string? description = null) =>
		new WorkEntryBuilder().WithTicketId(ticketId).WithDescription(description).WithTimes(start, start.AddMinutes(30)).Build();

	private static Result<WorkEntry> Saved(int id, string? ticketId, DateTime start, DateTime? end, string? description) =>
		Result.Success(new WorkEntryBuilder().WithId(id).WithTicketId(ticketId).WithDescription(description).WithStartTime(start).WithEndTime(end).Build());

	private static WorkEntry Scheduled(int id, DateTime start, DateTime end, string? description = "Standup") =>
		new WorkEntryBuilder().WithId(id).WithTicketId(null).WithDescription(description).WithTimes(start, end).Build();

	/// <summary>
	/// Which entry is in progress is the state service's to tell, so it isn't derived from the entries.
	/// </summary>
	private void SetScheduledWork(WorkEntry? entry)
	{
		_worklogState.Setup(s => s.ScheduledWork).Returns(entry);
		_worklogState.Setup(s => s.CurrentWork).Returns(entry);
	}

	private void SetRecentEntries(params WorkEntry[] entries)
	{
		_workEntries
			.Setup(s => s.GetWorkEntriesByDateRangeAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(entries);
	}

	[Fact]
	public async Task GetState_WhileTracking_ReturnsActiveWorkWithLocalOffset()
	{
		_worklogState.Setup(s => s.ActiveWork).Returns(new WorkEntryBuilder().WithId(3).WithTicketId("PROJ-1").WithDescription("Coding").WithStartTime(Now.AddHours(-2)).Active().Build());

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.ActiveWork.Should().Be(new RemoteWorkEntry(
			3,
			"PROJ-1", "Coding", new DateTimeOffset(Now.AddHours(-2), TimeSpan.FromHours(1)), null));
		state.LastWork.Should().BeNull();
	}

	[Fact]
	public async Task GetState_WhileIdle_SaysWhenTheLastWorkEnded()
	{
		SetRecentEntries(Scheduled(5, Now.AddDays(-5).AddHours(2), Now.AddDays(-5).AddHours(4)));

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.LastWork!.EndTime.Should().Be(new DateTimeOffset(Now.AddDays(-5).AddHours(4), TimeSpan.FromHours(1)));
	}

	[Fact]
	public async Task GetState_WhileIdle_OffersMostRecentWork()
	{
		SetRecentEntries(Finished("OLD-1", Now.AddDays(-2)), Finished("NEW-1", Now.AddHours(-1)), Finished("MID-1", Now.AddDays(-1)));

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.ActiveWork.Should().BeNull();
		state.LastWork!.TicketId.Should().Be("NEW-1");
	}

	[Fact]
	public async Task GetState_WhileIdle_DoesNotOfferWorkOlderThanMaxAge()
	{
		// Same calendar day as the limit, but before it: the range query returns whole days
		SetRecentEntries(Finished("OLD-1", Now - MaxAge - TimeSpan.FromHours(1)));

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.LastWork.Should().BeNull();
	}

	[Fact]
	public async Task GetState_WhileIdle_OffersWorkExactlyAtMaxAge()
	{
		SetRecentEntries(Finished("EDGE-1", Now - MaxAge));

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.LastWork!.TicketId.Should().Be("EDGE-1");
	}

	[Fact]
	public async Task GetState_QueriesEntriesWithinMaxAge()
	{
		await _host.GetStateAsync(MaxAge, TestToken);

		_workEntries.Verify(s => s.GetWorkEntriesByDateRangeAsync(Now - MaxAge, Now, It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task GetState_DuringScheduledWork_ReturnsItWithLocalOffset()
	{
		var meeting = Scheduled(5, Now.AddMinutes(-15), Now.AddMinutes(15));
		SetRecentEntries(Entry("PROJ-1", Now.AddHours(-2), "Coding"), meeting);
		SetScheduledWork(meeting);

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.ScheduledWork.Should().Be(new RemoteScheduledWork(
			5,
			null,
			"Standup",
			new DateTimeOffset(Now.AddMinutes(-15), TimeSpan.FromHours(1)),
			new DateTimeOffset(Now.AddMinutes(15), TimeSpan.FromHours(1))));
	}

	[Fact]
	public async Task GetState_DuringScheduledWork_OffersTheWorkFinishedBeforeIt()
	{
		var meeting = Scheduled(5, Now.AddMinutes(-15), Now.AddMinutes(15));
		SetRecentEntries(Finished("PROJ-1", Now.AddHours(-2), "Coding"), meeting);
		SetScheduledWork(meeting);

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.LastWork!.TicketId.Should().Be("PROJ-1");
	}

	[Fact]
	public async Task GetState_WhileIdle_OffersTheMostRecentlyFinishedWork()
	{
		// The long one started first but finished last, as the window orders it
		SetRecentEntries(
			new WorkEntryBuilder().WithTicketId("LONG-1").WithTimes(Now.AddHours(-4), Now.AddHours(-1)).Build(),
			Finished("SHORT-1", Now.AddHours(-3)));

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.LastWork!.TicketId.Should().Be("LONG-1");
	}

	[Fact]
	public async Task GetState_DoesNotOfferWorkPlannedForLater()
	{
		SetRecentEntries(Finished("PROJ-1", Now.AddHours(-2), "Coding"), Scheduled(5, Now.AddHours(1), Now.AddHours(2)));

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.LastWork!.TicketId.Should().Be("PROJ-1");
	}

	[Fact]
	public async Task GetState_RaisesStateChangedAtMidnight()
	{
		SetRecentEntries(Scheduled(5, Now.AddMinutes(-15), Now.AddMinutes(15)));
		var raised = 0;
		_host.StateChanged += (_, _) => raised++;

		await _host.GetStateAsync(MaxAge, TestToken);

		_timeProvider.Timers.Should().ContainSingle().Which.DueTime.Should().Be(TimeSpan.FromHours(12));
		_timeProvider.Timers[0].Fire();
		raised.Should().Be(1);
	}

	[Fact]
	public async Task GetState_ReplacesTheTimerOfThePreviousRead()
	{
		SetRecentEntries(Scheduled(5, Now.AddMinutes(30), Now.AddMinutes(60)));
		await _host.GetStateAsync(MaxAge, TestToken);

		SetRecentEntries();
		await _host.GetStateAsync(MaxAge, TestToken);

		_timeProvider.Timers.Should().HaveCount(2);
		_timeProvider.Timers[0].IsDisposed.Should().BeTrue();
		_timeProvider.Timers[1].IsDisposed.Should().BeFalse();
	}

	[Fact]
	public async Task GetState_SumsTheTimeWorkedTodayAndThisWeek()
	{
		// Now is Wednesday noon
		SetRecentEntries(
			Scheduled(1, new DateTime(2026, 11, 1, 10, 0, 0), new DateTime(2026, 11, 1, 12, 0, 0)), // Sunday, last week
			Scheduled(2, new DateTime(2026, 11, 2, 9, 0, 0), new DateTime(2026, 11, 2, 11, 0, 0)), // Monday
			Scheduled(3, new DateTime(2026, 11, 3, 23, 0, 0), new DateTime(2026, 11, 4, 1, 0, 0)), // over midnight
			Scheduled(4, Now.AddHours(-4), Now.AddHours(-2)),
			Entry("PROJ-1", Now.AddHours(-1), "Coding"),
			Scheduled(5, Now.AddHours(3), Now.AddHours(4))); // later today

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.WorkedTime.Should().Be(new RemoteWorkedTime(TimeSpan.FromHours(4), TimeSpan.FromHours(7), true, TimeSpan.FromHours(8), TimeSpan.FromHours(40)));
	}

	[Fact]
	public async Task GetState_CountsScheduledWorkInProgressUpToNow()
	{
		SetRecentEntries(Scheduled(5, Now.AddMinutes(-15), Now.AddMinutes(15)));

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.WorkedTime.Should().Be(new RemoteWorkedTime(TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15), true, TimeSpan.FromHours(8), TimeSpan.FromHours(40)));
	}

	[Fact]
	public async Task GetState_TakesTheTargetsFromTheSettings()
	{
		_settings.DailyTargetHours = 7.5;

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.WorkedTime.DailyTarget.Should().Be(TimeSpan.FromHours(7.5));
		state.WorkedTime.WeeklyTarget.Should().Be(TimeSpan.FromHours(37.5));
	}

	[Fact]
	public async Task GetState_WhileIdle_WorkedTimeIsNotRunning()
	{
		SetRecentEntries(Scheduled(5, Now.AddHours(-2), Now.AddHours(-1)));

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.WorkedTime.IsRunning.Should().BeFalse();
	}

	[Fact]
	public async Task GetWorkedTime_ForAnEarlierDay_CountsThatDayOnly()
	{
		// Now is Wednesday noon
		SetRecentEntries(
			Scheduled(1, new DateTime(2026, 11, 1, 23, 0, 0), new DateTime(2026, 11, 2, 1, 0, 0)), // over midnight into Monday
			Scheduled(2, new DateTime(2026, 11, 2, 9, 0, 0), new DateTime(2026, 11, 2, 11, 30, 0)),
			Scheduled(3, new DateTime(2026, 11, 3, 9, 0, 0), new DateTime(2026, 11, 3, 10, 0, 0)));

		var summary = await _host.GetWorkedTimeAsync(new DateOnly(2026, 11, 2), RemoteWorkedTimePeriod.Day, TestToken);

		summary.Should().Be(new RemoteWorkedTimeSummary(new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 2), TimeSpan.FromHours(3.5), TimeSpan.FromHours(8)));
	}

	[Fact]
	public async Task GetWorkedTime_ForAWeek_CountsMondayToSunday()
	{
		SetRecentEntries(
			Scheduled(1, new DateTime(2026, 10, 25, 9, 0, 0), new DateTime(2026, 10, 25, 10, 0, 0)), // the Sunday before
			Scheduled(2, new DateTime(2026, 10, 26, 9, 0, 0), new DateTime(2026, 10, 26, 11, 0, 0)),
			Scheduled(3, new DateTime(2026, 11, 1, 9, 0, 0), new DateTime(2026, 11, 1, 10, 0, 0)),
			Scheduled(4, new DateTime(2026, 11, 2, 9, 0, 0), new DateTime(2026, 11, 2, 10, 0, 0))); // the Monday after

		var summary = await _host.GetWorkedTimeAsync(new DateOnly(2026, 10, 28), RemoteWorkedTimePeriod.Week, TestToken);

		summary.Should().Be(new RemoteWorkedTimeSummary(new DateOnly(2026, 10, 26), new DateOnly(2026, 11, 1), TimeSpan.FromHours(3), TimeSpan.FromHours(40)));
	}

	[Fact]
	public async Task GetWorkedTime_ForToday_CountsUpToNow()
	{
		SetRecentEntries(Entry("PROJ-1", Now.AddHours(-1), "Coding"), Scheduled(5, Now.AddHours(2), Now.AddHours(3)));

		var summary = await _host.GetWorkedTimeAsync(DateOnly.FromDateTime(Now), RemoteWorkedTimePeriod.Day, TestToken);

		summary.Worked.Should().Be(TimeSpan.FromHours(1));
	}

	[Fact]
	public async Task GetWorkedTime_QueriesFromTheDayBefore()
	{
		await _host.GetWorkedTimeAsync(new DateOnly(2026, 11, 2), RemoteWorkedTimePeriod.Week, TestToken);

		_workEntries.Verify(s => s.GetWorkEntriesByDateRangeAsync(new DateTime(2026, 11, 1), new DateTime(2026, 11, 8), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task GetState_WithShortMaxAge_StillQueriesTheWholeWeek()
	{
		await _host.GetStateAsync(TimeSpan.FromDays(1), TestToken);

		_workEntries.Verify(s => s.GetWorkEntriesByDateRangeAsync(new DateTime(2026, 11, 2), Now, It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StopWork_DuringScheduledWork_EndsTheCurrentWork()
	{
		SetScheduledWork(Scheduled(5, Now.AddMinutes(-15), Now.AddMinutes(15)));
		_worklogState
			.Setup(s => s.StopCurrentWorkAsync(It.IsAny<CancellationToken>()))
			.Callback(() => SetScheduledWork(null))
			.ReturnsAsync(Result.Success<WorkEntry?>(null));

		var result = await _host.StopWorkAsync(TestToken);

		result.IsSuccess.Should().BeTrue();
		_worklogState.Verify(s => s.StopCurrentWorkAsync(It.IsAny<CancellationToken>()), Times.Once);
		VerifySuccessReported("WorkStopped: Standup");
	}

	[Fact]
	public async Task ResumeLastWork_WithWorkOlderThanMaxAge_FailsWithoutStarting()
	{
		SetRecentEntries(Finished("OLD-1", Now - MaxAge - TimeSpan.FromHours(1)));

		var result = await _host.ResumeLastWorkAsync(MaxAge, TestToken);

		result.ErrorCategory.Should().Be(PluginErrorCategory.NotFound);
		_worklogState.Verify(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Theory]
	[InlineData(PomodoroPhase.Idle, StatusIndicatorState.Idle)]
	[InlineData(PomodoroPhase.Work, StatusIndicatorState.Work)]
	[InlineData(PomodoroPhase.ShortBreak, StatusIndicatorState.ShortBreak)]
	[InlineData(PomodoroPhase.LongBreak, StatusIndicatorState.LongBreak)]
	public async Task GetState_MapsPomodoro(PomodoroPhase phase, StatusIndicatorState expected)
	{
		_pomodoro.Setup(p => p.GetSnapshot()).Returns(new PomodoroSnapshot(phase, TimeSpan.FromMinutes(3), TimeSpan.FromMinutes(5), 1, 4, true));

		var state = await _host.GetStateAsync(MaxAge, TestToken);

		state.Pomodoro.Should().Be(new RemotePomodoroState(expected, TimeSpan.FromMinutes(3), 1, 4));
	}

	[Fact]
	public void StateChanged_IsRaisedForEverySourceOfChange()
	{
		var raised = 0;
		_host.StateChanged += (_, _) => raised++;

		_worklogState.Raise(s => s.CurrentWorkChanged += null, _worklogState.Object, Entry("PROJ-1", Now));
		_worklogState.Raise(s => s.WorkEntriesModified += null, EventArgs.Empty);
		_pomodoro.Raise(p => p.PhaseChanged += null, _pomodoro.Object, PomodoroPhase.Work);

		raised.Should().Be(3);
	}

	[Fact]
	public void StateChanged_IsRaisedWhenTheDailyTargetChanges()
	{
		var raised = 0;
		_host.StateChanged += (_, _) => raised++;

		_settings.DailyTargetHours = 6;
		_settingsService.Raise(s => s.SettingsChanged += null, EventArgs.Empty);

		raised.Should().Be(1);
	}

	[Fact]
	public void StateChanged_IsNotRaisedForOtherSettings()
	{
		var raised = 0;
		_host.StateChanged += (_, _) => raised++;

		_settings.StartMinimized = true;
		_settingsService.Raise(s => s.SettingsChanged += null, EventArgs.Empty);

		raised.Should().Be(0);
	}

	[Fact]
	public async Task StartWork_RunsOnUiThreadAndReturnsTheEntry()
	{
		_worklogState
			.Setup(s => s.StartTrackingAsync("PROJ-1", "Coding", It.IsAny<CancellationToken>()))
			.Callback(() => _uiDispatcher.IsInside.Should().BeTrue())
			.ReturnsAsync(Result.Success(new WorkEntryBuilder().WithId(5).WithTicketId("PROJ-1").WithDescription("Coding").WithStartTime(Now).Active().Build()));

		var result = await _host.StartWorkAsync("PROJ-1", "Coding", TestToken);

		result.IsSuccess.Should().BeTrue();
		result.Value!.Entry.Should().Be(new RemoteWorkEntry(5, "PROJ-1", "Coding", new DateTimeOffset(Now, TimeSpan.FromHours(1)), null));
		_worklogState.Verify(s => s.StartTrackingAsync("PROJ-1", "Coding", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StartWork_WhenAnotherEntryHasTheMinute_SaysSoWithoutAskingForTimes()
	{
		_worklogState
			.Setup(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Failure<WorkEntry>(WorkEntryErrors.Overlap));

		var result = await _host.StartWorkAsync("PROJ-1", "Coding", TestToken);

		result.Error.Should().Be("RemoteStartOverlap");
	}

	[Fact]
	public async Task StopWork_ReportsFailureFromService()
	{
		_worklogState
			.Setup(s => s.StopCurrentWorkAsync(It.IsAny<CancellationToken>()))
			.Callback(() => _uiDispatcher.IsInside.Should().BeTrue())
			.ReturnsAsync(Result.Failure<WorkEntry?>("Nope."));

		var result = await _host.StopWorkAsync(TestToken);

		result.IsFailure.Should().BeTrue();
		result.Error.Should().Be("Nope.");
	}

	[Fact]
	public async Task ResumeLastWork_StartsTicketAndDescriptionOfMostRecentEntry()
	{
		SetRecentEntries(Finished("PROJ-1", Now.AddHours(-1), "Coding"));
		_worklogState
			.Setup(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(Entry("PROJ-1", Now, "Coding")));

		var result = await _host.ResumeLastWorkAsync(MaxAge, TestToken);

		result.IsSuccess.Should().BeTrue();
		_worklogState.Verify(s => s.StartTrackingAsync("PROJ-1", "Coding", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task ResumeLastWork_DuringScheduledWork_ResumesTheWorkBeforeIt()
	{
		var meeting = Scheduled(5, Now.AddMinutes(-15), Now.AddMinutes(15));
		SetRecentEntries(Finished("PROJ-1", Now.AddHours(-2), "Coding"), meeting);
		SetScheduledWork(meeting);
		_worklogState
			.Setup(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(Entry("PROJ-1", Now, "Coding")));

		var result = await _host.ResumeLastWorkAsync(MaxAge, TestToken);

		result.IsSuccess.Should().BeTrue();
		_worklogState.Verify(s => s.StartTrackingAsync("PROJ-1", "Coding", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task ResumeLastWork_WhileTracking_FailsWithoutStarting()
	{
		var active = Entry("PROJ-1", Now.AddHours(-1), "Coding");
		_worklogState.Setup(s => s.ActiveWork).Returns(active);
		SetRecentEntries(active);

		var result = await _host.ResumeLastWorkAsync(MaxAge, TestToken);

		result.Error.Should().Be("RemoteWorkAlreadyTracked");
		_worklogState.Verify(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task ResumeLastWork_WithoutRecentWork_Fails()
	{
		var result = await _host.ResumeLastWorkAsync(MaxAge, TestToken);

		result.IsFailure.Should().BeTrue();
		result.ErrorCategory.Should().Be(PluginErrorCategory.NotFound);
	}

	[Fact]
	public async Task ShiftActiveWorkStart_ShiftsWhatIsRunningInTheDatabase()
	{
		var start = Now.AddHours(-1);
		_worklogState.Setup(s => s.ActiveWork).Returns(Entry("PROJ-1", start, "Coding"));
		_worklogState
			.Setup(s => s.ShiftActiveWorkStartAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
			.Callback(() => _uiDispatcher.IsInside.Should().BeTrue())
			.ReturnsAsync(Result.Success());

		var result = await _host.ShiftActiveWorkStartAsync(TimeSpan.FromMinutes(-5), TestToken);

		result.IsSuccess.Should().BeTrue();
		_worklogState.Verify(s => s.ShiftActiveWorkStartAsync(TimeSpan.FromMinutes(-5), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task ShiftActiveWorkStart_IntoTheFuture_FailsWithoutUpdating()
	{
		_worklogState.Setup(s => s.ActiveWork).Returns(Entry("PROJ-1", Now.AddMinutes(-1)));

		var result = await _host.ShiftActiveWorkStartAsync(TimeSpan.FromMinutes(5), TestToken);

		result.IsFailure.Should().BeTrue();
		result.ErrorCategory.Should().Be(PluginErrorCategory.Validation);
		VerifyNoUpdate();
	}

	[Fact]
	public async Task ShiftActiveWorkStart_WhileIdle_FailsWithoutUpdating()
	{
		var result = await _host.ShiftActiveWorkStartAsync(TimeSpan.FromMinutes(-5), TestToken);

		result.IsFailure.Should().BeTrue();
		result.ErrorCategory.Should().Be(PluginErrorCategory.NotFound);
		VerifyNoUpdate();
	}

	private static readonly DateTimeOffset MeetingStart = new(2026, 11, 4, 10, 0, 0, TimeSpan.FromHours(1));
	private static readonly DateTimeOffset MeetingEnd = MeetingStart.AddMinutes(30);

	private static OverlapAdjustment Adjustment(OverlapAdjustmentKind kind, DateTime? originalEnd) =>
		new(1, "PROJ-1", null, kind, Now.AddHours(-3), originalEnd, null, null);

	private void SetOverlapPlan(params OverlapAdjustment[] adjustments)
	{
		_worklogState
			.Setup(s => s.ComputeOverlapResolutionAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new OverlapResolutionPlan { Adjustments = adjustments });
	}

	[Fact]
	public async Task AddWorkEntry_WithoutOverlap_CreatesItWithTheGivenTimesAndReturnsIt()
	{
		SetOverlapPlan();
		_worklogState
			.Setup(s => s.CreateWorkEntryAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.Callback(() => _uiDispatcher.IsInside.Should().BeTrue())
			.ReturnsAsync(Result.Success(Scheduled(9, MeetingStart.DateTime, MeetingEnd.DateTime)));

		var result = await _host.AddWorkEntryAsync(null, "Standup", MeetingStart, MeetingEnd, TestToken);

		result.IsSuccess.Should().BeTrue();
		result.Value!.Entry.Should().Be(new RemoteWorkEntry(9, null, "Standup", MeetingStart, MeetingEnd));
		_worklogState.Verify(s => s.CreateWorkEntryAsync(null, MeetingStart.DateTime, "Standup", MeetingEnd.DateTime, It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task AddWorkEntry_ConvertsTimesToLocal()
	{
		SetOverlapPlan();
		_worklogState
			.Setup(s => s.CreateWorkEntryAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(Entry(null, Now)));

		await _host.AddWorkEntryAsync(null, "Standup", MeetingStart.ToUniversalTime(), null, TestToken);

		_worklogState.Verify(s => s.CreateWorkEntryAsync(null, MeetingStart.DateTime, "Standup", null, It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task AddWorkEntry_OverlappingActiveWork_ClosesIt()
	{
		SetOverlapPlan(Adjustment(OverlapAdjustmentKind.TrimEnd, null));
		_worklogState
			.Setup(s => s.CreateWorkEntryWithResolutionAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<OverlapResolutionPlan>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(Entry(null, Now)));

		var result = await _host.AddWorkEntryAsync(null, "Standup", MeetingStart, MeetingEnd, TestToken);

		result.IsSuccess.Should().BeTrue();
		_worklogState.Verify(s => s.CreateWorkEntryWithResolutionAsync(null, MeetingStart.DateTime, "Standup", MeetingEnd.DateTime, It.IsAny<OverlapResolutionPlan>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task AddWorkEntry_OverlappingActiveWork_ReturnsItEnded()
	{
		SetOverlapPlan(Adjustment(OverlapAdjustmentKind.TrimEnd, null));
		_worklogState
			.Setup(s => s.CreateWorkEntryWithResolutionAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<OverlapResolutionPlan>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(Scheduled(9, MeetingStart.DateTime, MeetingEnd.DateTime)));
		_workEntries
			.Setup(s => s.GetWorkEntryByIdAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new WorkEntryBuilder().WithId(1).WithTicketId("PROJ-1").WithTimes(Now.AddHours(-3), MeetingStart.DateTime).Build());

		var result = await _host.AddWorkEntryAsync(null, "Standup", MeetingStart, MeetingEnd, TestToken);

		result.Value!.EndedWork.Should().Equal(new RemoteWorkEntry(1, "PROJ-1", null, new DateTimeOffset(Now.AddHours(-3), TimeSpan.FromHours(1)), MeetingStart));
	}

	[Fact]
	public async Task StartWork_ReturnsTheWorkItEnded()
	{
		var active = new WorkEntryBuilder().WithId(3).WithTicketId("PROJ-1").WithStartTime(Now.AddHours(-1)).Active().Build();
		_worklogState.Setup(s => s.ActiveWork).Returns(active);
		_worklogState
			.Setup(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(new WorkEntryBuilder().WithId(5).WithTicketId("PROJ-2").WithStartTime(Now).Active().Build()));
		_workEntries
			.Setup(s => s.GetWorkEntryByIdAsync(3, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new WorkEntryBuilder().WithId(3).WithTicketId("PROJ-1").WithTimes(Now.AddHours(-1), Now).Build());

		var result = await _host.StartWorkAsync("PROJ-2", null, TestToken);

		result.Value!.EndedWork.Should().ContainSingle().Which.Should().Be(new RemoteWorkEntry(3, "PROJ-1", null, new DateTimeOffset(Now.AddHours(-1), TimeSpan.FromHours(1)), new DateTimeOffset(Now, TimeSpan.FromHours(1))));
	}

	[Fact]
	public async Task StartWork_ScheduledWorkLeftAsItWas_IsNotReturnedAsEnded()
	{
		var meeting = Scheduled(4, Now.AddMinutes(-10), Now.AddMinutes(20));
		SetScheduledWork(meeting);
		_worklogState
			.Setup(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(new WorkEntryBuilder().WithId(5).WithTicketId("PROJ-2").WithStartTime(Now).Active().Build()));
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(4, It.IsAny<CancellationToken>())).ReturnsAsync(meeting);

		var result = await _host.StartWorkAsync("PROJ-2", null, TestToken);

		result.Value!.EndedWork.Should().BeEmpty();
	}

	[Theory]
	[InlineData(OverlapAdjustmentKind.Delete)]
	[InlineData(OverlapAdjustmentKind.Split)]
	[InlineData(OverlapAdjustmentKind.TrimStart)]
	[InlineData(OverlapAdjustmentKind.TrimEnd)]
	public async Task AddWorkEntry_ThatWouldChangeCompletedEntry_FailsWithoutTouchingAnything(OverlapAdjustmentKind kind)
	{
		SetOverlapPlan(Adjustment(kind, Now.AddHours(-1)));

		var result = await _host.AddWorkEntryAsync(null, "Standup", MeetingStart, MeetingEnd, TestToken);

		result.IsFailure.Should().BeTrue();
		result.ErrorCategory.Should().Be(PluginErrorCategory.Validation);
		_worklogState.Verify(s => s.CreateWorkEntryAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
		_worklogState.Verify(s => s.CreateWorkEntryWithResolutionAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<OverlapResolutionPlan>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task AddWorkEntry_LaterTodayWithAnEnd_CreatesIt()
	{
		SetOverlapPlan();
		_worklogState
			.Setup(s => s.CreateWorkEntryAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(Entry(null, Now)));
		var start = new DateTimeOffset(Now.AddHours(2), MeetingStart.Offset);

		var result = await _host.AddWorkEntryAsync(null, "Review", start, start.AddMinutes(30), TestToken);

		result.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task AddWorkEntry_LaterTodayWithoutAnEnd_Fails()
	{
		var start = new DateTimeOffset(Now.AddHours(2), MeetingStart.Offset);

		var result = await _host.AddWorkEntryAsync(null, "Review", start, null, TestToken);

		result.IsFailure.Should().BeTrue();
		result.Error.Should().Be("RemoteStartInFuture");
		_worklogState.Verify(s => s.CreateWorkEntryAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task AddWorkEntry_EndingBeforeItStarts_SaysSo()
	{
		var result = await _host.AddWorkEntryAsync(null, "Standup", MeetingEnd, MeetingStart, TestToken);

		result.Error.Should().Be("ErrorInvalidEndTime");
		_worklogState.Verify(s => s.CreateWorkEntryAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task AddWorkEntry_EndingOnAWrongDay_SaysItIsTooLong()
	{
		var result = await _host.AddWorkEntryAsync(null, "Standup", MeetingStart, MeetingEnd.AddDays(1), TestToken);

		result.Error.Should().Be("RemoteEntryTooLong");
		_worklogState.Verify(s => s.CreateWorkEntryAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task AddWorkEntry_OverMidnightUpTo24Hours_CreatesIt()
	{
		SetOverlapPlan();
		_worklogState
			.Setup(s => s.CreateWorkEntryAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(Entry(null, Now)));

		var result = await _host.AddWorkEntryAsync(null, "Release", MeetingStart, MeetingStart.AddDays(1), TestToken);

		result.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task AddWorkEntry_OnALaterDay_Fails()
	{
		var result = await _host.AddWorkEntryAsync(null, "Standup", MeetingStart.AddDays(1), MeetingEnd.AddDays(1), TestToken);

		result.IsFailure.Should().BeTrue();
		result.ErrorCategory.Should().Be(PluginErrorCategory.Validation);
		result.Error.Should().Be("RemoteEntryAfterToday");
		_worklogState.Verify(s => s.CreateWorkEntryAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task GetSuggestions_AsksForTodayAndConvertsItems()
	{
		var start = Now.AddHours(1);
		SetSuggestionGroups(
			Group("O365 Calendar", Suggestion("Standup", null, "O365 Calendar", start, start.AddMinutes(15))),
			Group("Jira", Suggestion("Fix login", "PROJ-1", "Jira")));

		var suggestions = await _host.GetSuggestionsAsync(TestToken);

		_suggestions.Verify(o => o.GetGroupedSuggestionsAsync(Now.Date, It.IsAny<CancellationToken>()), Times.Once);
		suggestions.FailedSources.Should().BeEmpty();
		suggestions.Items.Should().Equal(
			new RemoteSuggestion(
				"Standup",
				null,
				new DateTimeOffset(start, TimeSpan.FromHours(1)),
				new DateTimeOffset(start.AddMinutes(15), TimeSpan.FromHours(1)),
				"O365 Calendar"),
			new RemoteSuggestion("Fix login", "PROJ-1", null, null, "Jira"));
	}

	[Fact]
	public async Task GetSuggestions_WritesTheTextsAsAnEntryDoes()
	{
		SetSuggestionGroups(Group("Jira", Suggestion(" Fix login ", " proj-1 ", "Jira"), Suggestion("Standup", " ", "Jira"), Suggestion(" ", "PROJ-2", "Jira")));

		var suggestions = await _host.GetSuggestionsAsync(TestToken);

		Assert.Equal(
			[
				new RemoteSuggestion("Fix login", "PROJ-1", null, null, "Jira"),
				new RemoteSuggestion("Standup", null, null, null, "Jira"),
				new RemoteSuggestion(string.Empty, "PROJ-2", null, null, "Jira")
			],
			suggestions.Items);
	}

	[Fact]
	public async Task GetSuggestions_WithFailingPlugin_KeepsTheOthersAndNamesTheFailure()
	{
		SetSuggestionGroups(
			Group("O365 Calendar", error: "Not signed in."),
			Group("Jira", Suggestion("Fix login", "PROJ-1", "Jira")));

		var suggestions = await _host.GetSuggestionsAsync(TestToken);

		suggestions.FailedSources.Should().Equal(new RemoteFailedSource("O365 Calendar", "Not signed in."));
		suggestions.Items.Should().ContainSingle().Which.TicketId.Should().Be("PROJ-1");
	}

	private void SetSuggestionGroups(params SuggestionGroup[] groups)
	{
		_suggestions
			.Setup(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(groups);
	}

	private static SuggestionGroup Group(string name, params WorkSuggestion[] items) => new()
	{
		PluginId = name,
		PluginName = name,
		Items = items
	};

	private static SuggestionGroup Group(string name, string error) => new()
	{
		PluginId = name,
		PluginName = name,
		Items = [],
		Error = error
	};

	private static WorkSuggestion Suggestion(string title, string? ticketId, string source, DateTime? start = null, DateTime? end = null) => new()
	{
		Title = title,
		TicketId = ticketId,
		StartTime = start,
		EndTime = end,
		Source = source,
		SourceId = title
	};

	[Fact]
	public void GetFavorites_KeepsOrderAndValues()
	{
		var support = new FavoriteWorkItem { Name = "Support", TicketId = "PROJ-2", Description = "Helping out" };
		var meeting = new FavoriteWorkItem { Name = "Meeting", ShowAsTemplate = true };
		_settings.FavoriteWorkItems = [support, meeting];

		_host.GetFavorites().Should().Equal(
			new RemoteFavorite(support.Id, "Support", "PROJ-2", "Helping out", false),
			new RemoteFavorite(meeting.Id, "Meeting", null, null, true));
	}

	[Fact]
	public void GetFavorites_WritesTheTextsAsAnEntryDoes()
	{
		var support = new FavoriteWorkItem { Name = "Support", TicketId = " proj-2", Description = "Helping out " };
		var meeting = new FavoriteWorkItem { Name = "Meeting", TicketId = " ", Description = "Weekly" };
		_settings.FavoriteWorkItems = [support, meeting];

		Assert.Equal(
			[
				new RemoteFavorite(support.Id, "Support", "PROJ-2", "Helping out", false),
				new RemoteFavorite(meeting.Id, "Meeting", null, "Weekly", false)
			],
			_host.GetFavorites());
	}

	[Fact]
	public void GetFavorites_KeepsTheTextsOfATemplate()
	{
		var call = new FavoriteWorkItem { Name = "Call", Description = "Call with ", ShowAsTemplate = true };
		_settings.FavoriteWorkItems = [call];

		Assert.Equal([new RemoteFavorite(call.Id, "Call", null, "Call with ", true)], _host.GetFavorites());
	}

	private static FavoriteWorkItem Favorite(string name, string? ticketId = null) => new() { Name = name, TicketId = ticketId };

	private static TicketRule Rule(TicketRuleMatch match, string text, string ticketId) => new() { Match = match, Text = text, TicketId = ticketId };

	[Fact]
	public async Task AddFavorite_AddsItAtTheEndAndReturnsItWithItsId()
	{
		_settings.FavoriteWorkItems = [Favorite("Support")];

		var result = await _host.AddFavoriteAsync("Standup", "arch-42", " ", false, null, TestToken);

		_settings.FavoriteWorkItems.Should().HaveCount(2);
		var added = _settings.FavoriteWorkItems[1];
		added.Name.Should().Be("Standup");
		added.TicketId.Should().Be("ARCH-42");
		added.Description.Should().BeNull();
		result.Value.Should().Be(new RemoteFavorite(added.Id, "Standup", "ARCH-42", null, false));
		_trayIcon.Verify(t => t.RefreshFavoritesMenu(), Times.Once);
		VerifySuccessReported("RemoteFavoriteAdded: Standup");
		_uiDispatcher.IsInside.Should().BeFalse();
	}

	[Theory]
	[InlineData(1, "Standup", "Support", "Review")]
	[InlineData(2, "Support", "Standup", "Review")]
	[InlineData(3, "Support", "Review", "Standup")]
	[InlineData(9, "Support", "Review", "Standup")]
	public async Task AddFavorite_AtAPosition_PutsItThere(int position, params string[] expected)
	{
		_settings.FavoriteWorkItems = [Favorite("Support"), Favorite("Review")];

		await _host.AddFavoriteAsync("Standup", null, null, false, position, TestToken);

		_settings.FavoriteWorkItems.Select(f => f.Name).Should().Equal(expected);
	}

	[Theory]
	[InlineData(" ", 1, "RemoteFavoriteNeedsName")]
	[InlineData("Standup", 0, "RemoteFavoritePositionInvalid")]
	public async Task AddFavorite_WithoutANameOrBeforeTheFirstPlace_FailsAndSavesNothing(string name, int position, string error)
	{
		var result = await _host.AddFavoriteAsync(name, null, null, false, position, TestToken);

		result.IsFailure.Should().BeTrue();
		result.Error.Should().Be(error);
		result.ErrorCategory.Should().Be(PluginErrorCategory.Validation);
		_settings.FavoriteWorkItems.Should().BeEmpty();
		_settingsService.Verify(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()), Times.Never);
		_feedback.Verify(f => f.ReportFailureAsync(error, It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task UpdateFavorite_ChangesOnlyWhatIsGiven()
	{
		var support = new FavoriteWorkItem { Name = "Support", TicketId = "PROJ-2", Description = "Helping out", ShowAsTemplate = true };
		_settings.FavoriteWorkItems = [Favorite("Standup"), support];

		var result = await _host.UpdateFavoriteAsync(support.Id, new RemoteFavoriteChanges(TicketId: "proj-3"), TestToken);

		result.Value.Should().Be(new RemoteFavorite(support.Id, "Support", "PROJ-3", "Helping out", true));
		_settings.FavoriteWorkItems.Select(f => f.Name).Should().Equal("Standup", "Support");
		_settings.FavoriteWorkItems[1].TicketId.Should().Be("PROJ-3");
		_trayIcon.Verify(t => t.RefreshFavoritesMenu(), Times.Once);
		VerifySuccessReported("RemoteFavoriteUpdated: Support");
	}

	[Fact]
	public async Task UpdateFavorite_EmptyTexts_RemoveTheTicketAndTheDescription()
	{
		var support = new FavoriteWorkItem { Name = "Support", TicketId = "PROJ-2", Description = "Helping out" };
		_settings.FavoriteWorkItems = [support];

		var result = await _host.UpdateFavoriteAsync(support.Id, new RemoteFavoriteChanges(TicketId: "", Description: ""), TestToken);

		result.Value.Should().Be(new RemoteFavorite(support.Id, "Support", null, null, false));
	}

	[Fact]
	public async Task UpdateFavorite_WithAPosition_MovesIt()
	{
		var review = Favorite("Review");
		_settings.FavoriteWorkItems = [Favorite("Support"), Favorite("Standup"), review];

		await _host.UpdateFavoriteAsync(review.Id, new RemoteFavoriteChanges(Position: 1), TestToken);

		_settings.FavoriteWorkItems.Select(f => f.Name).Should().Equal("Review", "Support", "Standup");
	}

	[Fact]
	public async Task UpdateFavorite_BeforeTheFirstPlace_FailsAndSavesNothing()
	{
		var review = Favorite("Review");
		_settings.FavoriteWorkItems = [Favorite("Support"), review];

		var result = await _host.UpdateFavoriteAsync(review.Id, new RemoteFavoriteChanges(Position: 0), TestToken);

		result.Error.Should().Be("RemoteFavoritePositionInvalid");
		result.ErrorCategory.Should().Be(PluginErrorCategory.Validation);
		_settingsService.Verify(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task TicketRuleChange_WhenSavingFails_FailsWithTheReason()
	{
		_settingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new IOException("Disk full."));

		var result = await _host.SetTicketRuleAsync(new RemoteTicketRule(RemoteTicketRuleMatch.Contains, "Standup", "ARCH-42"), TestToken);

		result.Error.Should().Be("RemoteActionFailed: Disk full.");
		result.ErrorCategory.Should().Be(PluginErrorCategory.Internal);
		_suggestionCache.Verify(c => c.Invalidate(), Times.Never);
	}

	[Fact]
	public async Task UpdateFavorite_EmptyName_FailsAndSavesNothing()
	{
		var support = Favorite("Support");
		_settings.FavoriteWorkItems = [support];

		var result = await _host.UpdateFavoriteAsync(support.Id, new RemoteFavoriteChanges(Name: " "), TestToken);

		result.Error.Should().Be("RemoteFavoriteNeedsName");
		result.ErrorCategory.Should().Be(PluginErrorCategory.Validation);
		_settings.FavoriteWorkItems[0].Name.Should().Be("Support");
	}

	[Fact]
	public async Task UpdateAndRemoveFavorite_UnknownId_AreNotFound()
	{
		_settings.FavoriteWorkItems = [Favorite("Support")];
		var id = Guid.NewGuid();

		var updated = await _host.UpdateFavoriteAsync(id, new RemoteFavoriteChanges(Name: "Other"), TestToken);
		var removed = await _host.RemoveFavoriteAsync(id, TestToken);

		updated.ErrorCategory.Should().Be(PluginErrorCategory.NotFound);
		removed.ErrorCategory.Should().Be(PluginErrorCategory.NotFound);
		removed.Error.Should().Be($"RemoteFavoriteNotFound: {id}");
		_settings.FavoriteWorkItems.Should().ContainSingle();
		_settingsService.Verify(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task RemoveFavorite_RemovesItAndReturnsItAsItWas()
	{
		var support = Favorite("Support", "PROJ-2");
		_settings.FavoriteWorkItems = [Favorite("Standup"), support];

		var result = await _host.RemoveFavoriteAsync(support.Id, TestToken);

		result.Value.Should().Be(new RemoteFavorite(support.Id, "Support", "PROJ-2", null, false));
		_settings.FavoriteWorkItems.Should().ContainSingle().Which.Name.Should().Be("Standup");
		_trayIcon.Verify(t => t.RefreshFavoritesMenu(), Times.Once);
		VerifySuccessReported("RemoteFavoriteRemoved: Support");
	}

	[Fact]
	public async Task FavoriteChange_WhenSavingFails_FailsWithTheReason()
	{
		_settingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new IOException("Disk full."));

		var result = await _host.AddFavoriteAsync("Standup", null, null, false, null, TestToken);

		result.IsFailure.Should().BeTrue();
		result.Error.Should().Be("RemoteActionFailed: Disk full.");
		result.ErrorCategory.Should().Be(PluginErrorCategory.Internal);
		_feedback.Verify(f => f.ReportFailureAsync("RemoteActionFailed: Disk full.", It.IsAny<CancellationToken>()), Times.Once);
		_trayIcon.Verify(t => t.RefreshFavoritesMenu(), Times.Never);
	}

	[Fact]
	public void GetTicketRules_LeavesOutTheKindsThisVersionDoesNotKnow()
	{
		_settings.TicketRules =
		[
			Rule(TicketRuleMatch.Contains, "Standup", "ARCH-42"),
			Rule((TicketRuleMatch)7, "^Daily", "ARCH-1"),
			Rule(TicketRuleMatch.Exact, "New Core status", "ITO-55")
		];

		_host.GetTicketRules().Should().Equal(
			new RemoteTicketRule(RemoteTicketRuleMatch.Contains, "Standup", "ARCH-42"),
			new RemoteTicketRule(RemoteTicketRuleMatch.Exact, "New Core status", "ITO-55"));
	}

	[Fact]
	public async Task SetTicketRule_AddsTheRuleTrimmedWithTheProjectCodeInUpperCase()
	{
		var result = await _host.SetTicketRuleAsync(new RemoteTicketRule(RemoteTicketRuleMatch.Exact, "  Standup KLOW ", " mo-3139 "), TestToken);

		result.Value.Should().Be(new RemoteTicketRule(RemoteTicketRuleMatch.Exact, "Standup KLOW", "MO-3139"));
		_settings.TicketRules.Should().Equal(Rule(TicketRuleMatch.Exact, "Standup KLOW", "MO-3139"));
		_suggestionCache.Verify(c => c.Invalidate(), Times.Once);
		VerifySuccessReported("RemoteTicketRuleSet: Standup KLOW, MO-3139");
	}

	[Fact]
	public async Task SetTicketRule_SameMatchAndText_ChangesTheTicketOfThatRule()
	{
		var later = Rule((TicketRuleMatch)7, "standup", "ARCH-1");
		_settings.TicketRules =
		[
			Rule(TicketRuleMatch.Contains, "Standup", "ARCH-42"),
			later,
			Rule(TicketRuleMatch.Exact, "Standup", "ITO-55")
		];

		await _host.SetTicketRuleAsync(new RemoteTicketRule(RemoteTicketRuleMatch.Contains, " standup", "MO-3139"), TestToken);

		_settings.TicketRules.Should().Equal(
			Rule(TicketRuleMatch.Contains, "standup", "MO-3139"),
			later,
			Rule(TicketRuleMatch.Exact, "Standup", "ITO-55"));
	}

	[Theory]
	[InlineData(RemoteTicketRuleMatch.Contains, " ", "ARCH-42")]
	[InlineData(RemoteTicketRuleMatch.Contains, "Standup", " ")]
	[InlineData((RemoteTicketRuleMatch)7, "Standup", "ARCH-42")]
	public async Task SetTicketRule_WithoutATextATicketOrAKnownMatch_FailsAndSavesNothing(RemoteTicketRuleMatch match, string text, string ticketId)
	{
		var result = await _host.SetTicketRuleAsync(new RemoteTicketRule(match, text, ticketId), TestToken);

		result.Error.Should().Be("RemoteTicketRuleIncomplete");
		result.ErrorCategory.Should().Be(PluginErrorCategory.Validation);
		_settings.TicketRules.Should().BeEmpty();
		_suggestionCache.Verify(c => c.Invalidate(), Times.Never);
	}

	[Fact]
	public async Task RemoveTicketRule_RemovesTheRuleWithThatMatchAndText()
	{
		_settings.TicketRules =
		[
			Rule(TicketRuleMatch.Contains, "Standup", "ARCH-42"),
			Rule(TicketRuleMatch.Exact, "Standup", "ITO-55")
		];

		var result = await _host.RemoveTicketRuleAsync(RemoteTicketRuleMatch.Exact, " STANDUP ", TestToken);

		result.Value.Should().Be(new RemoteTicketRule(RemoteTicketRuleMatch.Exact, "Standup", "ITO-55"));
		_settings.TicketRules.Should().Equal(Rule(TicketRuleMatch.Contains, "Standup", "ARCH-42"));
		_suggestionCache.Verify(c => c.Invalidate(), Times.Once);
		VerifySuccessReported("RemoteTicketRuleRemoved: Standup, ITO-55");
	}

	[Theory]
	[InlineData(RemoteTicketRuleMatch.Exact, "Standup")]
	[InlineData(RemoteTicketRuleMatch.Contains, "Daily")]
	[InlineData((RemoteTicketRuleMatch)7, "Standup")]
	public async Task RemoveTicketRule_NoSuchRule_IsNotFoundAndKeepsTheOthers(RemoteTicketRuleMatch match, string text)
	{
		_settings.TicketRules = [Rule(TicketRuleMatch.Contains, "Standup", "ARCH-42"), Rule((TicketRuleMatch)7, "Standup", "ARCH-1")];

		var result = await _host.RemoveTicketRuleAsync(match, text, TestToken);

		result.ErrorCategory.Should().Be(PluginErrorCategory.NotFound);
		result.Error.Should().Be($"RemoteTicketRuleNotFound: {text}");
		_settings.TicketRules.Should().HaveCount(2);
		_settingsService.Verify(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task ShowNewWorkEntryDialog_DoesNotWaitForTheDialogToClose()
	{
		var neverClosed = new TaskCompletionSource<bool>();
		var wasOnUiThread = false;
		_dialogs
			.Setup(d => d.ShowNewWorkEntryDialogAsync("PROJ-1", "Coding", null, null, null))
			.Callback(() => wasOnUiThread = _uiDispatcher.IsInside)
			.Returns(neverClosed.Task);

		var result = await _host.ShowNewWorkEntryDialogAsync("PROJ-1", "Coding", TestToken);

		result.IsSuccess.Should().BeTrue();
		wasOnUiThread.Should().BeTrue();
		_dialogs.Verify(d => d.ShowNewWorkEntryDialogAsync("PROJ-1", "Coding", null, null, null), Times.Once);
	}

	[Fact]
	public async Task ShowNewWorkEntryDialog_WhenTheDialogFails_StaysQuiet()
	{
		_dialogs
			.Setup(d => d.ShowNewWorkEntryDialogAsync(null, null, null, null, null))
			.ThrowsAsync(new InvalidOperationException("No window."));

		var act = () => _host.ShowNewWorkEntryDialogAsync(null, null, TestToken);

		await act.Should().NotThrowAsync();
	}

	[Fact]
	public async Task PomodoroCommands_RunOnUiThread()
	{
		_settings.Pomodoro.Enabled = true;
		_pomodoro.Setup(p => p.Start()).Callback(() => _uiDispatcher.IsInside.Should().BeTrue());
		_pomodoro.Setup(p => p.Stop()).Callback(() => _uiDispatcher.IsInside.Should().BeTrue());
		_pomodoro.Setup(p => p.Skip()).Callback(() => _uiDispatcher.IsInside.Should().BeTrue());

		(await _host.StartPomodoroAsync(TestToken)).IsSuccess.Should().BeTrue();
		(await _host.SkipPomodoroPhaseAsync(TestToken)).IsSuccess.Should().BeTrue();
		(await _host.StopPomodoroAsync(TestToken)).IsSuccess.Should().BeTrue();

		_pomodoro.Verify(p => p.Start(), Times.Once);
		_pomodoro.Verify(p => p.Skip(), Times.Once);
		_pomodoro.Verify(p => p.Stop(), Times.Once);
	}

	[Fact]
	public async Task StartPomodoro_WhenTurnedOffInSettings_Fails()
	{
		_settings.Pomodoro.Enabled = false;

		var result = await _host.StartPomodoroAsync(TestToken);

		result.IsFailure.Should().BeTrue();
		_pomodoro.Verify(p => p.Start(), Times.Never);
	}

	[Fact]
	public async Task StartWork_ConfirmsWhatStarted()
	{
		SetStartSucceeds();

		await _host.StartWorkAsync("PROJ-1", "Coding", TestToken);

		VerifySuccessReported("WorkStarted: PROJ-1 – Coding");
		VerifyNoFailureReported();
	}

	[Fact]
	public async Task StartWork_WithoutTicket_ConfirmsJustTheDescription()
	{
		SetStartSucceeds();

		await _host.StartWorkAsync(null, "Coding", TestToken);

		VerifySuccessReported("WorkStarted: Coding");
	}

	[Fact]
	public async Task StartWork_WithConfirmationsTurnedOff_StaysQuiet()
	{
		_settings.NotifyActionsOutsideWindow = false;
		SetStartSucceeds();

		await _host.StartWorkAsync("PROJ-1", "Coding", TestToken);

		VerifyNothingReported();
	}

	[Fact]
	public async Task StartWork_Failure_IsReportedEvenWithConfirmationsTurnedOff()
	{
		_settings.NotifyActionsOutsideWindow = false;
		_worklogState
			.Setup(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Failure<WorkEntry>("Nope."));

		await _host.StartWorkAsync("PROJ-1", "Coding", TestToken);

		_feedback.Verify(f => f.ReportFailureAsync("Nope.", It.IsAny<CancellationToken>()), Times.Once);
		_feedback.Verify(f => f.ReportSuccessAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task StartWork_WhenTheServiceThrows_ReportsAndRethrows()
	{
		_worklogState
			.Setup(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("Database gone."));

		var act = () => _host.StartWorkAsync("PROJ-1", "Coding", TestToken);

		await act.Should().ThrowAsync<InvalidOperationException>();
		_feedback.Verify(f => f.ReportFailureAsync("RemoteActionFailed: Database gone.", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StartWork_WhenCancelled_ReportsNothing()
	{
		_worklogState
			.Setup(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new OperationCanceledException());

		var act = () => _host.StartWorkAsync("PROJ-1", "Coding", TestToken);

		await act.Should().ThrowAsync<OperationCanceledException>();
		VerifyNothingReported();
	}

	[Fact]
	public async Task StopWork_ReturnsTheEntryWithItsEnd()
	{
		var stopped = Finished("PROJ-1", Now.AddHours(-2), "Coding");
		_worklogState.Setup(s => s.CurrentWork).Returns(Entry("PROJ-1", Now.AddHours(-2), "Coding"));
		_worklogState
			.Setup(s => s.StopCurrentWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success<WorkEntry?>(stopped));

		var result = await _host.StopWorkAsync(TestToken);

		result.Value.Should().Be(new RemoteWorkEntry(
			stopped.Id, "PROJ-1", "Coding", new DateTimeOffset(stopped.StartTime, TimeSpan.FromHours(1)), new DateTimeOffset(stopped.EndTime!.Value, TimeSpan.FromHours(1))));
	}

	[Fact]
	public async Task StopWork_ConfirmsWhatStopped()
	{
		_worklogState.Setup(s => s.CurrentWork).Returns(Entry("PROJ-1", Now.AddHours(-1), "Coding"));
		_worklogState
			.Setup(s => s.StopCurrentWorkAsync(It.IsAny<CancellationToken>()))
			.Callback(() => _worklogState.Setup(s => s.CurrentWork).Returns((WorkEntry?)null))
			.ReturnsAsync(Result.Success<WorkEntry?>(null));

		await _host.StopWorkAsync(TestToken);

		VerifySuccessReported("WorkStopped: PROJ-1 – Coding");
	}

	[Fact]
	public async Task ResumeLastWork_ConfirmsOnce()
	{
		SetRecentEntries(Finished("PROJ-1", Now.AddHours(-1), "Coding"));
		SetStartSucceeds();

		await _host.ResumeLastWorkAsync(MaxAge, TestToken);

		VerifySuccessReported("WorkStarted: PROJ-1 – Coding");
	}

	[Fact]
	public async Task ResumeLastWork_WithoutRecentWork_ReportsFailure()
	{
		_settings.NotifyActionsOutsideWindow = false;

		var result = await _host.ResumeLastWorkAsync(MaxAge, TestToken);

		result.Error.Should().Be("RemoteNoRecentWork");
		_feedback.Verify(f => f.ReportFailureAsync("RemoteNoRecentWork", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task ShiftActiveWorkStart_Success_StaysQuiet()
	{
		_worklogState.Setup(s => s.ActiveWork).Returns(Entry("PROJ-1", Now.AddHours(-1), "Coding"));
		_worklogState
			.Setup(s => s.ShiftActiveWorkStartAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success());

		await _host.ShiftActiveWorkStartAsync(TimeSpan.FromMinutes(-5), TestToken);

		VerifyNothingReported();
	}

	[Fact]
	public async Task ShiftActiveWorkStart_Failure_IsReported()
	{
		await _host.ShiftActiveWorkStartAsync(TimeSpan.FromMinutes(-5), TestToken);

		_feedback.Verify(f => f.ReportFailureAsync("RemoteNoActiveWork", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task GetWorkEntries_ReturnsThoseStartingInTheRangeInOrder()
	{
		SetRecentEntries(
			Scheduled(3, Now, Now.AddHours(1)),
			Scheduled(2, Now.AddDays(-1), Now.AddDays(-1).AddHours(1)),
			Scheduled(1, Now.AddDays(-2), Now.AddDays(-1)),
			Scheduled(4, Now.AddDays(1), Now.AddDays(1).AddHours(1)));
		var today = DateOnly.FromDateTime(Now);

		var entries = await _host.GetWorkEntriesAsync(today.AddDays(-1), today, TestToken);

		entries.Select(e => e.Id).Should().Equal(2, 3);
		entries[1].StartTime.Should().Be(new DateTimeOffset(Now, TimeSpan.FromHours(1)));
	}

	[Fact]
	public async Task UpdateWorkEntry_ChangesOnlyWhatIsGiven()
	{
		var entry = new WorkEntryBuilder().WithId(7).WithTicketId("PROJ-1").WithDescription("Coding").WithTimes(Now.AddHours(-2), Now.AddHours(-1)).Build();
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
		_worklogState
			.Setup(s => s.UpdateWorkEntryAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((int id, string? ticketId, DateTime start, DateTime? end, string? description, CancellationToken _) => Saved(id, ticketId, start, end, description));

		var result = await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(Description: "Review"), TestToken);

		result.Value!.Entry.TicketId.Should().Be("PROJ-1");
		result.Value.Entry.Description.Should().Be("Review");
		_worklogState.Verify(s => s.UpdateWorkEntryAsync(7, "PROJ-1", entry.StartTime, entry.EndTime, "Review", It.IsAny<CancellationToken>()), Times.Once);
		_worklogState.Verify(s => s.ComputeOverlapResolutionAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
		VerifySuccessReported("RemoteEntryUpdated: PROJ-1 – Review");
	}

	[Fact]
	public async Task UpdateWorkEntry_ReturnsTheEntryAsSaved()
	{
		var entry = Scheduled(7, Now.AddHours(-3), Now.AddHours(-2));
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
		SetOverlapPlan();
		_worklogState
			.Setup(s => s.UpdateWorkEntryAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Saved(7, "PROJ-1", MeetingStart.DateTime, MeetingEnd.DateTime, "Standup"));

		var result = await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(TicketId: "proj-1", StartTime: MeetingStart.AddSeconds(20), EndTime: MeetingEnd), TestToken);

		result.Value!.Entry.Should().Be(new RemoteWorkEntry(7, "PROJ-1", "Standup", MeetingStart, MeetingEnd));
		VerifySuccessReported("RemoteEntryTimesChanged: PROJ-1 – Standup, 10:00 – 10:30");
	}

	[Fact]
	public async Task UpdateWorkEntry_BlankText_IsPassedOnToRemoveIt()
	{
		var entry = new WorkEntryBuilder().WithId(7).WithTicketId("PROJ-1").WithDescription("Coding").WithTimes(Now.AddHours(-2), Now.AddHours(-1)).Build();
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
		_worklogState
			.Setup(s => s.UpdateWorkEntryAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((int id, string? ticketId, DateTime start, DateTime? end, string? description, CancellationToken _) => Saved(id, ticketId, start, end, description));

		var result = await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(TicketId: ""), TestToken);

		result.IsSuccess.Should().BeTrue();
		_worklogState.Verify(s => s.UpdateWorkEntryAsync(7, "", entry.StartTime, entry.EndTime, "Coding", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task UpdateWorkEntry_UnknownEntry_IsNotFound()
	{
		var result = await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(TicketId: "PROJ-1"), TestToken);

		result.ErrorCategory.Should().Be(PluginErrorCategory.NotFound);
		VerifyNoEntryUpdate();
	}

	[Fact]
	public async Task UpdateWorkEntry_NewTimes_KeepTheTextAndAreReturned()
	{
		var entry = Scheduled(7, Now.AddHours(-3), Now.AddHours(-2));
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
		SetOverlapPlan();
		_worklogState
			.Setup(s => s.UpdateWorkEntryAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((int id, string? ticketId, DateTime start, DateTime? end, string? description, CancellationToken _) => Saved(id, ticketId, start, end, description));

		var result = await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(StartTime: MeetingStart, EndTime: MeetingEnd), TestToken);

		result.Value!.Entry.Should().Be(new RemoteWorkEntry(7, null, "Standup", MeetingStart, MeetingEnd));
		_worklogState.Verify(s => s.UpdateWorkEntryAsync(7, null, MeetingStart.DateTime, MeetingEnd.DateTime, "Standup", It.IsAny<CancellationToken>()), Times.Once);
		VerifySuccessReported("RemoteEntryTimesChanged: Standup, 10:00 – 10:30");
	}

	[Fact]
	public async Task UpdateWorkEntry_OnlyTheStart_KeepsTheEnd()
	{
		var entry = Scheduled(7, Now.AddHours(-3), Now.AddHours(-1));
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
		SetOverlapPlan();
		_worklogState
			.Setup(s => s.UpdateWorkEntryAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((int id, string? ticketId, DateTime start, DateTime? end, string? description, CancellationToken _) => Saved(id, ticketId, start, end, description));

		await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(StartTime: MeetingStart), TestToken);

		_worklogState.Verify(s => s.UpdateWorkEntryAsync(7, null, MeetingStart.DateTime, entry.EndTime, "Standup", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task UpdateWorkEntry_StartOfWorkBeingTracked_KeepsItRunning()
	{
		var entry = new WorkEntryBuilder().WithId(7).WithTicketId("PROJ-1").WithStartTime(Now.AddHours(-1)).Active().Build();
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(entry);
		SetOverlapPlan();
		_worklogState
			.Setup(s => s.UpdateWorkEntryAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((int id, string? ticketId, DateTime start, DateTime? end, string? description, CancellationToken _) => Saved(id, ticketId, start, end, description));

		var result = await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(StartTime: MeetingStart), TestToken);

		result.Value!.Entry.EndTime.Should().BeNull();
		_worklogState.Verify(s => s.UpdateWorkEntryAsync(7, "PROJ-1", MeetingStart.DateTime, null, null, It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task UpdateWorkEntry_EndMovedBeforeTheStart_SaysSo()
	{
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(Scheduled(7, MeetingStart.DateTime, MeetingEnd.DateTime));

		var result = await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(EndTime: MeetingStart.AddMinutes(-5)), TestToken);

		result.Error.Should().Be("ErrorInvalidEndTime");
		VerifyNoEntryUpdate();
	}

	[Fact]
	public async Task UpdateWorkEntry_EndMovedToAWrongDay_SaysItIsTooLong()
	{
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(Scheduled(7, MeetingStart.DateTime, MeetingEnd.DateTime));

		var result = await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(EndTime: MeetingEnd.AddDays(1)), TestToken);

		result.Error.Should().Be("RemoteEntryTooLong");
		VerifyNoEntryUpdate();
	}

	[Fact]
	public async Task UpdateWorkEntry_OnALaterDay_Fails()
	{
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(Scheduled(7, Now.AddHours(-3), Now.AddHours(-2)));

		var result = await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(StartTime: MeetingStart.AddDays(1), EndTime: MeetingEnd.AddDays(1)), TestToken);

		result.Error.Should().Be("RemoteEntryAfterToday");
		VerifyNoEntryUpdate();
	}

	[Fact]
	public async Task UpdateWorkEntry_TimesThatWouldChangeCompletedEntry_Fail()
	{
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(Scheduled(7, Now.AddHours(-3), Now.AddHours(-2)));
		SetOverlapPlan(Adjustment(OverlapAdjustmentKind.TrimEnd, Now.AddHours(-1)));

		var result = await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(StartTime: MeetingStart, EndTime: MeetingEnd), TestToken);

		result.Error.Should().Be("RemoteTimesWouldChangeOthers");
		VerifyNoEntryUpdate();
	}

	[Fact]
	public async Task UpdateWorkEntry_TimesOverlappingActiveWork_CloseIt()
	{
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(Scheduled(7, Now.AddHours(-3), Now.AddHours(-2)));
		SetOverlapPlan(Adjustment(OverlapAdjustmentKind.TrimEnd, null));
		_worklogState
			.Setup(s => s.UpdateWorkEntryWithResolutionAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<OverlapResolutionPlan>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((int id, string? ticketId, DateTime start, DateTime? end, string? description, OverlapResolutionPlan _, CancellationToken _) => Saved(id, ticketId, start, end, description));

		var result = await _host.UpdateWorkEntryAsync(7, new RemoteWorkEntryChanges(StartTime: MeetingStart, EndTime: MeetingEnd), TestToken);

		result.IsSuccess.Should().BeTrue();
		_worklogState.Verify(s => s.UpdateWorkEntryWithResolutionAsync(7, null, MeetingStart.DateTime, MeetingEnd.DateTime, "Standup", It.IsAny<OverlapResolutionPlan>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task DeleteWorkEntry_DeletesItAndReturnsIt()
	{
		_workEntries.Setup(s => s.GetWorkEntryByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(Scheduled(7, MeetingStart.DateTime, MeetingEnd.DateTime));
		_worklogState.Setup(s => s.DeleteWorkEntryAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(Result.Success());

		var result = await _host.DeleteWorkEntryAsync(7, TestToken);

		result.Value.Should().Be(new RemoteWorkEntry(7, null, "Standup", MeetingStart, MeetingEnd));
		_worklogState.Verify(s => s.DeleteWorkEntryAsync(7, It.IsAny<CancellationToken>()), Times.Once);
		VerifySuccessReported("RemoteEntryDeleted: Standup");
	}

	[Fact]
	public async Task DeleteWorkEntry_UnknownEntry_IsNotFound()
	{
		var result = await _host.DeleteWorkEntryAsync(7, TestToken);

		result.ErrorCategory.Should().Be(PluginErrorCategory.NotFound);
		_worklogState.Verify(s => s.DeleteWorkEntryAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	private void VerifyNoEntryUpdate()
	{
		_worklogState.Verify(s => s.UpdateWorkEntryAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
		_worklogState.Verify(s => s.UpdateWorkEntryWithResolutionAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<OverlapResolutionPlan>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	private static DateOnly Today => DateOnly.FromDateTime(Now);

	private void SetUpSubmission(Result<SubmissionResult> result, params WorklogDto[] worklogs)
	{
		_submission.Setup(s => s.GetAvailableProviders()).Returns([new ProviderInfo { Id = "tempo", Name = "Tempo", SupportedModes = WorklogSubmissionMode.Timed }]);
		_submission
			.Setup(s => s.PreviewAsync(It.IsAny<SubmissionPeriod>(), It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([new WorklogSubmissionDto { SubmissionDate = Now.Date, Worklogs = [.. worklogs] }]);
		_submission
			.Setup(s => s.SubmitCustomWorklogsAsync(It.IsAny<IEnumerable<WorklogDto>>(), It.IsAny<string>(), It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(result);
	}

	private static WorklogDto Worklog() => new() { TicketId = "PROJ-1", StartTime = Now, EndTime = Now.AddHours(1), DurationMinutes = 60 };

	private void VerifyNothingSubmitted()
	{
		_submission.Verify(s => s.SubmitCustomWorklogsAsync(It.IsAny<IEnumerable<WorklogDto>>(), It.IsAny<string>(), It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task SubmitWorklogs_SubmitsThePreviewOfThePeriod()
	{
		var worklog = Worklog();
		SetUpSubmission(Result.Success(new SubmissionResult { TotalEntries = 1, SuccessfulEntries = 1 }), worklog);

		var result = await _host.SubmitWorklogsAsync(Today, RemoteWorkedTimePeriod.Week, WorklogSubmissionMode.Timed, "tempo", TestToken);

		result.Value!.Successful.Should().Be(1);
		_submission.Verify(s => s.PreviewAsync(SubmissionPeriod.WeekOf(Now.Date), WorklogSubmissionMode.Timed, It.IsAny<CancellationToken>()), Times.Once);
		_submission.Verify(s => s.SubmitCustomWorklogsAsync(It.Is<IEnumerable<WorklogDto>>(w => w.Single() == worklog), "tempo", WorklogSubmissionMode.Timed, It.IsAny<CancellationToken>()), Times.Once);
		VerifySuccessReported("SubmissionSuccessOne: 1, Tempo");
	}

	[Fact]
	public async Task SubmitWorklogs_PartlyRefused_ReturnsAndReportsTheErrors()
	{
		SetUpSubmission(
			Result.Success(new SubmissionResult { TotalEntries = 2, SuccessfulEntries = 1, FailedEntries = 1, Errors = [new SubmissionError { ErrorMessage = "No ticket", WorklogIndex = 1 }] }),
			Worklog(), Worklog());

		var result = await _host.SubmitWorklogsAsync(Today, RemoteWorkedTimePeriod.Day, WorklogSubmissionMode.Timed, "tempo", TestToken);

		result.Value!.Errors.Should().Equal(new RemoteSubmissionError(1, "No ticket"));
		_feedback.Verify(f => f.ReportFailureAsync("SubmissionPartial: 1, Tempo, 1", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task SubmitWorklogs_ErrorWithACode_ReturnsItLocalized()
	{
		var missingTicket = new SubmissionError { ErrorMessage = WorklogErrors.MissingTicket.Message, ErrorDetail = WorklogErrors.MissingTicket, WorklogIndex = 0 };
		SetUpSubmission(
			Result.Success(new SubmissionResult { TotalEntries = 1, FailedEntries = 1, Errors = [missingTicket] }),
			Worklog());

		var result = await _host.SubmitWorklogsAsync(Today, RemoteWorkedTimePeriod.Day, WorklogSubmissionMode.Timed, "tempo", TestToken);

		result.Value!.Errors.Should().Equal(new RemoteSubmissionError(0, "ErrorMissingTicket: "));
	}

	[Fact]
	public void GetWorklogProviders_PassesOnTheRequiredFields()
	{
		_submission.Setup(s => s.GetAvailableProviders()).Returns([new ProviderInfo { Id = "tempo", Name = "Tempo", RequiredFields = WorklogFields.Ticket }]);

		_host.GetWorklogProviders().Should().ContainSingle().Which.RequiredFields.Should().Be(WorklogFields.Ticket);
	}

	[Theory]
	[InlineData(WorklogSubmissionMode.Aggregated)]
	[InlineData(WorklogSubmissionMode.Timed | WorklogSubmissionMode.Aggregated)]
	public async Task SubmitWorklogs_UnsupportedMode_SubmitsNothing(WorklogSubmissionMode mode)
	{
		SetUpSubmission(Result.Success(new SubmissionResult()), Worklog());

		var result = await _host.SubmitWorklogsAsync(Today, RemoteWorkedTimePeriod.Day, mode, "tempo", TestToken);

		result.ErrorCategory.Should().Be(PluginErrorCategory.Validation);
		VerifyNothingSubmitted();
	}

	[Fact]
	public async Task SubmitWorklogs_UnknownProvider_SubmitsNothing()
	{
		SetUpSubmission(Result.Success(new SubmissionResult()), Worklog());

		var result = await _host.SubmitWorklogsAsync(Today, RemoteWorkedTimePeriod.Day, WorklogSubmissionMode.Timed, "other", TestToken);

		result.ErrorCategory.Should().Be(PluginErrorCategory.NotFound);
		VerifyNothingSubmitted();
	}

	[Fact]
	public async Task SubmitWorklogs_WithoutCompletedWork_SubmitsNothing()
	{
		SetUpSubmission(Result.Success(new SubmissionResult()));

		var result = await _host.SubmitWorklogsAsync(Today, RemoteWorkedTimePeriod.Day, WorklogSubmissionMode.Timed, "tempo", TestToken);

		result.IsFailure.Should().BeTrue();
		VerifyNothingSubmitted();
	}

	[Fact]
	public async Task PreviewWorklogs_ReturnsTheDaysWithLocalOffset()
	{
		SetUpSubmission(Result.Success(new SubmissionResult()), Worklog());

		var result = await _host.PreviewWorklogsAsync(Today, RemoteWorkedTimePeriod.Day, WorklogSubmissionMode.Timed, TestToken);

		var day = result.Value!.Should().ContainSingle().Subject;
		day.Date.Should().Be(Today);
		day.Worklogs.Should().Equal(new RemoteWorklog("PROJ-1", null, new DateTimeOffset(Now, TimeSpan.FromHours(1)), 60));
	}

	[Fact]
	public async Task AddWorkEntry_ConfirmsWhatWasAddedAndWhen()
	{
		SetOverlapPlan();
		_worklogState
			.Setup(s => s.CreateWorkEntryAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(Entry(null, Now)));

		await _host.AddWorkEntryAsync(null, "Standup", MeetingStart, MeetingEnd, TestToken);

		VerifySuccessReported("RemoteEntryAdded: Standup, 10:00 – 10:30");
	}

	[Fact]
	public async Task AddWorkEntry_WithoutEnd_ConfirmsOnlyTheStart()
	{
		SetOverlapPlan();
		_worklogState
			.Setup(s => s.CreateWorkEntryAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(Entry(null, Now)));

		await _host.AddWorkEntryAsync(null, "Standup", MeetingStart, null, TestToken);

		VerifySuccessReported("RemoteEntryAdded: Standup, 10:00");
	}

	[Fact]
	public async Task AddWorkEntry_ThatWouldChangeOtherEntries_ReportsFailure()
	{
		SetOverlapPlan(Adjustment(OverlapAdjustmentKind.Delete, Now.AddHours(-1)));

		await _host.AddWorkEntryAsync(null, "Standup", MeetingStart, MeetingEnd, TestToken);

		_feedback.Verify(f => f.ReportFailureAsync("RemoteEntryWouldChangeOthers", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task ShowNewWorkEntryDialog_ReportsNothing()
	{
		await _host.ShowNewWorkEntryDialogAsync("PROJ-1", "Coding", TestToken);

		VerifyNothingReported();
	}

	[Fact]
	public async Task StartPomodoro_ThatStartsTheTimer_Confirms()
	{
		_settings.Pomodoro.Enabled = true;
		_pomodoro.SetupSequence(p => p.IsRunning).Returns(false).Returns(true);

		await _host.StartPomodoroAsync(TestToken);

		VerifySuccessReported("RemotePomodoroStarted");
	}

	[Fact]
	public async Task StartPomodoro_AlreadyRunning_StaysQuiet()
	{
		_settings.Pomodoro.Enabled = true;
		_pomodoro.Setup(p => p.IsRunning).Returns(true);

		await _host.StartPomodoroAsync(TestToken);

		VerifyNothingReported();
	}

	[Fact]
	public async Task StartPomodoro_WhenTurnedOffInSettings_ReportsFailure()
	{
		_settings.Pomodoro.Enabled = false;

		await _host.StartPomodoroAsync(TestToken);

		_feedback.Verify(f => f.ReportFailureAsync("RemotePomodoroDisabled", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StopPomodoro_ThatStopsTheTimer_Confirms()
	{
		_pomodoro.SetupSequence(p => p.IsRunning).Returns(true).Returns(false);

		await _host.StopPomodoroAsync(TestToken);

		VerifySuccessReported("RemotePomodoroStopped");
	}

	[Fact]
	public async Task SkipPomodoroPhase_LeavesTheNotificationToThePhaseTransition()
	{
		await _host.SkipPomodoroPhaseAsync(TestToken);

		VerifyNothingReported();
	}

	private void SetStartSucceeds()
	{
		_worklogState
			.Setup(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(Entry("PROJ-1", Now, "Coding")));
	}

	private void VerifySuccessReported(string message)
	{
		_feedback.Verify(f => f.ReportSuccessAsync(message, It.IsAny<CancellationToken>()), Times.Once);
		_feedback.Verify(f => f.ReportSuccessAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	private void VerifyNoFailureReported()
	{
		_feedback.Verify(f => f.ReportFailureAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	private void VerifyNothingReported()
	{
		_feedback.Verify(f => f.ReportSuccessAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
		VerifyNoFailureReported();
	}

	private void VerifyNoUpdate()
	{
		_worklogState.Verify(
			s => s.ShiftActiveWorkStartAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()),
			Times.Never);
	}

	private sealed class FixedTimeProvider : TimeProvider
	{
		public List<RecordedTimer> Timers { get; } = [];

		public override TimeZoneInfo LocalTimeZone { get; } =
			TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(1), "Test", "Test");

		public override DateTimeOffset GetUtcNow() => new DateTimeOffset(Now, TimeSpan.FromHours(1)).ToUniversalTime();

		public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
		{
			var timer = new RecordedTimer(() => callback(state), dueTime);
			Timers.Add(timer);
			return timer;
		}
	}

	private sealed class RecordedTimer(Action callback, TimeSpan dueTime) : ITimer
	{
		public TimeSpan DueTime { get; } = dueTime;

		public bool IsDisposed { get; private set; }

		public void Fire() => callback();

		public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();

		public void Dispose() => IsDisposed = true;

		public ValueTask DisposeAsync()
		{
			Dispose();
			return ValueTask.CompletedTask;
		}
	}

	private sealed class RecordingUiDispatcher : IUiDispatcher
	{
		public bool IsInside { get; private set; }

		public void Post(Action action) => action();

		public async Task<T> InvokeAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
		{
			IsInside = true;
			try
			{
				return await action();
			}
			finally
			{
				IsInside = false;
			}
		}
	}
}
