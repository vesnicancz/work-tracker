using System.Text.RegularExpressions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.Helpers;

/// <param name="Project">The ticket prefix, <c>null</c> for the entries without a ticket.</param>
/// <param name="Index">The rank by duration (0 is the longest), -1 for the entries without a ticket.</param>
public sealed record DayOverviewCategory(string? Project, TimeSpan Duration, int Index);

/// <param name="Start">Where the segment begins, as a fraction of the axis.</param>
/// <param name="Length">How much of the axis it covers, as a fraction.</param>
public sealed record DayOverviewSegment(double Start, double Length, int CategoryIndex, bool IsRunning);

/// <param name="Position">Where the hour lies on the axis, as a fraction.</param>
public sealed record DayOverviewHour(int Hour, double Position);

/// <summary>
/// The time of one day split by project and laid out on a time axis.
/// </summary>
/// <param name="NowPosition">Where the current moment lies on the axis, <c>null</c> when it is not on this day or off the axis.</param>
public sealed record DayOverview(
	TimeSpan Total,
	IReadOnlyList<DayOverviewCategory> Categories,
	IReadOnlyList<DayOverviewSegment> Segments,
	IReadOnlyList<DayOverviewHour> Hours,
	double? NowPosition)
{
	private const int NoProjectIndex = -1;

	private static readonly Regex ProjectPrefix = new("^([A-Za-z0-9]+)-", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	public static DayOverview Empty { get; } = Build([], DateTime.MinValue, DateTime.MaxValue, TimelineRange.Default);

	/// <summary>
	/// The project a ticket belongs to: its prefix before the first dash, upper-cased.
	/// </summary>
	/// <returns><c>null</c> when there is no ticket or it has no such prefix.</returns>
	public static string? ProjectOf(string? ticketId)
	{
		if (string.IsNullOrEmpty(ticketId))
		{
			return null;
		}

		var match = ProjectPrefix.Match(ticketId);
		return match.Success ? match.Groups[1].Value.ToUpperInvariant() : null;
	}

	/// <summary>
	/// An entry counts until its end, or until <paramref name="now"/> while it is active.
	/// The axis covers <paramref name="range"/> of <paramref name="day"/>, widened to whole hours to hold the entries
	/// but never beyond the day. The range is taken as valid: the settings normalize it when they are read.
	/// </summary>
	public static DayOverview Build(IEnumerable<WorkEntry> entries, DateTime day, DateTime now, TimelineRange range)
	{
		var dayStart = day.Date;
		var dayEnd = dayStart.AddDays(1);

		var items = entries
			.Select(entry => new Item(entry, ProjectOf(entry.TicketId), entry.StartTime, EffectiveEnd(entry, now)))
			.ToList();

		var axisStartHour = range.StartHour;
		var axisEndHour = range.EndHour;
		foreach (var item in items)
		{
			var start = Max(item.Start, dayStart);
			var end = Min(item.End, dayEnd);
			if (end <= start)
			{
				continue;
			}

			axisStartHour = Math.Min(axisStartHour, (int)Math.Floor((start - dayStart).TotalHours));
			axisEndHour = Math.Max(axisEndHour, (int)Math.Ceiling((end - dayStart).TotalHours));
		}

		var axisStart = dayStart.AddHours(axisStartHour);
		var axisEnd = dayStart.AddHours(axisEndHour);
		var axisLength = (axisEnd - axisStart).TotalSeconds;

		var categories = items
			.GroupBy(item => item.Project)
			.Select(group => (Project: group.Key, Duration: TimeSpan.FromTicks(group.Sum(item => (item.End - item.Start).Ticks))))
			.OrderBy(category => category.Project is null)
			.ThenByDescending(category => category.Duration)
			.ThenBy(category => category.Project, StringComparer.Ordinal)
			.ToList();

		var ranked = new List<DayOverviewCategory>(categories.Count);
		foreach (var category in categories)
		{
			ranked.Add(new DayOverviewCategory(category.Project, category.Duration, category.Project is null ? NoProjectIndex : ranked.Count));
		}

		var indexByProject = ranked.Where(category => category.Project is not null).ToDictionary(category => category.Project!, category => category.Index, StringComparer.Ordinal);

		var segments = new List<DayOverviewSegment>();
		foreach (var item in items.OrderBy(item => item.Start))
		{
			var start = Max(Max(item.Start, dayStart), axisStart);
			var end = Min(Min(item.End, dayEnd), axisEnd);
			if (end <= start)
			{
				continue;
			}

			var index = item.Project is null ? NoProjectIndex : indexByProject[item.Project];
			segments.Add(new DayOverviewSegment(
				(start - axisStart).TotalSeconds / axisLength,
				(end - start).TotalSeconds / axisLength,
				index,
				item.Entry.IsActive));
		}

		var hours = Enumerable.Range(axisStartHour, axisEndHour - axisStartHour + 1)
			.Select(hour => new DayOverviewHour(hour, (hour - axisStartHour) / (double)(axisEndHour - axisStartHour)))
			.ToList();

		double? nowPosition = now.Date == dayStart && now >= axisStart && now <= axisEnd
			? (now - axisStart).TotalSeconds / axisLength
			: null;

		return new DayOverview(
			TimeSpan.FromTicks(items.Sum(item => (item.End - item.Start).Ticks)),
			ranked,
			segments,
			hours,
			nowPosition);
	}

	private static DateTime EffectiveEnd(WorkEntry entry, DateTime now)
	{
		var end = entry.EndTime ?? now;
		return end < entry.StartTime ? entry.StartTime : end;
	}

	private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;

	private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

	private sealed record Item(WorkEntry Entry, string? Project, DateTime Start, DateTime End);
}
