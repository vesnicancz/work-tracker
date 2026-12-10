using System.Globalization;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// A whole hour in a timeline picker, shown on the 24-hour clock like the timeline itself ("8:00", "24:00").
/// </summary>
public sealed record TimelineHourOption(int Hour)
{
	public string DisplayName => string.Create(CultureInfo.InvariantCulture, $"{Hour}:00");

	public override string ToString() => DisplayName;
}
