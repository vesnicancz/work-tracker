using System.Text.RegularExpressions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.Helpers;

/// <param name="Project">The ticket prefix, <c>null</c> for the entries without a ticket.</param>
/// <param name="Index">The rank by duration (0 is the longest), -1 for the entries without a ticket.</param>
public sealed record DayOverviewCategory(string? Project, TimeSpan Duration, int Index);

/// <param name="Start">Where the segment begins, as a fraction of the axis.</param>
/// <param name="Length">How much of the axis it covers, as a fraction.</param>
/// <param name="IsRunning">Whether its work runs now: tracked, or under way with a fixed end, such as a meeting.</param>
/// <param name="IsOvertime">Whether it was worked past the moment the daily target was reached. An entry that
/// crosses that moment, or the current one, is split there.</param>
public sealed record DayOverviewSegment(double Start, double Length, int CategoryIndex, bool IsRunning, bool IsOvertime);

/// <param name="Position">Where the hour lies on the axis, as a fraction.</param>
public sealed record DayOverviewHour(int Hour, double Position);

/// <summary>
/// How the time worked on a day stands against the daily target.
/// </summary>
/// <param name="Worked">The time worked that day so far: <see cref="DayOverview.Total"/> without the parts of the
/// entries still ahead of now.</param>
/// <param name="ReachedAt">When the time worked reached the target. While it has not, the estimate for work running
/// today, tracked or under way like a meeting: now plus <see cref="Remaining"/>, unless that falls on the next day. Otherwise <c>null</c>.</param>
/// <param name="Position">Where <paramref name="ReachedAt"/> lies on the axis, as a fraction; the axis widens to hold it.</param>
/// <param name="IsOpen">Whether work can still be added to the day: it is today, or one of its entries still runs.</param>
public sealed record DayGoal(TimeSpan Target, TimeSpan Worked, DateTime? ReachedAt, double? Position, bool IsOpen)
{
	public bool IsReached => Worked >= Target;

	/// <summary>
	/// Whether <see cref="ReachedAt"/> is when the running work is expected to reach the target.
	/// </summary>
	public bool IsEstimate => !IsReached && ReachedAt != null;

	public TimeSpan Remaining => IsReached ? TimeSpan.Zero : Target - Worked;

	public TimeSpan Overtime => IsReached ? Worked - Target : TimeSpan.Zero;

	/// <summary>
	/// How much of the target is worked, from 0 to 1.
	/// </summary>
	public double Progress => Math.Min(Worked / Target, 1);
}

