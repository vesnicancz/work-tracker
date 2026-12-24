namespace WorkTracker.Plugin.Abstractions;

/// <summary>
/// Fields of a worklog that a worklog upload plugin can require to be filled in.
/// </summary>
[Flags]
public enum WorklogFields
{
	None = 0,
	Ticket = 1
}
