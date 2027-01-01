using System.Text.Json.Serialization;

namespace WorkTracker.Avalonia.Models;

/// <summary>
/// How the text of a <see cref="TicketRule"/> is compared with the title of a suggestion. Stored as
/// a number, so a settings file with a kind from a later version still reads; such a rule matches nothing.
/// </summary>
public enum TicketRuleMatch
{
	Contains,
	Exact
}

/// <summary>
/// Gives a ticket to the suggestions that come without one, such as calendar events, by their title.
/// </summary>
public sealed record TicketRule
{
	public TicketRuleMatch Match { get; init; }

	/// <summary>
	/// The text the title contains or equals, compared without regard to case or the spaces around it.
	/// </summary>
	public string Text { get; init; } = string.Empty;

	public string TicketId { get; init; } = string.Empty;

	[JsonIgnore]
	public bool IsContains => Match == TicketRuleMatch.Contains;

	[JsonIgnore]
	public bool IsExact => Match == TicketRuleMatch.Exact;

	/// <summary>
	/// False for a rule of a kind from a later version: it is kept and can be removed, but this
	/// version neither applies nor edits it.
	/// </summary>
	[JsonIgnore]
	public bool IsKnownMatch => Enum.IsDefined(Match);

	/// <summary>
	/// Whether both rules match the same titles, whatever ticket each gives. There is one such rule
	/// at most: two with one ticket would be one too many, two with different tickets would give none.
	/// </summary>
	public bool MatchesTheSameAs(TicketRule other) =>
		Match == other.Match && string.Equals(Text?.Trim(), other.Text?.Trim(), StringComparison.OrdinalIgnoreCase);
}
