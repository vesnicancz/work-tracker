using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// Picks the ticket the rules give to a title.
/// </summary>
public static class TicketRuleMatcher
{
	/// <summary>
	/// The ticket of the most specific rule that matches <paramref name="title"/>: a rule for the whole
	/// title before one for a part of it, then the longer text. Null when no rule matches, or when
	/// equally specific rules give different tickets: a wrong ticket would go unnoticed, a missing one won't.
	/// </summary>
	public static string? FindTicket(IEnumerable<TicketRule> rules, string? title)
	{
		var trimmedTitle = title?.Trim();
		if (string.IsNullOrEmpty(trimmedTitle))
		{
			return null;
		}

		var tickets = rules
			.Select(rule => (Rule: rule, Text: rule.Text?.Trim() ?? string.Empty))
			.Where(item => !string.IsNullOrWhiteSpace(item.Rule.TicketId) && Matches(item.Rule.Match, item.Text, trimmedTitle))
			.GroupBy(item => (item.Rule.IsExact, item.Text.Length))
			.OrderByDescending(group => group.Key.IsExact)
			.ThenByDescending(group => group.Key.Length)
			.FirstOrDefault()
			?.Select(item => item.Rule.TicketId.Trim())
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList();

		return tickets is [var ticket] ? ticket : null;
	}

	private static bool Matches(TicketRuleMatch match, string text, string title)
	{
		if (text.Length == 0)
		{
			return false;
		}

		return match switch
		{
			TicketRuleMatch.Contains => title.Contains(text, StringComparison.OrdinalIgnoreCase),
			TicketRuleMatch.Exact => title.Equals(text, StringComparison.OrdinalIgnoreCase),
			_ => false
		};
	}
}
