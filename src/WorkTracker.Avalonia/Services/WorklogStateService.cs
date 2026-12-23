using Microsoft.Extensions.Logging;
using WorkTracker.Application.Common;
using WorkTracker.Application.DTOs;
using WorkTracker.Domain.Services;
using WorkTracker.Application.Services;
using WorkTracker.Domain.Entities;
using WorkTracker.Avalonia.Helpers;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Service that manages the current worklog tracking state of the application.
/// Provides a single source of truth for active work tracking.
/// </summary>
public sealed class WorklogStateService : IWorklogStateService, IDisposable
{
	private readonly IWorkEntryService _workEntryService;
	private readonly IUiDispatcher _uiDispatcher;
	private readonly IActionFeedbackService _actionFeedback;
	private readonly ILocalizationService _localization;
	private readonly ISettingsService _settingsService;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger<WorklogStateService> _logger;
	private readonly SemaphoreSlim _stateLock = new(1, 1);
	private readonly Lock _refreshTimerLock = new();

	private bool _isInitialized;
	private bool _disposed;
	private WorkEntry? _activeWork;
	private WorkEntry? _scheduledWork;
	private ITimer? _refreshTimer;
	private DateTime _refreshDue;

	public WorklogStateService(
		IWorkEntryService workEntryService,
		IUiDispatcher uiDispatcher,
		IActionFeedbackService actionFeedback,
		ILocalizationService localization,
		ISettingsService settingsService,
		TimeProvider timeProvider,
		ILogger<WorklogStateService> logger)
	{
		_workEntryService = workEntryService;
		_uiDispatcher = uiDispatcher;
		_actionFeedback = actionFeedback;
		_localization = localization;
		_settingsService = settingsService;
		_timeProvider = timeProvider;
		_logger = logger;
	}

	#region Properties

	public bool IsInitialized => _isInitialized;

	public WorkEntry? ActiveWork
	{
		get
		{
			ThrowIfNotInitialized();
			return _activeWork;
		}
	}

	public bool IsTracking
	{
		get
		{
			ThrowIfNotInitialized();
			return _activeWork != null;
		}
	}

	public WorkEntry? ScheduledWork
	{
		get
		{
			ThrowIfNotInitialized();
			return _scheduledWork;
		}
	}

	public WorkEntry? CurrentWork
	{
		get
		{
			ThrowIfNotInitialized();
			return State.Current;
		}
	}

	public bool IsWorking => CurrentWork != null;

	#endregion Properties

	#region Events

	public event EventHandler<WorkEntry?>? ActiveWorkChanged;

	public event EventHandler<bool>? IsTrackingChanged;

	public event EventHandler<WorkEntry?>? CurrentWorkChanged;

	public event EventHandler? WorkEntriesModified;

	#endregion Events

	#region Initialization

	public async Task InitializeAsync()
	{
		if (_isInitialized)
		{
			_logger.LogDebug("WorklogStateService already initialized, skipping");
			return;
		}

		_logger.LogInformation("Initializing WorklogStateService");

		await _stateLock.WaitAsync();
		try
		{
			if (_isInitialized)
			{
				return;
			}

			await RefreshFromDatabaseCoreAsync(CancellationToken.None);

			_isInitialized = true;

			_logger.LogInformation(
				"WorklogStateService initialized. IsTracking={IsTracking}, ActiveWork={ActiveWorkId}, ScheduledWork={ScheduledWorkId}",
				_activeWork != null,
				_activeWork?.Id,
				_scheduledWork?.Id);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to initialize WorklogStateService");
			throw;
		}
		finally
		{
			_stateLock.Release();
		}
	}

	#endregion Initialization

	#region State Operations

