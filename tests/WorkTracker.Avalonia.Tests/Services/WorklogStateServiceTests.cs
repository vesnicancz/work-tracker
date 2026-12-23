using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using WorkTracker.Application.Common;
using WorkTracker.Application.DTOs;
using WorkTracker.Application.Services;
using WorkTracker.Domain.Entities;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class WorklogStateServiceTests : IDisposable
{
	private readonly Mock<IWorkEntryService> _mockWorkEntryService = new();
	private readonly Mock<IActionFeedbackService> _actionFeedback = new();
	private readonly Mock<ILocalizationService> _localization = new();
	private readonly ApplicationSettings _settings = new();
	private readonly RecordingUiDispatcher _uiDispatcher = new();
	private readonly ManualTimeProvider _timeProvider = new(new DateTime(2026, 12, 8, 10, 0, 0));
	private readonly WorklogStateService _sut;

	public WorklogStateServiceTests()
	{
		_sut = new WorklogStateService(
			_mockWorkEntryService.Object,
			_uiDispatcher,
			_actionFeedback.Object,
			_localization.Object,
			Mock.Of<ISettingsService>(s => s.Settings == _settings),
			_timeProvider,
			new Mock<ILogger<WorklogStateService>>().Object);
		_localization
			.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
			.Returns((string key, object[] args) => $"{key}: {string.Join(", ", args)}");
	}

	private DateTime Now => _timeProvider.Now;

	public void Dispose()
	{
		_sut.Dispose();
	}

	private static WorkEntry CreateActiveEntry(int id = 1, string ticketId = "PROJ-1") =>
		WorkEntry.Reconstitute(id, ticketId, DateTime.Now.AddHours(-1), null, "desc", true, DateTime.Now.AddHours(-1));

	private static WorkEntry CreateCompletedEntry(int id = 1, string ticketId = "PROJ-1") =>
		WorkEntry.Reconstitute(id, ticketId, DateTime.Now.AddHours(-2), DateTime.Now.AddHours(-1), "desc", false, DateTime.Now.AddHours(-2));

	/// <summary>
	/// What the database holds once the tracked work has stopped, which the state is read from again.
	/// </summary>
	private void SetNoActiveWork()
	{
		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry?)null);
	}

	private async Task InitializeSut(WorkEntry? activeWork = null)
	{
		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(activeWork);
		await _sut.InitializeAsync();
	}

	/// <summary>
	/// A clock that moves only when told to, firing the timers that fall due on the way.
	/// </summary>
	private sealed class ManualTimeProvider(DateTime start) : TimeProvider
	{
		private readonly List<ManualTimer> _timers = [];

		public DateTime Now { get; private set; } = start;

		public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

		public override DateTimeOffset GetUtcNow() => new(Now, TimeSpan.Zero);

		public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
		{
			var dueAt = dueTime == Timeout.InfiniteTimeSpan ? DateTime.MaxValue : Now + dueTime;
			var timer = new ManualTimer(() => callback(state), dueAt);
			_timers.Add(timer);
			return timer;
		}

		public void Advance(TimeSpan by)
		{
			var until = Now + by;
			while (_timers.Where(t => !t.IsDisposed && t.DueAt <= until).MinBy(t => t.DueAt) is { } next)
			{
				Now = next.DueAt;
				next.Dispose();
				next.Fire();
			}

			Now = until;
		}

		/// <summary>
		/// Moves the clock the way a sleeping computer does: no timer fires meanwhile.
		/// </summary>
		public void Sleep(TimeSpan duration) => Now += duration;
	}

	private sealed class ManualTimer(Action callback, DateTime dueAt) : ITimer
	{
		public DateTime DueAt => dueAt;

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

	#region UI thread

	[Fact]
	public async Task StopTrackingAsync_RaisesEveryEventOnTheUiThread()
	{
		var active = CreateActiveEntry();
		await InitializeSut(active);
		_mockWorkEntryService
			.Setup(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.Callback(SetNoActiveWork)
			.ReturnsAsync(Result.Success(CreateCompletedEntry()));

		var raisedOnUiThread = new List<bool>();
		_sut.ActiveWorkChanged += (_, _) => raisedOnUiThread.Add(_uiDispatcher.IsInside);
		_sut.IsTrackingChanged += (_, _) => raisedOnUiThread.Add(_uiDispatcher.IsInside);
		_sut.WorkEntriesModified += (_, _) => raisedOnUiThread.Add(_uiDispatcher.IsInside);

		await _sut.StopTrackingAsync(CancellationToken.None);

		raisedOnUiThread.Should().Equal(true, true, true);
	}

	[Fact]
	public async Task StartTrackingAsync_RaisesEveryEventOnTheUiThread()
	{
		await InitializeSut();
		_mockWorkEntryService
			.Setup(s => s.StartWorkAsync(It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(CreateActiveEntry()));

		var raisedOnUiThread = new List<bool>();
		_sut.ActiveWorkChanged += (_, _) => raisedOnUiThread.Add(_uiDispatcher.IsInside);
		_sut.IsTrackingChanged += (_, _) => raisedOnUiThread.Add(_uiDispatcher.IsInside);
		_sut.WorkEntriesModified += (_, _) => raisedOnUiThread.Add(_uiDispatcher.IsInside);

		await _sut.StartTrackingAsync("PROJ-1", "desc", CancellationToken.None);

		raisedOnUiThread.Should().Equal(true, true, true);
	}

	[Fact]
	public async Task StopTrackingAsync_FailingSubscriber_StillReportsTheSavedStop()
	{
		await InitializeSut(CreateActiveEntry());
		_mockWorkEntryService
			.Setup(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.Callback(SetNoActiveWork)
			.ReturnsAsync(Result.Success(CreateCompletedEntry()));
		_sut.IsTrackingChanged += (_, _) => throw new InvalidOperationException("subscriber failed");

		var result = await _sut.StopTrackingAsync(CancellationToken.None);

		result.IsSuccess.Should().BeTrue();
		_sut.IsTracking.Should().BeFalse();
	}

	[Fact]
	public async Task StopTrackingAsync_WhenNothingChanged_DoesNotUseTheUiThread()
	{
		await InitializeSut(CreateActiveEntry());
		_mockWorkEntryService
			.Setup(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Failure<WorkEntry>("nope"));
		var dispatched = false;
		_sut.ActiveWorkChanged += (_, _) => dispatched = true;
		_sut.IsTrackingChanged += (_, _) => dispatched = true;
		_sut.WorkEntriesModified += (_, _) => dispatched = true;

		await _sut.StopTrackingAsync(CancellationToken.None);

		dispatched.Should().BeFalse();
	}

	#endregion UI thread

	#region Before initialization

	[Fact]
	public void ActiveWork_BeforeInit_ThrowsInvalidOperationException()
	{
		var act = () => _sut.ActiveWork;
		act.Should().Throw<InvalidOperationException>();
	}

	[Fact]
	public void IsTracking_BeforeInit_ThrowsInvalidOperationException()
	{
		var act = () => _sut.IsTracking;
		act.Should().Throw<InvalidOperationException>();
	}

	[Fact]
	public void IsInitialized_BeforeInit_ReturnsFalse()
	{
		_sut.IsInitialized.Should().BeFalse();
	}

	#endregion

	#region InitializeAsync

	[Fact]
	public async Task InitializeAsync_WithActiveWork_SetsState()
	{
		var activeEntry = CreateActiveEntry();
		await InitializeSut(activeEntry);

		_sut.IsInitialized.Should().BeTrue();
		_sut.IsTracking.Should().BeTrue();
		_sut.ActiveWork.Should().NotBeNull();
		_sut.ActiveWork!.Id.Should().Be(activeEntry.Id);
	}

	[Fact]
	public async Task InitializeAsync_WithNoActiveWork_SetsNotTracking()
	{
		await InitializeSut(null);

		_sut.IsInitialized.Should().BeTrue();
		_sut.IsTracking.Should().BeFalse();
		_sut.ActiveWork.Should().BeNull();
	}

	[Fact]
	public async Task InitializeAsync_CalledTwice_IsIdempotent()
	{
		var activeEntry = CreateActiveEntry();
		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(activeEntry);

		await _sut.InitializeAsync();
		await _sut.InitializeAsync();

		_mockWorkEntryService.Verify(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	#endregion

	#region StartTrackingAsync

	[Fact]
	public async Task StartTrackingAsync_Success_UpdatesStateAndFiresEvents()
	{
		await InitializeSut(null);

		var newEntry = CreateActiveEntry();
		_mockWorkEntryService
			.Setup(s => s.StartWorkAsync("PROJ-1", null, "desc", null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(newEntry));

		WorkEntry? receivedActiveWork = null;
		bool? receivedIsTracking = null;
		var workEntriesModifiedFired = false;

		_sut.ActiveWorkChanged += (_, work) => receivedActiveWork = work;
		_sut.IsTrackingChanged += (_, tracking) => receivedIsTracking = tracking;
		_sut.WorkEntriesModified += (_, _) => workEntriesModifiedFired = true;

		var result = await _sut.StartTrackingAsync("PROJ-1", "desc", TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		_sut.IsTracking.Should().BeTrue();
		_sut.ActiveWork.Should().NotBeNull();

		receivedActiveWork.Should().NotBeNull();
		receivedIsTracking.Should().BeTrue();
		workEntriesModifiedFired.Should().BeTrue();
	}

	[Fact]
	public async Task StartTrackingAsync_Failure_NoStateChange()
	{
		await InitializeSut(null);

		_mockWorkEntryService
			.Setup(s => s.StartWorkAsync(It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Failure<WorkEntry>("Overlap detected"));

		var isTrackingChanged = false;
		_sut.IsTrackingChanged += (_, _) => isTrackingChanged = true;

		var result = await _sut.StartTrackingAsync("PROJ-1", "desc", TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeFalse();
		_sut.IsTracking.Should().BeFalse();
		isTrackingChanged.Should().BeFalse();
	}

	[Fact]
	public async Task StartTrackingAsync_BeforeInit_ThrowsInvalidOperationException()
	{
		var act = () => _sut.StartTrackingAsync("PROJ-1", "desc", TestContext.Current.CancellationToken);
		await act.Should().ThrowAsync<InvalidOperationException>();
	}

	[Fact]
	public async Task StartTrackingAsync_WhenAlreadyTracking_SwitchesToNewEntry()
	{
		var oldEntry = CreateActiveEntry(id: 1, ticketId: "PROJ-OLD");
		await InitializeSut(oldEntry);

		var newEntry = CreateActiveEntry(id: 2, ticketId: "PROJ-NEW");
		_mockWorkEntryService
			.Setup(s => s.StartWorkAsync("PROJ-NEW", null, "new task", null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(newEntry));

		var result = await _sut.StartTrackingAsync("PROJ-NEW", "new task", TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		result.Value.TicketId.Should().Be("PROJ-NEW");
		_sut.IsTracking.Should().BeTrue();
		_sut.ActiveWork.Should().NotBeNull();
		_sut.ActiveWork!.TicketId.Should().Be("PROJ-NEW");
	}

	#endregion

	#region StopTrackingAsync

	[Fact]
	public async Task StopTrackingAsync_WhenTracking_StopsAndFiresEvents()
	{
		var activeEntry = CreateActiveEntry();
		await InitializeSut(activeEntry);

		var stoppedEntry = CreateCompletedEntry();
		_mockWorkEntryService
			.Setup(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.Callback(SetNoActiveWork)
			.ReturnsAsync(Result.Success(stoppedEntry));

		bool? receivedIsTracking = null;
		var workEntriesModifiedFired = false;
		_sut.IsTrackingChanged += (_, tracking) => receivedIsTracking = tracking;
		_sut.WorkEntriesModified += (_, _) => workEntriesModifiedFired = true;

		var result = await _sut.StopTrackingAsync(TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		_sut.IsTracking.Should().BeFalse();
		_sut.ActiveWork.Should().BeNull();
		receivedIsTracking.Should().BeFalse();
		workEntriesModifiedFired.Should().BeTrue();
	}

	[Fact]
	public async Task StopTrackingAsync_WhenNotTracking_ReturnsSuccessNoEvents()
	{
		await InitializeSut(null);

		var isTrackingChanged = false;
		_sut.IsTrackingChanged += (_, _) => isTrackingChanged = true;

		var result = await _sut.StopTrackingAsync(TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		isTrackingChanged.Should().BeFalse();
	}

	[Fact]
	public async Task StopTrackingAsync_Failure_NoStateChange()
	{
		var activeEntry = CreateActiveEntry();
		await InitializeSut(activeEntry);

		_mockWorkEntryService
			.Setup(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Failure<WorkEntry>("DB error"));

		var result = await _sut.StopTrackingAsync(TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeFalse();
		_sut.IsTracking.Should().BeTrue();
	}

	#endregion

	#region Refreshing after an external change

	[Fact]
	public async Task NotifyWorkEntriesModifiedAsync_UpdatesFromDatabase()
	{
		await InitializeSut(null);

		var newActiveEntry = CreateActiveEntry(2, "PROJ-NEW");
		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(newActiveEntry);

		WorkEntry? receivedActiveWork = null;
		_sut.ActiveWorkChanged += (_, work) => receivedActiveWork = work;

		await _sut.NotifyWorkEntriesModifiedAsync(TestContext.Current.CancellationToken);

		_sut.IsTracking.Should().BeTrue();
		_sut.ActiveWork!.Id.Should().Be(2);
		receivedActiveWork.Should().NotBeNull();
	}

	[Fact]
	public async Task NotifyWorkEntriesModifiedAsync_SameActiveWork_DoesNotReportAChangeOfIt()
	{
		await InitializeSut(null);

		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry?)null);

		var activeWorkChanged = false;
		_sut.ActiveWorkChanged += (_, _) => activeWorkChanged = true;

		await _sut.NotifyWorkEntriesModifiedAsync(TestContext.Current.CancellationToken);

		activeWorkChanged.Should().BeFalse();
	}

	#endregion

	#region CreateWorkEntryAsync

	[Fact]
	public async Task CreateWorkEntryAsync_Success_RefreshesAndFiresEvents()
	{
		await InitializeSut(null);

		var now = DateTime.Now;
		var newEntry = CreateCompletedEntry(5, "PROJ-5");
		_mockWorkEntryService
			.Setup(s => s.StartWorkAsync("PROJ-5", now, "work", now.AddHours(1), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(newEntry));
		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry?)null);

		var workEntriesModifiedFired = false;
		_sut.WorkEntriesModified += (_, _) => workEntriesModifiedFired = true;

		var result = await _sut.CreateWorkEntryAsync("PROJ-5", now, "work", now.AddHours(1), TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		workEntriesModifiedFired.Should().BeTrue();
	}

	#endregion

	#region UpdateWorkEntryAsync

	[Fact]
	public async Task UpdateWorkEntryAsync_Success_RefreshesAndFiresEvents()
	{
		await InitializeSut(null);

		var now = DateTime.Now;
		var updatedEntry = CreateCompletedEntry(1, "PROJ-UPD");
		_mockWorkEntryService
			.Setup(s => s.UpdateWorkEntryAsync(1, "PROJ-UPD", now, now.AddHours(1), "updated", It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(updatedEntry));
		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry?)null);

		var workEntriesModifiedFired = false;
		_sut.WorkEntriesModified += (_, _) => workEntriesModifiedFired = true;

		var result = await _sut.UpdateWorkEntryAsync(1, "PROJ-UPD", now, now.AddHours(1), "updated", TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		workEntriesModifiedFired.Should().BeTrue();
	}

	#endregion

	#region DeleteWorkEntryAsync

	[Fact]
	public async Task DeleteWorkEntryAsync_Success_RefreshesAndFiresEvents()
	{
		await InitializeSut(null);

		_mockWorkEntryService
			.Setup(s => s.DeleteWorkEntryAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success());
		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry?)null);

		var workEntriesModifiedFired = false;
		_sut.WorkEntriesModified += (_, _) => workEntriesModifiedFired = true;

		var result = await _sut.DeleteWorkEntryAsync(1, TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		workEntriesModifiedFired.Should().BeTrue();
	}

	#endregion

	#region Refreshing after a save

	[Fact]
	public async Task CreateWorkEntryAsync_RefreshFailsAfterTheSave_ReportsTheSavedEntry()
	{
		await InitializeSut(null);
		var now = DateTime.Now;
		var newEntry = CreateCompletedEntry(5, "PROJ-5");
		_mockWorkEntryService
			.Setup(s => s.StartWorkAsync("PROJ-5", now, "work", now.AddHours(1), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(newEntry));
		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("database is locked"));
		var workEntriesModifiedFired = false;
		_sut.WorkEntriesModified += (_, _) => workEntriesModifiedFired = true;

		var result = await _sut.CreateWorkEntryAsync("PROJ-5", now, "work", now.AddHours(1), TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue("the entry is saved, and a reported failure would make the user save it again");
		result.Value.Should().BeSameAs(newEntry);
		workEntriesModifiedFired.Should().BeTrue();
	}

	[Fact]
	public async Task DeleteWorkEntryAsync_RefreshFailsAfterTheSave_ReportsSuccess()
	{
		await InitializeSut(null);
		_mockWorkEntryService
			.Setup(s => s.DeleteWorkEntryAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success());
		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("database is locked"));

		var result = await _sut.DeleteWorkEntryAsync(1, TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task UpdateWorkEntryAsync_CancelledRightAfterTheSave_StillFollowsWhatWasSaved()
	{
		await InitializeSut(CreateActiveEntry());
		var now = DateTime.Now;
		using var cts = new CancellationTokenSource();
		_mockWorkEntryService
			.Setup(s => s.UpdateWorkEntryAsync(1, "PROJ-UPD", now, now.AddHours(1), "updated", It.IsAny<CancellationToken>()))
			.Callback(() => cts.Cancel())
			.ReturnsAsync(Result.Success(CreateCompletedEntry(1, "PROJ-UPD")));
		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.Returns((CancellationToken token) => token.IsCancellationRequested
				? Task.FromCanceled<WorkEntry?>(token)
				: Task.FromResult<WorkEntry?>(null));

		var result = await _sut.UpdateWorkEntryAsync(1, "PROJ-UPD", now, now.AddHours(1), "updated", cts.Token);

		result.IsSuccess.Should().BeTrue();
		_sut.IsTracking.Should().BeFalse();
	}

	#endregion

	#region NotifyWorkEntriesModifiedAsync

	[Fact]
	public async Task NotifyWorkEntriesModifiedAsync_RefreshesAndFiresEvent()
	{
		await InitializeSut(null);

		_mockWorkEntryService
			.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry?)null);

		var workEntriesModifiedFired = false;
		_sut.WorkEntriesModified += (_, _) => workEntriesModifiedFired = true;

		await _sut.NotifyWorkEntriesModifiedAsync(TestContext.Current.CancellationToken);

		workEntriesModifiedFired.Should().BeTrue();
	}

	#endregion

	#region Scheduled work

	private static WorkEntry CreateScheduledEntry(int id, DateTime start, DateTime end) =>
		WorkEntry.Reconstitute(id, null, start, end, "Standup", false, start);

	private void SetEntries(params WorkEntry[] entries)
	{
		_mockWorkEntryService
			.Setup(s => s.GetWorkEntriesByDateRangeAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(entries);
	}

	[Fact]
	public async Task InitializeAsync_DuringScheduledWork_ExposesItAsCurrentWork()
	{
		var meeting = CreateScheduledEntry(5, Now.AddMinutes(-15), Now.AddMinutes(15));
		SetEntries(meeting);

		await InitializeSut();

		_sut.ScheduledWork.Should().BeSameAs(meeting);
		_sut.CurrentWork.Should().BeSameAs(meeting);
		_sut.IsWorking.Should().BeTrue();
		_sut.IsTracking.Should().BeFalse();
	}

	[Fact]
	public async Task InitializeAsync_WhileTracking_HasNoScheduledWork()
	{
		var active = CreateActiveEntry();
		SetEntries(CreateScheduledEntry(5, Now.AddMinutes(-15), Now.AddMinutes(15)), active);

		await InitializeSut(active);

		_sut.ScheduledWork.Should().BeNull();
		_sut.CurrentWork.Should().BeSameAs(active);
	}

	[Fact]
	public async Task InitializeAsync_OutsideScheduledWork_HasNone()
	{
		SetEntries(CreateScheduledEntry(5, Now.AddMinutes(-30), Now), CreateScheduledEntry(6, Now.AddMinutes(30), Now.AddMinutes(60)));

		await InitializeSut();

		_sut.ScheduledWork.Should().BeNull();
		_sut.IsWorking.Should().BeFalse();
	}

	[Fact]
	public async Task ScheduledWork_WhenItBegins_RaisesCurrentWorkChanged()
	{
		var meeting = CreateScheduledEntry(5, Now.AddMinutes(30), Now.AddMinutes(60));
		SetEntries(meeting);
		await InitializeSut();
		var received = new List<WorkEntry?>();
		_sut.CurrentWorkChanged += (_, work) => received.Add(work);
		var trackingChanged = false;
		_sut.IsTrackingChanged += (_, _) => trackingChanged = true;

		_timeProvider.Advance(TimeSpan.FromMinutes(30));

		received.Should().ContainSingle().Which.Should().BeSameAs(meeting);
		_sut.IsWorking.Should().BeTrue();
		trackingChanged.Should().BeFalse();
	}

	[Fact]
	public async Task ScheduledWork_WhenItEnds_RaisesCurrentWorkChanged()
	{
		SetEntries(CreateScheduledEntry(5, Now.AddMinutes(-15), Now.AddMinutes(15)));
		await InitializeSut();
		var received = new List<WorkEntry?>();
		_sut.CurrentWorkChanged += (_, work) => received.Add(work);

		_timeProvider.Advance(TimeSpan.FromMinutes(15));

		received.Should().ContainSingle().Which.Should().BeNull();
		_sut.IsWorking.Should().BeFalse();
	}

	[Fact]
	public async Task ScheduledWork_WithoutAnyToday_IsReadAgainAtMidnight()
	{
		SetEntries();
		await InitializeSut();
		_mockWorkEntryService.Invocations.Clear();

		_timeProvider.Advance(TimeSpan.FromHours(14));

		_mockWorkEntryService.Verify(
			s => s.GetWorkEntriesByDateRangeAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()),
			Times.Once);
	}

	[Fact]
	public async Task ScheduledWork_AfterDispose_IsNotReadAgain()
	{
		SetEntries(CreateScheduledEntry(5, Now.AddMinutes(-15), Now.AddMinutes(15)));
		await InitializeSut();
		_mockWorkEntryService.Invocations.Clear();

		_sut.Dispose();
		_timeProvider.Advance(TimeSpan.FromMinutes(15));

		_mockWorkEntryService.VerifyNoOtherCalls();
	}

	private WorkEntry WorkStartedAt(DateTime start) =>
		WorkEntry.Reconstitute(1, "PROJ-1", start, null, "Coding", true, start);

	/// <summary>The service stops the work where the meeting begins; the state reads it as stopped then.</summary>
	private void SetStoppableWork(WorkEntry active, DateTime meetingStart)
	{
		_mockWorkEntryService
			.Setup(s => s.StopWorkAsync(meetingStart, It.IsAny<CancellationToken>()))
			.Callback(() => _mockWorkEntryService
				.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>()))
				.ReturnsAsync((WorkEntry?)null))
			.ReturnsAsync(Result.Success(WorkEntry.Reconstitute(active.Id, active.TicketId, active.StartTime, meetingStart, active.Description, false, active.StartTime)));
	}

	[Fact]
	public async Task ScheduledWork_WhenItBeginsDuringTrackedWork_EndsTheWorkAndSaysSo()
	{
		var active = WorkStartedAt(Now.AddHours(-1));
		var meeting = CreateScheduledEntry(5, Now.AddMinutes(30), Now.AddMinutes(60));
		SetEntries(meeting, active);
		await InitializeSut(active);
		SetStoppableWork(active, meeting.StartTime);
		var modified = false;
		_sut.WorkEntriesModified += (_, _) => modified = true;

		_timeProvider.Advance(TimeSpan.FromMinutes(30));

		_mockWorkEntryService.Verify(s => s.StopWorkAsync(meeting.StartTime, It.IsAny<CancellationToken>()), Times.Once);
		_sut.IsTracking.Should().BeFalse();
		_sut.CurrentWork.Should().BeSameAs(meeting);
		modified.Should().BeTrue();
		_actionFeedback.Verify(f => f.ReportSuccessAsync("WorkEndedWhenEntryBegan: PROJ-1 – Coding, 10:30, Standup", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task RefreshIfDueAsync_AfterAnEntryBeganDuringSleep_EndsTheWorkOnce()
	{
		var active = WorkStartedAt(Now.AddHours(-1));
		var meeting = CreateScheduledEntry(5, Now.AddMinutes(30), Now.AddMinutes(60));
		SetEntries(meeting, active);
		await InitializeSut(active);
		SetStoppableWork(active, meeting.StartTime);
		_timeProvider.Sleep(TimeSpan.FromHours(3));

		await Task.WhenAll(_sut.RefreshIfDueAsync(), _sut.RefreshIfDueAsync());

		_mockWorkEntryService.Verify(s => s.StopWorkAsync(meeting.StartTime, It.IsAny<CancellationToken>()), Times.Once);
		_sut.IsWorking.Should().BeFalse();
		_actionFeedback.Verify(f => f.ReportSuccessAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task RefreshIfDueAsync_AfterScheduledWorkEndedDuringSleep_ShowsNone()
	{
		SetEntries(CreateScheduledEntry(5, Now.AddMinutes(-15), Now.AddMinutes(15)));
		await InitializeSut();
		var received = new List<WorkEntry?>();
		_sut.CurrentWorkChanged += (_, work) => received.Add(work);
		_timeProvider.Sleep(TimeSpan.FromHours(2));

		await _sut.RefreshIfDueAsync();

		_sut.CurrentWork.Should().BeNull();
		received.Should().ContainSingle().Which.Should().BeNull();
	}

	[Fact]
	public async Task RefreshIfDueAsync_BeforeAnythingBeginsOrEnds_ReadsNothing()
	{
		SetEntries(CreateScheduledEntry(5, Now.AddMinutes(30), Now.AddMinutes(60)));
		await InitializeSut();
		_mockWorkEntryService.Invocations.Clear();
		_timeProvider.Sleep(TimeSpan.FromMinutes(29));

		await _sut.RefreshIfDueAsync();

		_mockWorkEntryService.Invocations.Should().BeEmpty();
	}

	[Fact]
	public async Task RefreshIfDueAsync_AfterAFailedRefresh_WaitsAMinute()
	{
		SetEntries(CreateScheduledEntry(5, Now.AddMinutes(-15), Now.AddMinutes(15)));
		await InitializeSut();
		_mockWorkEntryService.Setup(s => s.GetActiveWorkAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("Locked"));
		_timeProvider.Sleep(TimeSpan.FromHours(2));
		await _sut.RefreshIfDueAsync();
		SetNoActiveWork();

		await _sut.RefreshIfDueAsync();
		_sut.IsWorking.Should().BeTrue();

		_timeProvider.Sleep(TimeSpan.FromMinutes(1));
		await _sut.RefreshIfDueAsync();
		_sut.IsWorking.Should().BeFalse();
	}

	[Fact]
	public async Task InitializeAsync_WithWorkRunningPastAnEntryThatBegan_EndsTheWork()
	{
		var active = WorkStartedAt(Now.AddHours(-3));
		var meeting = CreateScheduledEntry(5, Now.AddHours(-2), Now.AddHours(-1));
		SetEntries(meeting, active);
		SetStoppableWork(active, meeting.StartTime);

		await InitializeSut(active);

		_mockWorkEntryService.Verify(s => s.StopWorkAsync(meeting.StartTime, It.IsAny<CancellationToken>()), Times.Once);
		_sut.IsTracking.Should().BeFalse();
		_actionFeedback.Verify(f => f.ReportSuccessAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task ScheduledWork_WithReportsOfAutomaticChangesTurnedOff_EndsTheWorkQuietly()
	{
		_settings.NotifyAutomaticChanges = false;
		var active = WorkStartedAt(Now.AddHours(-1));
		var meeting = CreateScheduledEntry(5, Now.AddMinutes(30), Now.AddMinutes(60));
		SetEntries(meeting, active);
		await InitializeSut(active);
		SetStoppableWork(active, meeting.StartTime);

		_timeProvider.Advance(TimeSpan.FromMinutes(30));

		_sut.IsTracking.Should().BeFalse();
		_actionFeedback.Verify(f => f.ReportSuccessAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task InitializeAsync_WithEntryPlannedForLater_KeepsTheWorkRunning()
	{
		var active = WorkStartedAt(Now.AddHours(-1));
		SetEntries(CreateScheduledEntry(5, Now.AddMinutes(30), Now.AddMinutes(60)), active);

		await InitializeSut(active);

		_mockWorkEntryService.Verify(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
		_sut.IsTracking.Should().BeTrue();
	}

	[Fact]
	public async Task ScheduledWork_WhenEndingTheWorkFails_KeepsItAndSaysNothing()
	{
		var active = WorkStartedAt(Now.AddHours(-1));
		var meeting = CreateScheduledEntry(5, Now.AddMinutes(30), Now.AddMinutes(60));
		SetEntries(meeting, active);
		await InitializeSut(active);
		_mockWorkEntryService
			.Setup(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Failure<WorkEntry>(WorkEntryErrors.NoActiveWork));

		_timeProvider.Advance(TimeSpan.FromMinutes(30));

		_sut.IsTracking.Should().BeTrue();
		_actionFeedback.Verify(f => f.ReportSuccessAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task StopCurrentWorkAsync_DuringScheduledWork_EndsItNow()
	{
		var meeting = CreateScheduledEntry(5, Now.AddMinutes(-15), Now.AddMinutes(15));
		SetEntries(meeting);
		await InitializeSut();
		_mockWorkEntryService
			.Setup(s => s.EditWorkEntryAsync(5, It.IsAny<WorkEntryChanges>(), It.IsAny<CancellationToken>()))
			.Callback(() => SetEntries(CreateScheduledEntry(5, meeting.StartTime, Now)))
			.ReturnsAsync(Result.Success(meeting));
		var received = new List<WorkEntry?>();
		_sut.CurrentWorkChanged += (_, work) => received.Add(work);

		var result = await _sut.StopCurrentWorkAsync(TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		var endedNow = new WorkEntryChanges(EndTime: Now);
		_mockWorkEntryService.Verify(s => s.EditWorkEntryAsync(5, endedNow, It.IsAny<CancellationToken>()), Times.Once);
		_mockWorkEntryService.Verify(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
		received.Should().ContainSingle().Which.Should().BeNull();
		_sut.IsWorking.Should().BeFalse();
	}

	[Fact]
	public async Task StopCurrentWorkAsync_AfterScheduledWorkEndedDuringSleep_LeavesItAsItWas()
	{
		SetEntries(CreateScheduledEntry(5, Now.AddMinutes(-15), Now.AddMinutes(15)));
		await InitializeSut();
		_timeProvider.Sleep(TimeSpan.FromHours(2));

		var result = await _sut.StopCurrentWorkAsync(TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		result.Value.Should().BeNull();
		_mockWorkEntryService.Verify(s => s.EditWorkEntryAsync(It.IsAny<int>(), It.IsAny<WorkEntryChanges>(), It.IsAny<CancellationToken>()), Times.Never);
		_sut.IsWorking.Should().BeFalse();
	}

	[Fact]
	public async Task StopCurrentWorkAsync_WhileTracking_StopsTheTracking()
	{
		await InitializeSut(CreateActiveEntry());
		_mockWorkEntryService
			.Setup(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.Callback(SetNoActiveWork)
			.ReturnsAsync(Result.Success(CreateCompletedEntry()));

		var result = await _sut.StopCurrentWorkAsync(TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		_mockWorkEntryService.Verify(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Once);
		_mockWorkEntryService.Verify(s => s.EditWorkEntryAsync(It.IsAny<int>(), It.IsAny<WorkEntryChanges>(), It.IsAny<CancellationToken>()), Times.Never);
		_sut.IsWorking.Should().BeFalse();
	}

	[Fact]
	public async Task StopCurrentWorkAsync_WithoutWork_ChangesNothing()
	{
		await InitializeSut();
		var modified = false;
		_sut.WorkEntriesModified += (_, _) => modified = true;

		var result = await _sut.StopCurrentWorkAsync(TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue();
		_mockWorkEntryService.Verify(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
		_mockWorkEntryService.Verify(s => s.EditWorkEntryAsync(It.IsAny<int>(), It.IsAny<WorkEntryChanges>(), It.IsAny<CancellationToken>()), Times.Never);
		modified.Should().BeFalse();
	}

	[Fact]
	public async Task StopTrackingAsync_DuringScheduledWork_ShowsTheScheduledWorkAgain()
	{
		var active = CreateActiveEntry();
		var meeting = CreateScheduledEntry(5, Now.AddMinutes(-15), Now.AddMinutes(15));
		SetEntries(meeting);
		await InitializeSut(active);
		_mockWorkEntryService
			.Setup(s => s.StopWorkAsync(It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.Callback(SetNoActiveWork)
			.ReturnsAsync(Result.Success(CreateCompletedEntry()));
		var received = new List<WorkEntry?>();
		_sut.CurrentWorkChanged += (_, work) => received.Add(work);

		await _sut.StopTrackingAsync(TestContext.Current.CancellationToken);

		_sut.IsTracking.Should().BeFalse();
		_sut.ScheduledWork.Should().BeSameAs(meeting);
		received.Should().ContainSingle().Which.Should().BeSameAs(meeting);
	}

	#endregion
}
