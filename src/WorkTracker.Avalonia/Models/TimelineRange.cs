namespace WorkTracker.Avalonia.Models;

/// <summary>
/// The whole hours the day timeline in the main window always shows, from <see cref="StartHour"/>
/// to <see cref="EndHour"/>. Entries outside of them widen the axis.
/// </summary>
public sealed record TimelineRange(int StartHour, int EndHour)
{
	public const int FirstHour = 0;
	public const int LastHour = 24;

	public static TimelineRange Default { get; } = new(8, 18);

	/// <summary>
	/// <paramref name="range"/> when it holds at least one hour of the day, <see cref="Default"/> otherwise,
	/// as for a missing or hand-edited value in the settings file.
	/// </summary>
	public static TimelineRange Normalize(TimelineRange? range) =>
		range is not null && range.StartHour >= FirstHour && range.EndHour <= LastHour && range.StartHour < range.EndHour
			? range
			: Default;
}
