using System.Globalization;
using WorkTracker.Application.Common;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;
using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// The messages of the application: their titles say what didn't work or what is about to happen,
/// their texts what it means.
/// </summary>
public static class Alerts
{
	/// <summary>
	/// An operation that failed for a reason the user can act on: its text says why.
	/// </summary>
	public static Alert Failure(string title, Result result, ILocalizationService localization) =>
		new(title, localization.LocalizeError(result), AlertKind.Error, localization["ButtonOK"]);

	/// <summary>
	/// An operation that failed unexpectedly: a general text, and the exception folded in the details.
	/// </summary>
	public static Alert UnexpectedFailure(string title, Exception exception, ILocalizationService localization) =>
		new(title, localization["AlertUnexpected"], AlertKind.Error, localization["ButtonOK"], Details: DetailsOf(exception));

	/// <summary>
	/// "Delete entry PROJ-1?", with what it is and when it ran; an entry without a ticket is named by
	/// its description.
	/// </summary>
	public static Alert DeleteEntry(WorkEntry entry, DateTime now, ILocalizationService localization)
	{
		var hasTicket = !string.IsNullOrWhiteSpace(entry.TicketId);
		var title = hasTicket
			? localization.GetFormattedString("DeleteEntryTitle", entry.TicketId!)
			: localization.GetFormattedString("DeleteEntryTitleDescription", entry.Description ?? string.Empty);

		var end = entry.EndTime ?? now;
		var range = $"{FormatTime(entry.StartTime)}–{(entry.EndTime is { } value ? FormatTime(value) : localization["TimeNow"])}";
		var when = $"{range} ({DurationFormatter.FormatLong(end > entry.StartTime ? end - entry.StartTime : TimeSpan.Zero, localization)})";
		var what = hasTicket && !string.IsNullOrWhiteSpace(entry.Description) ? $"{entry.Description} · {when}" : when;

		return new Alert(title, $"{what}\n{localization["DeleteEntryNoUndo"]}", AlertKind.Destructive,
			localization["Delete"], localization["Cancel"]);
	}

	/// <summary>
	/// The database is not where the configuration says, as on a drive not connected yet.
	/// </summary>
	public static Alert DatabaseUnavailable(string path, ILocalizationService localization) =>
		new(localization["DatabaseUnavailableTitle"], localization["DatabaseUnavailableMessage"], AlertKind.Warning,
			localization["ButtonRetry"], localization["ButtonQuit"], new AlertNotice(localization["DatabaseUnavailableFile"], path));

	/// <summary>
	/// The application couldn't start for any other reason; it only quits.
	/// </summary>
	public static Alert StartupFailure(Exception exception, ILocalizationService localization) =>
		new(localization["StartupErrorTitle"], localization["AlertUnexpected"], AlertKind.Error, localization["ButtonQuit"],
			Details: DetailsOf(exception));

	/// <summary>
	/// "HttpRequestException: No such host is known.": the type tells more than many messages.
	/// </summary>
	internal static string DetailsOf(Exception exception) => $"{exception.GetType().Name}: {exception.Message}";

	private static string FormatTime(DateTime time) => time.ToString("H:mm", CultureInfo.InvariantCulture);
}
