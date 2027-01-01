using WorkTracker.Avalonia.Models;
using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// The changes to the ticket rules in the settings, one rule at a time, for everything that makes them:
/// the Settings window and the remote controllers. None of them holds the whole list, so none can
/// overwrite what another one changed meanwhile.
/// </summary>
public static class TicketRuleList
{
	/// <summary>
	/// A rule with its texts as the settings keep them. Null without a text or a ticket: such a rule
	/// would match nothing, or give no ticket.
	/// </summary>
	public static TicketRule? Create(TicketRuleMatch match, string? text, string? ticketId)
	{
		var trimmedText = text?.Trim();
		var ticket = WorkEntry.NormalizeTexts(ticketId, null).TicketId;

		return string.IsNullOrEmpty(trimmedText) || ticket == null
			? null
			: new TicketRule { Match = match, Text = trimmedText, TicketId = ticket };
	}

	/// <summary>
	/// Puts <paramref name="rule"/> in the place of <paramref name="edited"/>, the rule it is a new version
	/// of, or of the one that matches the same titles, and at the end when there is neither. No other
	/// rule that matches the same titles stays.
	/// </summary>
	public static void Set(IList<TicketRule> rules, TicketRule rule, TicketRule? edited)
	{
		var index = edited == null ? -1 : IndexOf(rules, edited);
		if (index < 0)
		{
			index = IndexOfTheSameMatch(rules, rule);
		}

		for (var i = rules.Count - 1; i >= 0; i--)
		{
			if (i != index && rules[i].MatchesTheSameAs(rule))
			{
				rules.RemoveAt(i);
				if (i < index)
				{
					index--;
				}
			}
		}

		if (index >= 0)
		{
			rules[index] = rule;
		}
		else
		{
			rules.Add(rule);
		}
	}

	/// <summary>
	/// Removes <paramref name="rule"/>, or when it is not there as it was, the one that matches the same titles.
	/// </summary>
	public static void Remove(IList<TicketRule> rules, TicketRule rule)
	{
		var index = IndexOf(rules, rule);
		if (index >= 0)
		{
			rules.RemoveAt(index);
		}
	}

	/// <summary>
	/// The rule itself, or when something else changed its ticket meanwhile, the one that matches the same titles.
	/// </summary>
	private static int IndexOf(IList<TicketRule> rules, TicketRule rule)
	{
		var index = rules.IndexOf(rule);
		return index >= 0 ? index : IndexOfTheSameMatch(rules, rule);
	}

	private static int IndexOfTheSameMatch(IList<TicketRule> rules, TicketRule rule)
	{
		for (var i = 0; i < rules.Count; i++)
		{
			if (rules[i].MatchesTheSameAs(rule))
			{
				return i;
			}
		}

		return -1;
	}
}