/// <summary>
/// The time of one day split by project and laid out on a time axis.
/// </summary>
/// <param name="NowPosition">Where the current moment lies on the axis, <c>null</c> when it is not on this day or off the axis.</param>
/// <param name="Goal">The day against the daily target, <c>null</c> without a target, for a day without entries and for a day still to come.</param>
public sealed record DayOverview(
	TimeSpan Total,
	IReadOnlyList<DayOverviewCategory> Categories,
	IReadOnlyList<DayOverviewSegment> Segments,
	IReadOnlyList<DayOverviewHour> Hours,
	double? NowPosition,
	DayGoal? Goal)
{
	private const int NoProjectIndex = -1;

	private static readonly Regex ProjectPrefix = new("^([A-Za-z0-9]+)-", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	public static DayOverview Empty { get; } = Build([], DateTime.MinValue, DateTime.MaxValue, TimelineRange.Default, null);

	/// <summary>
	/// The colour of the project of a ticket that day, as <see cref="DayOverviewCategory.Index"/>:
	/// -1 for a ticket without a project or of a project the day has no time for.
	/// </summary>
	public int CategoryIndexOf(string? ticketId) =>
		ProjectOf(ticketId) is { } project
			? Categories.FirstOrDefault(category => category.Project == project)?.Index ?? -1
			: -1;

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
	/// and the moment of the daily target, but never beyond the day. The range is taken as valid: the settings
	/// normalize it when they are read.
	/// </summary>
	/// <param name="target">The daily target, <c>null</c> when it is not shown.</param>
	public static DayOverview Build(IEnumerable<WorkEntry> entries, DateTime day, DateTime now, TimelineRange range, TimeSpan? target)
	{
		var dayStart = day.Date;
		var dayEnd = dayStart.AddDays(1);

		var items = entries
			.Select(entry => new Item(entry, ProjectOf(entry.TicketId), entry.StartTime, EffectiveEnd(entry, now)))
			.ToList();
		var total = TimeSpan.FromTicks(items.Sum(item => (item.End - item.Start).Ticks));

		var goal = target is { } dailyTarget && items.Count > 0 && dayStart <= now.Date
			? BuildGoal(items, dayStart, now, dailyTarget)
			: null;
		var reachedAt = goal?.ReachedAt;
		// Work past the target, up to now: what lies ahead of now is not worked yet
		var overtimeFrom = goal is { IsReached: true } ? reachedAt : null;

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

		if (reachedAt is { } goalTime)
		{
			axisStartHour = Math.Min(axisStartHour, (int)Math.Floor((goalTime - dayStart).TotalHours));
			axisEndHour = Math.Max(axisEndHour, (int)Math.Ceiling((goalTime - dayStart).TotalHours));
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
			var overtimeStart = overtimeFrom is { } from ? Min(Max(from, start), end) : end;
			var overtimeEnd = Min(Max(now, overtimeStart), end);
			if (overtimeStart > start)
			{
				segments.Add(Segment(start, overtimeStart, false));
			}

			if (overtimeEnd > overtimeStart)
			{
				segments.Add(Segment(overtimeStart, overtimeEnd, true));
			}

			if (end > overtimeEnd)
			{
				segments.Add(Segment(overtimeEnd, end, false));
			}

			DayOverviewSegment Segment(DateTime from, DateTime to, bool isOvertime) => new(
				(from - axisStart).TotalSeconds / axisLength,
				(to - from).TotalSeconds / axisLength,
				index,
				item.IsRunningAt(now),
				isOvertime);
		}

		var hours = Enumerable.Range(axisStartHour, axisEndHour - axisStartHour + 1)
			.Select(hour => new DayOverviewHour(hour, (hour - axisStartHour) / (double)(axisEndHour - axisStartHour)))
			.ToList();

		double? nowPosition = now.Date == dayStart && now >= axisStart && now <= axisEnd
			? (now - axisStart).TotalSeconds / axisLength
			: null;

		return new DayOverview(
			total,
			ranked,
			segments,
			hours,
			nowPosition,
			goal == null ? null : goal with { Position = reachedAt is { } time ? (time - axisStart).TotalSeconds / axisLength : null });
	}

	/// <summary>
	/// The day against <paramref name="target"/>, without the position on the axis. Each entry counts up to now,
	/// so the target is never reached at a moment still to come. Entries that overlap count twice, as in <see cref="Total"/>.
	/// </summary>
	private static DayGoal BuildGoal(List<Item> items, DateTime dayStart, DateTime now, TimeSpan target)
	{
		var dayEnd = dayStart.AddDays(1);
		var worked = items
			.Select(item => item with { End = Min(item.End, now) })
			.Where(item => item.End > item.Start)
			.ToList();
		var workedTime = TimeSpan.FromTicks(worked.Sum(item => (item.End - item.Start).Ticks));
		var isToday = now.Date == dayStart;

		DateTime? reachedAt;
		if (workedTime >= target)
		{
			// Reached only by the part of an entry past midnight: it counts as reached when the day ended
			reachedAt = ReachedWithinDay(worked, dayStart, target) ?? dayEnd;
		}
		else
		{
			var estimate = now + (target - workedTime);
			reachedAt = isToday && items.Any(item => item.IsRunningAt(now)) && estimate < dayEnd ? estimate : null;
		}

		return new DayGoal(target, workedTime, reachedAt, null, isToday || items.Any(item => item.Entry.IsActive));
	}

	/// <summary>
	/// When the time worked within the day, adding up the entries as they run, reached <paramref name="target"/>.
	/// </summary>
	private static DateTime? ReachedWithinDay(List<Item> items, DateTime dayStart, TimeSpan target)
	{
		var dayEnd = dayStart.AddDays(1);
		var changes = items
			.Select(item => (Start: Max(item.Start, dayStart), End: Min(item.End, dayEnd)))
			.Where(span => span.End > span.Start)
			.SelectMany(span => new[] { (Time: span.Start, Running: 1), (Time: span.End, Running: -1) })
			.OrderBy(change => change.Time)
			.ToList();

		var worked = TimeSpan.Zero;
		var running = 0;
		var previous = DateTime.MinValue;
		foreach (var change in changes)
		{
			if (running > 0)
			{
				var gained = (change.Time - previous) * running;
				if (worked + gained >= target)
				{
					return previous + (target - worked) / running;
				}

				worked += gained;
			}

			running += change.Running;
			previous = change.Time;
		}

		return null;
	}

	private static DateTime EffectiveEnd(WorkEntry entry, DateTime now)
	{
		var end = entry.EndTime ?? now;
		return end < entry.StartTime ? entry.StartTime : end;
	}

	private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;

	private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

	private sealed record Item(WorkEntry Entry, string? Project, DateTime Start, DateTime End)
	{
		/// <summary>
		/// Work runs while its entry is tracked, or while one with a fixed end, such as a meeting, is under way.
		/// </summary>
		public bool IsRunningAt(DateTime now) => Entry.IsActive || (Start <= now && End > now);
	}
}
