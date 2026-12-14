using System.Globalization;
using WorkTracker.Avalonia.Services;
using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// When the last work ran, for the card shown while nothing runs: "Last: yesterday 16:30–17:45".
/// </summary>
public static class LastWorkText
{
	public static string Format(WorkEntry entry, DateTime now, ILocalizationService localization)
	{
		var end = entry.EndTime is { } value ? FormatTime(value) : localization["TimeNow"];
		var range = $"{FormatTime(entry.StartTime)}–{end}";
		var day = entry.StartTime.Date;
		if (day == now.Date)
		{
			return localization.GetFormattedString("LastWorkToday", range);
		}

		if (day == now.Date.AddDays(-1))
		{
			return localization.GetFormattedString("LastWorkYesterday", range);
		}

		return localization.GetFormattedString("LastWorkOn", day.ToString("M", localization.CurrentCulture), range);
	}

	private static string FormatTime(DateTime time) => time.ToString("H:mm", CultureInfo.InvariantCulture);
}
