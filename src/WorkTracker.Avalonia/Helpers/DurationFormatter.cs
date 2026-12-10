using System.Globalization;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Helpers;

public static class DurationFormatter
{
	public static string Format(int seconds)
	{
		var timeSpan = TimeSpan.FromSeconds(seconds);
		var hours = (int)timeSpan.TotalHours;
		var minutes = timeSpan.Minutes;

		if (hours > 0)
		{
			return minutes > 0 ? $"{hours}h {minutes}m" : $"{hours}h";
		}

		return $"{minutes}m";
	}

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
