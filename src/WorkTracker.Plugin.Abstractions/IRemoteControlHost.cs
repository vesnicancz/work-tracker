namespace WorkTracker.Plugin.Abstractions;

/// <summary>
/// The application as seen by an <see cref="IRemoteControlPlugin"/>. Members can be called from any
/// thread; <see cref="StateChanged"/> can be raised on any thread as well.
/// </summary>
public interface IRemoteControlHost
{
	/// <summary>
	/// Raised when anything in <see cref="RemoteControlState"/> changes, including when
	/// <see cref="RemoteControlState.ScheduledWork"/> begins or ends, when a new day begins and when the
	/// user changes the targets in <see cref="RemoteControlState.WorkedTime"/>. Running
	/// times are left out: consumers count them from the values in the state themselves.
	/// </summary>
	event EventHandler? StateChanged;

	/// <param name="lastWorkMaxAge">How long ago work may have started to be offered as <see cref="RemoteControlState.LastWork"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	Task<RemoteControlState> GetStateAsync(TimeSpan lastWorkMaxAge, CancellationToken cancellationToken);

	/// <summary>
	/// Starts tracking new work and returns its entry. Work that is already being tracked is stopped first.
	/// </summary>
	Task<PluginResult<RemoteWrittenEntry>> StartWorkAsync(string? ticketId, string? description, CancellationToken cancellationToken);

	/// <summary>
	/// Stops the work being tracked. When nothing is, ends the <see cref="RemoteControlState.ScheduledWork"/>
	/// now, for a meeting that finished early. Returns the entry that ended, <c>null</c> when there was none.
	/// </summary>
	Task<PluginResult<RemoteWorkEntry?>> StopWorkAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Starts tracking the most recently finished work again, as the application's own offer to continue
	/// does, and returns the new entry. Scheduled work in progress isn't resumed but ends now. Fails while work is being tracked.
	/// </summary>
	/// <param name="lastWorkMaxAge">How long ago the work may have started. Fails when there is no such work.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	Task<PluginResult<RemoteWrittenEntry>> ResumeLastWorkAsync(TimeSpan lastWorkMaxAge, CancellationToken cancellationToken);

	/// <summary>
	/// Moves the start of the active work by <paramref name="delta"/>, for work that was started late
	/// or too early. Fails rather than touching another entry when the new start would overlap one.
	/// </summary>
	Task<PluginResult> ShiftActiveWorkStartAsync(TimeSpan delta, CancellationToken cancellationToken);

	/// <summary>
	/// Adds a work entry with a given time, as the application does for a suggestion with a time slot.
	/// Work that is being tracked and overlaps it ends at its start. Fails rather than touching any other
	/// entry: there is no way to ask the user about that here. Without an end, the new work keeps running.
	/// Returns the new entry with its id.
	/// </summary>
	Task<PluginResult<RemoteWrittenEntry>> AddWorkEntryAsync(string? ticketId, string? description, DateTimeOffset startTime, DateTimeOffset? endTime, CancellationToken cancellationToken);

	/// <summary>
	/// Gets today's suggestions from all enabled suggestion plugins, in the order of the plugins. A plugin
	/// that fails does not fail the call: it is listed in <see cref="RemoteSuggestions.FailedSources"/>.
	/// The results are shared with the application's suggestions dialog, including its short-lived cache.
	/// </summary>
	Task<RemoteSuggestions> GetSuggestionsAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Gets the time worked on <paramref name="date"/>, or in the week it belongs to, counted the same way
	/// as <see cref="RemoteControlState.WorkedTime"/>, with the target of that day or week.
	/// </summary>
	Task<RemoteWorkedTimeSummary> GetWorkedTimeAsync(DateOnly date, RemoteWorkedTimePeriod period, CancellationToken cancellationToken);

