using System.Globalization;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Helpers;

public static class DurationFormatter
{
	/// <summary>
	/// Minutes under an hour (<c>30 min</c>), otherwise hours and minutes (<c>1 h 45 min</c>). Seconds are dropped.
	/// </summary>
	public static string FormatLong(TimeSpan duration, ILocalizationService localization)
	{
		var hours = (long)duration.TotalHours;
		return hours == 0
			? localization.GetFormattedString("DurationMinutes", duration.Minutes)
			: localization.GetFormattedString("DurationHoursMinutes", hours, duration.Minutes);
	}

	/// <summary>
	/// A target: whole hours alone (<c>8 h</c>), anything else as <see cref="FormatLong"/> (<c>7 h 30 min</c>).
	/// </summary>
	public static string FormatTarget(TimeSpan target, ILocalizationService localization)
	{
		return target.Ticks % TimeSpan.TicksPerHour == 0 && target > TimeSpan.Zero
			? localization.GetFormattedString("DurationHours", (long)target.TotalHours)
			: FormatLong(target, localization);
	}

	/// <summary>
	/// Hours without padding, then minutes and seconds (<c>0:42:18</c>).
	/// </summary>
	public static string FormatClock(TimeSpan elapsed)
	{
		return string.Create(CultureInfo.InvariantCulture, $"{(long)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}");
	}

	/// <summary>
	/// Hours without padding, then minutes (<c>0:42</c>): a clock that changes once a minute.
	/// </summary>
	public static string FormatHoursMinutes(TimeSpan elapsed)
	{
		return string.Create(CultureInfo.InvariantCulture, $"{(long)elapsed.TotalHours}:{elapsed.Minutes:00}");
	}
}
