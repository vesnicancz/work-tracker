using WorkTracker.Application.Common;
using WorkTracker.Domain.Services;
using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Service that manages the current worklog tracking state of the application.
/// Provides a single source of truth for active work tracking.
/// </summary>
public interface IWorklogStateService
{
	/// <summary>
	/// Gets whether the service has been initialized
	/// </summary>
	bool IsInitialized { get; }

	/// <summary>
	/// Gets the currently active work entry, or null if no work is being tracked
	/// </summary>
	WorkEntry? ActiveWork { get; }

	/// <summary>
	/// Gets whether work is currently being tracked
	/// </summary>
	bool IsTracking { get; }

	/// <summary>
	/// The entry with a fixed start and end, such as a meeting, whose time covers this moment.
	/// <c>null</c> while work is being tracked and when there is no such entry. Follows the clock:
	/// <see cref="CurrentWorkChanged"/> reports when one begins or ends.
	/// </summary>
	WorkEntry? ScheduledWork { get; }

	/// <summary>
	/// The work going on at this moment: the tracked work, or else the scheduled work in progress.
	/// </summary>
	WorkEntry? CurrentWork { get; }

	/// <summary>
	/// Whether any work is going on: work is being tracked, or scheduled work is in progress.
	/// </summary>
	bool IsWorking { get; }

	/// <summary>
	/// Initializes the service by loading the current state from the database.
	/// Must be called before using any other methods or properties.
	/// </summary>
	Task InitializeAsync();

	/// <summary>
	/// Starts tracking a new work entry with the current time.
	/// Automatically notifies about state changes.
	/// </summary>
	Task<Result<WorkEntry>> StartTrackingAsync(string? ticketId, string? description, CancellationToken cancellationToken);

	/// <summary>
	/// Stops tracking the currently active work entry.
	/// Automatically notifies about state changes.
	/// </summary>
	Task<Result> StopTrackingAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Ends the work going on at this moment: stops the tracked work, or ends the scheduled work in
	/// progress now. Does nothing when no work is going on.
	/// Automatically notifies about state changes.
	/// </summary>
	/// <returns>The entry that ended, <c>null</c> when there was none.</returns>
	Task<Result<WorkEntry?>> StopCurrentWorkAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Creates a new work entry with custom start/end times.
	/// Automatically notifies about state changes.
	/// </summary>
	Task<Result<WorkEntry>> CreateWorkEntryAsync(
		string? ticketId,
		DateTime startTime,
		string? description,
		DateTime? endTime,
		CancellationToken cancellationToken);

	/// <summary>
	/// Updates an existing work entry and returns it as saved.
	/// Automatically notifies about state changes.
	/// </summary>
	Task<Result<WorkEntry>> UpdateWorkEntryAsync(
		int id,
		string? ticketId,
		DateTime startTime,
		DateTime? endTime,
		string? description,
		CancellationToken cancellationToken);

	/// <summary>
	/// Moves the start of the work running at this moment, going by the database rather than by what
	/// this service last saw: the CLI could have stopped that work in the meantime.
	/// Automatically notifies about state changes.
	/// </summary>
	Task<Result> ShiftActiveWorkStartAsync(TimeSpan delta, CancellationToken cancellationToken);

	/// <summary>
	/// Deletes a work entry.
	/// Automatically notifies about state changes.
	/// </summary>
	Task<Result> DeleteWorkEntryAsync(int id, CancellationToken cancellationToken);

	/// <summary>
	/// Event raised when the active work entry changes
	/// </summary>
	event EventHandler<WorkEntry?>? ActiveWorkChanged;

	/// <summary>
	/// Event raised when the tracking state changes
	/// </summary>
	event EventHandler<bool>? IsTrackingChanged;

	/// <summary>
	/// Event raised when <see cref="CurrentWork"/> changes, also when scheduled work begins or ends
	/// </summary>
	event EventHandler<WorkEntry?>? CurrentWorkChanged;

	/// <summary>
	/// Event raised when work entries have been modified (created, updated, deleted).
	/// </summary>
	event EventHandler? WorkEntriesModified;

	/// <summary>
	/// Notifies that work entries have been modified by external operations.
	/// Refreshes internal state from the database before raising the event.
	/// </summary>
	Task NotifyWorkEntriesModifiedAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Reads the state again if an entry has begun or ended since it was last read. A timer does so on
	/// time, but it stands still while the computer sleeps; calling this regularly catches up after waking.
	/// </summary>
	Task RefreshIfDueAsync();

	/// <summary>
	/// Computes an overlap resolution plan for a new or updated work entry.
	/// </summary>
	Task<OverlapResolutionPlan> ComputeOverlapResolutionAsync(
		int? excludeEntryId, DateTime startTime, DateTime? endTime, CancellationToken cancellationToken);

	/// <summary>
	/// Creates a new work entry with automatic overlap resolution.
	/// </summary>
	Task<Result<WorkEntry>> CreateWorkEntryWithResolutionAsync(
		string? ticketId, DateTime startTime, string? description, DateTime? endTime,
		OverlapResolutionPlan plan, CancellationToken cancellationToken);

	/// <summary>
	/// Updates an existing work entry with automatic overlap resolution and returns it as saved.
	/// </summary>
	Task<Result<WorkEntry>> UpdateWorkEntryWithResolutionAsync(
		int id, string? ticketId, DateTime startTime, DateTime? endTime, string? description,
		OverlapResolutionPlan plan, CancellationToken cancellationToken);
}