	public Task<Result<WorkEntry>> StartTrackingAsync(
		string? ticketId,
		string? description,
		CancellationToken cancellationToken)
	{
		_logger.LogDebug(
			"Starting work tracking for ticket {TicketId}",
			ticketId);

		return ExecuteLockedAsync<WorkEntry>(
			(svc, ct) => svc.StartWorkAsync(ticketId, null, description, cancellationToken: ct),
			result =>
			{
				_activeWork = result.Value;
				_scheduledWork = null;
				_logger.LogDebug("Work tracking started successfully with ID {Id}", result.Value.Id);
				return Task.CompletedTask;
			},
			"StartTracking",
			cancellationToken);
	}

	private static Result<WorkEntry?> AllowNone(Result<WorkEntry> result)
	{
		return result.IsSuccess ? Result.Success<WorkEntry?>(result.Value) : Result.Failure<WorkEntry?>(result);
	}

	public async Task<Result> StopTrackingAsync(CancellationToken cancellationToken)
	{
		ThrowIfNotInitialized();

		var oldState = default(WorkState);
		var workEntriesModified = false;
		Result result;

		await _stateLock.WaitAsync(cancellationToken);
		try
		{
			oldState = State;

			if (_activeWork == null)
			{
				_logger.LogDebug("No active work to stop");
				return Result.Success();
			}

			_logger.LogDebug("Stopping work tracking for entry {Id}", _activeWork?.Id);

			result = await _workEntryService.StopWorkAsync(cancellationToken: cancellationToken);

			if (result.IsSuccess)
			{
				_activeWork = null;
				_logger.LogDebug("Work tracking stopped successfully");
				// Scheduled work in progress shows again once nothing is tracked
				await RefreshAfterSaveAsync();
				workEntriesModified = true;
			}
			else
			{
				_logger.LogWarning("Failed StopTracking: {Error}", result.Error);
			}
		}
		catch (OperationCanceledException) { throw; }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Unexpected error in StopTracking");
			result = Result.Failure($"Unexpected error: {ex.Message}");
		}
		finally
		{
			_stateLock.Release();
		}

