using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// The work finished lately that the user is likely to pick up again.
/// </summary>
public static class RecentWorkFilter
{
	/// <summary>
	/// How many days back the work is looked for, today included.
	/// </summary>
	public const int Days = 7;

	public const int MaxItems = 3;

	/// <summary>
	/// The entries finished by <paramref name="now"/>, the most recently finished first, one per
	/// ticket and description, and none for the same work as <paramref name="current"/>.
	/// </summary>
	public static IReadOnlyList<WorkEntry> Select(IEnumerable<WorkEntry> entries, WorkEntry? current, DateTime now)
	{
		var seen = new HashSet<(string, string)>();
		if (current != null)
		{
			seen.Add(KeyOf(current));
		}

		return entries
			.Where(entry => !entry.IsActive && entry.EndTime is { } end && end <= now)
			.OrderByDescending(entry => entry.EndTime)
			.Where(entry => seen.Add(KeyOf(entry)))
			.Take(MaxItems)
			.ToList();
	}

	private static (string, string) KeyOf(WorkEntry entry) =>
		(Normalize(entry.TicketId), Normalize(entry.Description));

	private static string Normalize(string? text) => text?.Trim().ToUpperInvariant() ?? string.Empty;
}
