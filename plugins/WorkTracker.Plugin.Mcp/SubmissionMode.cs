using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Plugin.Mcp;

/// <summary>
/// The single mode a tool takes. <see cref="WorklogSubmissionMode"/> is a flags enum, for which the tool schema lists no values.
/// </summary>
internal enum SubmissionMode
{
	Timed,
	Aggregated
}

internal static class SubmissionModeExtensions
{
	public static WorklogSubmissionMode ToWorklogSubmissionMode(this SubmissionMode mode)
	{
		return mode switch
		{
			SubmissionMode.Timed => WorklogSubmissionMode.Timed,
			SubmissionMode.Aggregated => WorklogSubmissionMode.Aggregated,
			_ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null)
		};
	}
}