	/// <summary>
	/// Gets the entries that start between the start of <paramref name="from"/> and the end of
	/// <paramref name="to"/>, in order of their start.
	/// </summary>
	Task<IReadOnlyList<RemoteWorkEntry>> GetWorkEntriesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);

	/// <summary>
	/// Changes what <paramref name="changes"/> gives and returns the entry. Fails when neither a ticket nor a
	/// description would be left. When the times change, the rules of <see cref="AddWorkEntryAsync"/> apply:
	/// today or earlier, and no change to other entries except ending the work being tracked that started before it.
	/// </summary>
	Task<PluginResult<RemoteWrittenEntry>> UpdateWorkEntryAsync(int id, RemoteWorkEntryChanges changes, CancellationToken cancellationToken);

	/// <summary>
	/// Deletes an entry, the one being tracked included, and returns it as it was.
	/// </summary>
	Task<PluginResult<RemoteWorkEntry>> DeleteWorkEntryAsync(int id, CancellationToken cancellationToken);

	/// <summary>
	/// Gets the enabled worklog upload plugins.
	/// </summary>
	IReadOnlyList<RemoteWorklogProvider> GetWorklogProviders();

	/// <summary>
	/// Gets what <see cref="SubmitWorklogsAsync"/> would send for the same arguments, empty days included.
	/// </summary>
	/// <param name="date">The day, or any day of the week.</param>
	/// <param name="period">Whether it is the day or its whole week.</param>
	/// <param name="mode">A single mode, not a combination.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	Task<PluginResult<IReadOnlyList<RemoteWorklogDay>>> PreviewWorklogsAsync(DateOnly date, RemoteWorkedTimePeriod period, WorklogSubmissionMode mode, CancellationToken cancellationToken);

	/// <summary>
	/// Submits the completed work of the day or the week of <paramref name="date"/>. Can't be taken back.
	/// Succeeds even when some worklogs were refused: see <see cref="RemoteSubmissionResult.Errors"/>.
	/// </summary>
	Task<PluginResult<RemoteSubmissionResult>> SubmitWorklogsAsync(DateOnly date, RemoteWorkedTimePeriod period, WorklogSubmissionMode mode, string providerId, CancellationToken cancellationToken);

	/// <summary>
	/// Gets the user's favorites, in the order from the settings.
	/// </summary>
	IReadOnlyList<RemoteFavorite> GetFavorites();

	/// <summary>
	/// Adds a favorite and returns it with its id.
	/// </summary>
	/// <param name="name">What to show for it. Fails when empty.</param>
	/// <param name="ticketId">The ticket to work on.</param>
	/// <param name="description">The description of the work.</param>
	/// <param name="showAsTemplate">Whether it fills in the new entry dialog rather than starting work right away.</param>
	/// <param name="position">Its place among the favorites, 1 for the first. The end when <c>null</c> or past it.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	Task<PluginResult<RemoteFavorite>> AddFavoriteAsync(string name, string? ticketId, string? description, bool showAsTemplate, int? position, CancellationToken cancellationToken);

	/// <summary>
	/// Changes what <paramref name="changes"/> gives, moves the favorite when it gives a position, and returns it.
	/// </summary>
	Task<PluginResult<RemoteFavorite>> UpdateFavoriteAsync(Guid id, RemoteFavoriteChanges changes, CancellationToken cancellationToken);

	/// <summary>
	/// Removes a favorite and returns it as it was.
	/// </summary>
	Task<PluginResult<RemoteFavorite>> RemoveFavoriteAsync(Guid id, CancellationToken cancellationToken);

	/// <summary>
	/// Gets the user's ticket rules, without those of a kind this version doesn't know.
	/// </summary>
	IReadOnlyList<RemoteTicketRule> GetTicketRules();

	/// <summary>
	/// Adds the rule, or gives its ticket to the rule with the same <see cref="RemoteTicketRule.Match"/> and
	/// <see cref="RemoteTicketRule.Text"/>, and returns it as it was saved. Fails without a text or a ticket.
	/// </summary>
	Task<PluginResult<RemoteTicketRule>> SetTicketRuleAsync(RemoteTicketRule rule, CancellationToken cancellationToken);

	/// <summary>
	/// Removes the rule with this <paramref name="match"/> and <paramref name="text"/> and returns it as it was.
	/// </summary>
	Task<PluginResult<RemoteTicketRule>> RemoveTicketRuleAsync(RemoteTicketRuleMatch match, string text, CancellationToken cancellationToken);

	/// <summary>
	/// Opens the application's new work entry dialog with these values, or brings forward one that is already
	/// open. Completes once the dialog is up, without waiting for the user to close it.
	/// </summary>
	Task<PluginResult> ShowNewWorkEntryDialogAsync(string? ticketId, string? description, CancellationToken cancellationToken);

	Task<PluginResult> StartPomodoroAsync(CancellationToken cancellationToken);

	Task<PluginResult> StopPomodoroAsync(CancellationToken cancellationToken);

	Task<PluginResult> SkipPomodoroPhaseAsync(CancellationToken cancellationToken);
}
