namespace WorkTracker.Application.Common;

/// <summary>
/// Reasons a single worklog is not submitted. The code lets a UI show them in its own language; the
/// message is what the CLI and the log use.
/// </summary>
public static class WorklogErrors
{
	public static readonly ResultError MissingTicket = new("MissingTicket", "No ticket, which the provider requires");
}
