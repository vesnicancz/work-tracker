namespace WorkTracker.Plugin.Abstractions;

/// <param name="Id">Identifies the entry for as long as it exists.</param>
/// <param name="TicketId">The ticket worked on.</param>
/// <param name="Description">The description of the work.</param>
/// <param name="StartTime">When the work started.</param>
/// <param name="EndTime">Null while the work is being tracked.</param>
public sealed record RemoteWorkEntry(int Id, string? TicketId, string? Description, DateTimeOffset StartTime, DateTimeOffset? EndTime);

/// <summary>
/// An entry as written, with the other entries the write ended, so that the caller learns nothing runs on.
/// </summary>
/// <param name="Entry">The entry written.</param>
/// <param name="EndedWork">The entries that ran until then and now end, with their new end.</param>
public sealed record RemoteWrittenEntry(RemoteWorkEntry Entry, IReadOnlyList<RemoteWorkEntry> EndedWork);

/// <summary>
/// What to change in a work entry. A <c>null</c> value stays as it is.
/// </summary>
/// <param name="TicketId">The new ticket. An empty or blank one removes it.</param>
/// <param name="Description">The new description. An empty or blank one removes it.</param>
/// <param name="StartTime">The new start.</param>
/// <param name="EndTime">The new end. Without it the end stays, so the work being tracked keeps running.</param>
public sealed record RemoteWorkEntryChanges(
	string? TicketId = null,
	string? Description = null,
	DateTimeOffset? StartTime = null,
	DateTimeOffset? EndTime = null);

/// <summary>
/// An enabled worklog upload plugin.
/// </summary>
/// <param name="Id">Identifies the plugin.</param>
/// <param name="Name">The name to show.</param>
/// <param name="SupportedModes">The submission modes it accepts.</param>
/// <param name="RequiredFields">The fields a worklog must have; one without them is reported as failed and not sent.</param>
public sealed record RemoteWorklogProvider(string Id, string Name, WorklogSubmissionMode SupportedModes, WorklogFields RequiredFields);

public sealed record RemoteWorklogDay(DateOnly Date, IReadOnlyList<RemoteWorklog> Worklogs);

/// <param name="TicketId">The ticket worked on.</param>
/// <param name="Description">The description of the work.</param>
/// <param name="StartTime">In aggregated mode the earliest start of the group, not a real interval.</param>
/// <param name="DurationMinutes">The time worked.</param>
public sealed record RemoteWorklog(string? TicketId, string? Description, DateTimeOffset StartTime, int DurationMinutes);

/// <param name="Total">How many worklogs there were to submit.</param>
/// <param name="Successful">How many were accepted.</param>
/// <param name="Failed">How many were not.</param>
/// <param name="Errors">What went wrong. Can be there with no failed worklog, such as a timesheet that could not be closed.</param>
public sealed record RemoteSubmissionResult(int Total, int Successful, int Failed, IReadOnlyList<RemoteSubmissionError> Errors);

/// <param name="WorklogIndex">The position among the worklogs of the preview, counted across its days. Null when unknown.</param>
/// <param name="Message">What went wrong.</param>
public sealed record RemoteSubmissionError(int? WorklogIndex, string Message);