		await RaiseEventsAsync(oldState, workEntriesModified);
		return result;
	}

	public Task<Result<WorkEntry?>> StopCurrentWorkAsync(CancellationToken cancellationToken)
	{
		ThrowIfNotInitialized();

		if (!IsWorking)
		{
			_logger.LogDebug("No current work to stop");
			return Task.FromResult(Result.Success<WorkEntry?>(null));
		}

		return ExecuteLockedAsync<WorkEntry?>(
			async (svc, ct) =>
			{
				if (_activeWork != null)
				{
					return AllowNone(await svc.StopWorkAsync(cancellationToken: ct));
				}

				// It may have ended with the state not read again yet: the timer that does so stands still
				// while the computer sleeps. Ending it now would stretch it over the time since.
				if (_scheduledWork is { } scheduledWork && scheduledWork.EndTime > Now)
				{
					_logger.LogDebug("Ending scheduled work {Id} now", scheduledWork.Id);
					return AllowNone(await svc.EditWorkEntryAsync(scheduledWork.Id, new WorkEntryChanges(EndTime: Now), ct));
				}

				return Result.Success<WorkEntry?>(null);
			},
			_ => RefreshAfterSaveAsync(),
			"StopCurrentWork",
			cancellationToken);
	}

	public Task<Result<WorkEntry>> CreateWorkEntryAsync(
		string? ticketId,
		DateTime startTime,
		string? description,
		DateTime? endTime,
		CancellationToken cancellationToken)
	{
		_logger.LogDebug(
			"Creating work entry for ticket {TicketId} from {StartTime} to {EndTime}",
			ticketId,
			startTime,
			endTime);

		return ExecuteLockedAsync<WorkEntry>(
			(svc, ct) => svc.StartWorkAsync(ticketId, startTime, description, endTime, ct),
			async result =>
			{
				_logger.LogDebug("Work entry created with ID {Id}", result.Value.Id);
				await RefreshAfterSaveAsync();
			},
			"CreateWorkEntry",
			cancellationToken);
	}

	public Task<Result<WorkEntry>> UpdateWorkEntryAsync(
		int id,
		string? ticketId,
		DateTime startTime,
		DateTime? endTime,
		string? description,
		CancellationToken cancellationToken)
	{
		_logger.LogDebug(
			"Updating work entry {Id} for ticket {TicketId}",
			id,
			ticketId);

		return ExecuteLockedAsync(
			(svc, ct) => svc.UpdateWorkEntryAsync(id, ticketId, startTime, endTime, description, ct),
			async _ =>
			{
				_logger.LogDebug("Work entry {Id} updated successfully", id);
				await RefreshAfterSaveAsync();
			},
			"UpdateWorkEntry",
			cancellationToken);
	}

	public Task<Result> ShiftActiveWorkStartAsync(TimeSpan delta, CancellationToken cancellationToken)
	{
		_logger.LogDebug("Shifting the start of active work by {Delta}", delta);

		return ExecuteLockedAsync(
			async (svc, ct) => (Result)await svc.ShiftActiveWorkStartAsync(delta, ct),
			_ => RefreshAfterSaveAsync(),
			"ShiftActiveWorkStart",
			cancellationToken);
	}

	public Task<Result> DeleteWorkEntryAsync(int id, CancellationToken cancellationToken)
	{
		_logger.LogDebug("Deleting work entry {Id}", id);

		return ExecuteLockedAsync(
			(svc, ct) => svc.DeleteWorkEntryAsync(id, ct),
			async _ =>
			{
				_logger.LogDebug("Work entry {Id} deleted successfully", id);
				await RefreshAfterSaveAsync();
			},
			"DeleteWorkEntry",
			cancellationToken);
	}

	public Task RefreshIfDueAsync()
	{
		ThrowIfNotInitialized();
		return RefreshOnScheduleAsync(onlyWhenDue: true);
	}

	public async Task NotifyWorkEntriesModifiedAsync(CancellationToken cancellationToken)
	{
		ThrowIfNotInitialized();

		_logger.LogDebug("Work entries modified notification received (external)");

		var oldState = default(WorkState);
		var refreshed = false;

		await _stateLock.WaitAsync(cancellationToken);
		try
		{
			oldState = State;

			await RefreshFromDatabaseCoreAsync(cancellationToken);
			refreshed = true;
		}
		catch (OperationCanceledException) { throw; }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to refresh state after work entries modification");
		}
		finally
		{
			_stateLock.Release();
		}

		await RaiseEventsAsync(oldState, workEntriesModified: refreshed);
	}

	public async Task<OverlapResolutionPlan> ComputeOverlapResolutionAsync(
		int? excludeEntryId, DateTime startTime, DateTime? endTime, CancellationToken cancellationToken)
	{
		ThrowIfNotInitialized();

		return await _workEntryService.ComputeOverlapResolutionAsync(excludeEntryId, startTime, endTime, cancellationToken);
	}

	public Task<Result<WorkEntry>> CreateWorkEntryWithResolutionAsync(
		string? ticketId, DateTime startTime, string? description, DateTime? endTime,
		OverlapResolutionPlan plan, CancellationToken cancellationToken)
	{
		_logger.LogDebug(
			"Creating work entry with overlap resolution for ticket {TicketId}",
			ticketId);

		return ExecuteLockedAsync<WorkEntry>(
			(svc, ct) => svc.CreateWithOverlapResolutionAsync(ticketId, startTime, description, endTime, plan, ct),
			async result =>
			{
				_logger.LogDebug("Work entry created with resolution, ID {Id}", result.Value.Id);
				await RefreshAfterSaveAsync();
			},
			"CreateWorkEntryWithResolution",
			cancellationToken);
	}

	public Task<Result<WorkEntry>> UpdateWorkEntryWithResolutionAsync(
		int id, string? ticketId, DateTime startTime, DateTime? endTime, string? description,
		OverlapResolutionPlan plan, CancellationToken cancellationToken)
	{
		_logger.LogDebug(
			"Updating work entry {Id} with overlap resolution",
			id);

		return ExecuteLockedAsync(
			(svc, ct) => svc.UpdateWithOverlapResolutionAsync(id, ticketId, startTime, endTime, description, plan, ct),
			async _ =>
			{
				_logger.LogDebug("Work entry {Id} updated with resolution", id);
				await RefreshAfterSaveAsync();
			},
			"UpdateWorkEntryWithResolution",
			cancellationToken);
	}

	#endregion State Operations

	#region Locked Execution Helpers

	private Task<Result<T>> ExecuteLockedAsync<T>(
		Func<IWorkEntryService, CancellationToken, Task<Result<T>>> operation,
		Func<Result<T>, Task> onSuccess,
		string operationName,
		CancellationToken cancellationToken)
	{
		return ExecuteLockedCoreAsync(operation, onSuccess, Result.Failure<T>, operationName, cancellationToken);
	}

	private Task<Result> ExecuteLockedAsync(
		Func<IWorkEntryService, CancellationToken, Task<Result>> operation,
		Func<Result, Task> onSuccess,
		string operationName,
		CancellationToken cancellationToken)
	{
		return ExecuteLockedCoreAsync(operation, onSuccess, Result.Failure, operationName, cancellationToken);
	}

	/// <summary>
	/// Executes a state-modifying operation under the state lock, with exception handling and
	/// event raising.
	/// </summary>
	private async Task<TResult> ExecuteLockedCoreAsync<TResult>(
		Func<IWorkEntryService, CancellationToken, Task<TResult>> operation,
		Func<TResult, Task> onSuccess,
		Func<string, TResult> toFailure,
		string operationName,
		CancellationToken cancellationToken)
		where TResult : Result
	{
		ThrowIfNotInitialized();

		var oldState = default(WorkState);
		var workEntriesModified = false;
		TResult result;

		await _stateLock.WaitAsync(cancellationToken);
		try
		{
			oldState = State;

			result = await operation(_workEntryService, cancellationToken);

			if (result.IsSuccess)
			{
				await onSuccess(result);
				workEntriesModified = true;
			}
			else
			{
				_logger.LogWarning("Failed {Operation}: {Error}", operationName, result.Error);
			}
		}
		catch (OperationCanceledException) { throw; }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Unexpected error in {Operation}", operationName);
			result = toFailure($"Unexpected error: {ex.Message}");
		}
		finally
		{
			_stateLock.Release();
		}

		await RaiseEventsAsync(oldState, workEntriesModified);
		return result;
	}

	#endregion Locked Execution Helpers

	#region Private Helpers

	/// <returns>Whether the work being tracked was ended because an entry began.</returns>
	private async Task<bool> RefreshFromDatabaseCoreAsync(CancellationToken cancellationToken)
	{
		_logger.LogDebug("Refreshing state from database");

		var activeWork = await _workEntryService.GetActiveWorkAsync(cancellationToken);
		var now = Now;
		var entries = (await _workEntryService.GetWorkEntriesByDateRangeAsync(now.AddDays(-1), now.AddDays(1), cancellationToken)).ToList();

		var workEnded = activeWork != null
			&& FindEntryBegunDuring(activeWork, entries, now) is { } begun
			&& await EndWorkAsync(activeWork, begun, cancellationToken);
		if (workEnded)
		{
			activeWork = await _workEntryService.GetActiveWorkAsync(cancellationToken);
			entries = (await _workEntryService.GetWorkEntriesByDateRangeAsync(now.AddDays(-1), now.AddDays(1), cancellationToken)).ToList();
		}

		_activeWork = activeWork;
		_scheduledWork = activeWork == null ? FindScheduledWork(entries, now) : null;
		ScheduleRefresh(NextBoundary(entries, now), now);

		_logger.LogDebug(
			"State refreshed: IsTracking={IsTracking}, ScheduledWork={ScheduledWorkId}",
			_activeWork != null,
			_scheduledWork?.Id);
		return workEnded;
	}

	/// <summary>
	/// The first entry that began after the work being tracked did, such as a meeting planned while it ran.
	/// Only the entries read for the state count: work forgotten for longer ends at the meeting once it
	/// is stopped, by the same rule in the work entry service.
	/// </summary>
	private static WorkEntry? FindEntryBegunDuring(WorkEntry activeWork, IEnumerable<WorkEntry> entries, DateTime now)
	{
		return entries
			.Where(e => e.Id != activeWork.Id && e.StartTime > activeWork.StartTime && e.StartTime <= now)
			.MinBy(e => e.StartTime);
	}

	/// <summary>
	/// Ends the work being tracked where <paramref name="begun"/> starts, as stopping it would anyway, so
	/// that the state shows the meeting and the time isn't counted twice. The application saves this on
	/// its own, so the user is told unless the settings turn off the reports of automatic changes.
	/// </summary>
	private async Task<bool> EndWorkAsync(WorkEntry activeWork, WorkEntry begun, CancellationToken cancellationToken)
	{
		var result = await _workEntryService.StopWorkAsync(begun.StartTime, cancellationToken);
		if (result.IsFailure)
		{
			_logger.LogWarning("Failed to end work {Id} where entry {BegunId} begins: {Error}", activeWork.Id, begun.Id, result.Error);
			return false;
		}

		_logger.LogInformation("Ended work {Id} at {EndTime}, where entry {BegunId} begins", activeWork.Id, begun.StartTime, begun.Id);
		if (!_settingsService.Settings.NotifyAutomaticChanges)
		{
			return true;
		}

		var message = _localization.GetFormattedString("WorkEndedWhenEntryBegan", DescribeWork(activeWork), begun.StartTime.ToString("HH:mm"), DescribeWork(begun));

		// Not awaited: the state lock is held here, and the report waits for the UI thread
		_ = _actionFeedback.ReportSuccessAsync(message, CancellationToken.None);
		return true;
	}

	private static string DescribeWork(WorkEntry entry)
	{
		return WorkDescription.Describe(entry.TicketId, entry.Description);
	}

	/// <summary>
	/// The entry with a fixed start and end whose time covers <paramref name="now"/>, such as a meeting.
	/// </summary>
	private static WorkEntry? FindScheduledWork(IEnumerable<WorkEntry> entries, DateTime now)
	{
		return entries.Where(e => e.EndTime > now && e.StartTime <= now).MaxBy(e => e.StartTime);
	}

	/// <summary>
	/// Scheduled work begins and ends without anything being saved, so the state has to be read again
	/// then, and work being tracked ends when an entry begins. Midnight brings the next day's entries into the range the state is read from.
	/// </summary>
	private static DateTime NextBoundary(IEnumerable<WorkEntry> entries, DateTime now)
	{
		return entries
			.Where(e => e.EndTime.HasValue)
			.SelectMany(e => new[] { e.StartTime, e.EndTime!.Value })
			.Where(time => time > now)
			.Append(now.Date.AddDays(1))
			.Min();
	}

	private void ScheduleRefresh(DateTime due, DateTime now)
	{
		_refreshDue = due;

		lock (_refreshTimerLock)
		{
			if (_disposed)
			{
				return;
			}

			_refreshTimer?.Dispose();
			_refreshTimer = _timeProvider.CreateTimer(_ => _ = RefreshOnScheduleAsync(onlyWhenDue: false), null, due - now, Timeout.InfiniteTimeSpan);
		}
	}

	/// <param name="onlyWhenDue">
	/// Checked under the state lock, so that a refresh that has just run isn't repeated. The timer goes
	/// ahead anyway: it can fire a moment early.
	/// </param>
	private async Task RefreshOnScheduleAsync(bool onlyWhenDue)
	{
		var oldState = default(WorkState);
		var workEnded = false;
		try
		{
			await _stateLock.WaitAsync();
			try
			{
				if (onlyWhenDue && Now < _refreshDue)
				{
					return;
				}

				oldState = State;
				workEnded = await RefreshFromDatabaseCoreAsync(CancellationToken.None);
			}
			finally
			{
				_stateLock.Release();
			}
		}
		catch (ObjectDisposedException)
		{
			return;
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to refresh the state when scheduled work began or ended, trying again in a minute");
			var now = Now;
			ScheduleRefresh(now.AddMinutes(1), now);
			return;
		}

		await RaiseEventsAsync(oldState, workEntriesModified: workEnded);
	}

	/// <summary>
	/// The change is already saved, so the caller has to hear that it succeeded: a reported failure would
	/// make the user save it again. A failed refresh leaves the state as it was until the next one. It
	/// isn't cancellable, because the state has to follow what was saved even if the caller has given up.
	/// </summary>
	private async Task RefreshAfterSaveAsync()
	{
		try
		{
			await RefreshFromDatabaseCoreAsync(CancellationToken.None);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to refresh state after a saved change");
		}
	}

	/// <summary>
	/// Raises events for state changes on the UI thread, because subscribers touch UI objects and
	/// not every caller starts there: the Pomodoro timer calls in from the thread pool.
	/// Must be called AFTER releasing _stateLock to prevent deadlocks if subscribers call back into
	/// this service. The change is already saved by now, so a failing subscriber is only logged and
	/// does not turn the operation into a failure.
	/// </summary>
	private async Task RaiseEventsAsync(WorkState oldState, bool workEntriesModified)
	{
		if (State == oldState && !workEntriesModified)
		{
			return;
		}

		try
		{
			await _uiDispatcher.InvokeAsync(() =>
			{
				RaiseEvents(oldState, workEntriesModified);
				return Task.FromResult(true);
			}, CancellationToken.None);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "A subscriber failed while handling a worklog state change");
		}
	}

	private void RaiseEvents(WorkState oldState, bool workEntriesModified)
	{
		var state = State;
		if (state.Active != oldState.Active)
		{
			_logger.LogDebug("Raising ActiveWorkChanged event: ActiveWorkId={ActiveWorkId}", state.Active?.Id);
			ActiveWorkChanged?.Invoke(this, state.Active);
		}

		if (state.Current != oldState.Current)
		{
			_logger.LogDebug("Raising CurrentWorkChanged event: CurrentWorkId={CurrentWorkId}", state.Current?.Id);
			CurrentWorkChanged?.Invoke(this, state.Current);
		}

		var isTracking = state.Active != null;
		if (isTracking != (oldState.Active != null))
		{
			_logger.LogDebug("Raising IsTrackingChanged event: IsTracking={IsTracking}", isTracking);
			IsTrackingChanged?.Invoke(this, isTracking);
		}

		if (workEntriesModified)
		{
			_logger.LogDebug("Raising WorkEntriesModified event");
			WorkEntriesModified?.Invoke(this, EventArgs.Empty);
		}
	}

	#endregion Private Helpers

	#region Validation

	private void ThrowIfNotInitialized()
	{
		if (!_isInitialized)
		{
			throw new InvalidOperationException(
				"WorklogStateService must be initialized before use. " +
				"Call InitializeAsync() first during application startup.");
		}
	}

	#endregion Validation

	public void Dispose()
	{
		lock (_refreshTimerLock)
		{
			_disposed = true;
			_refreshTimer?.Dispose();
			_refreshTimer = null;
		}

		_stateLock.Dispose();
	}

	private DateTime Now => _timeProvider.GetLocalNow().DateTime;

	private WorkState State => new(_activeWork, _scheduledWork);

	/// <summary>The work being tracked and the scheduled work in progress, which is <c>null</c> while tracking.</summary>
	private readonly record struct WorkState(WorkEntry? Active, WorkEntry? Scheduled)
	{
		public WorkEntry? Current => Active ?? Scheduled;
	}
}
