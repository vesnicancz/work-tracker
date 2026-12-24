using WorkTracker.Domain.Services;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// The entry being saved, which the others give way to.
/// </summary>
public sealed record OverlapNewEntry(string? TicketId, string? Description, DateTime Start, DateTime? End);

/// <summary>
/// How a bar is drawn: an existing entry in the colour of its project, or the new entry, which
/// before the save is only an outline over the others and after it a solid bar.
/// </summary>
public enum OverlapBarKind
{
	Entry,
	NewOutline,
	New,
}

/// <param name="Start">Where the bar begins, as a fraction of the axis.</param>
/// <param name="Length">How much of the axis it covers, as a fraction.</param>
/// <param name="CategoryIndex">The colour of its project, as <see cref="DayOverviewCategory.Index"/>.</param>
/// <param name="Label">The ticket, or the description of an entry without one.</param>
public sealed record OverlapBar(double Start, double Length, int CategoryIndex, string? Label, OverlapBarKind Kind);

/// <summary>
/// The entries a save changes, before it and after it, laid out on a time axis of whole hours.
/// </summary>
/// <param name="Hours">The hours on the axis, from its start to its end.</param>
public sealed record OverlapPreview(IReadOnlyList<OverlapBar> Before, IReadOnlyList<OverlapBar> After, IReadOnlyList<DayOverviewHour> Hours)
{
	/// <param name="categoryOf">The colour of the project of a ticket, as in the overview of the day.</param>
	/// <param name="now">The end of an entry still running.</param>
	public static OverlapPreview Build(OverlapNewEntry entry, OverlapResolutionPlan plan, Func<string?, int> categoryOf, DateTime now)
	{
		var newEnd = EndOf(entry.Start, entry.End, now);
		var starts = plan.Adjustments.Select(adjustment => adjustment.OriginalStart).Append(entry.Start);
		var ends = plan.Adjustments.Select(adjustment => EndOf(adjustment.OriginalStart, adjustment.OriginalEnd, now)).Append(newEnd);

		var from = FloorHour(starts.Min());
		var to = CeilingHour(ends.Max());
		if (to <= from)
		{
			to = from.AddHours(1);
		}

		var axis = (to - from).TotalHours;
		OverlapBar Bar(DateTime start, DateTime end, int category, string? label, OverlapBarKind kind) =>
			new((start - from).TotalHours / axis, Math.Max((end - start).TotalHours, 0) / axis, category, label, kind);

		var before = new List<OverlapBar>();
		var after = new List<OverlapBar>();
		foreach (var adjustment in plan.Adjustments)
		{
			var label = LabelOf(adjustment.TicketId, adjustment.Description);
			var category = categoryOf(adjustment.TicketId);
			var originalEnd = EndOf(adjustment.OriginalStart, adjustment.OriginalEnd, now);
			before.Add(Bar(adjustment.OriginalStart, originalEnd, category, label, OverlapBarKind.Entry));

			switch (adjustment.Kind)
			{
				case OverlapAdjustmentKind.TrimEnd when adjustment.NewEnd is { } trimmedEnd:
					after.Add(Bar(adjustment.OriginalStart, trimmedEnd, category, label, OverlapBarKind.Entry));
					break;
				case OverlapAdjustmentKind.TrimStart when adjustment.NewStart is { } movedStart:
					after.Add(Bar(movedStart, originalEnd, category, label, OverlapBarKind.Entry));
					break;
				case OverlapAdjustmentKind.Split when adjustment is { NewEnd: { } firstEnd, NewStart: { } secondStart }:
					after.Add(Bar(adjustment.OriginalStart, firstEnd, category, label, OverlapBarKind.Entry));
					after.Add(Bar(secondStart, originalEnd, category, label, OverlapBarKind.Entry));
					break;
			}
		}

		var newLabel = LabelOf(entry.TicketId, entry.Description);
		before.Add(Bar(entry.Start, newEnd, categoryOf(entry.TicketId), newLabel, OverlapBarKind.NewOutline));
		after.Add(Bar(entry.Start, newEnd, categoryOf(entry.TicketId), newLabel, OverlapBarKind.New));

		var hours = Enumerable.Range(0, (int)Math.Round(axis) + 1)
			.Select(offset => new DayOverviewHour(from.AddHours(offset).Hour, offset / axis))
			.ToList();

		return new OverlapPreview(before, after, hours);
	}

	public static string? LabelOf(string? ticketId, string? description) =>
		string.IsNullOrWhiteSpace(ticketId) ? description : ticketId;

	/// <summary>
	/// An entry still running ends now, or where it starts when that is still ahead.
	/// </summary>
	private static DateTime EndOf(DateTime start, DateTime? end, DateTime now) => end ?? (now > start ? now : start);

	private static DateTime FloorHour(DateTime time) => new(time.Year, time.Month, time.Day, time.Hour, 0, 0, time.Kind);

	private static DateTime CeilingHour(DateTime time)
	{
		var floor = FloorHour(time);
		return floor == time ? floor : floor.AddHours(1);
	}
}
