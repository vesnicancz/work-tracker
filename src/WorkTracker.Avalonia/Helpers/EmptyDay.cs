namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// What the main window offers on a day without entries: today invites to start the work, a past
/// day to add it afterwards, a day still to come nothing.
/// </summary>
public sealed record EmptyDay(string TitleKey, string? TextKey, bool CanAddEntry, bool CanSuggest)
{
	public static EmptyDay For(DateTime day, DateTime now) =>
		day.Date == now.Date ? new EmptyDay("EmptyToday", "EmptyTodayText", CanAddEntry: true, CanSuggest: true)
		: day.Date < now.Date ? new EmptyDay("EmptyPastDay", null, CanAddEntry: true, CanSuggest: false)
		: new EmptyDay("EmptyFutureDay", null, CanAddEntry: false, CanSuggest: false);
}
