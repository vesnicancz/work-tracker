using FluentAssertions;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class TicketRuleMatcherTests
{
	private static TicketRule Contains(string text, string ticketId) => new() { Match = TicketRuleMatch.Contains, Text = text, TicketId = ticketId };

	private static TicketRule Exact(string text, string ticketId) => new() { Match = TicketRuleMatch.Exact, Text = text, TicketId = ticketId };

	[Theory]
	[InlineData("Standup", "ARCH-42")]
	[InlineData("Team standup, week 51", "ARCH-42")]
	[InlineData("  STANDUP  ", "ARCH-42")]
	[InlineData("Stand-up", null)]
	[InlineData("", null)]
	[InlineData(null, null)]
	public void FindTicket_Contains_MatchesAPartOfTheTitleWhateverItsCase(string? title, string? expected)
	{
		TicketRuleMatcher.FindTicket([Contains("standup", "ARCH-42")], title).Should().Be(expected);
	}

	[Theory]
	[InlineData("New Core status", "ARCH-42")]
	[InlineData(" new core STATUS ", "ARCH-42")]
	[InlineData("New Core status update", null)]
	public void FindTicket_Exact_MatchesOnlyTheWholeTitle(string title, string? expected)
	{
		TicketRuleMatcher.FindTicket([Exact(" New Core status ", "ARCH-42")], title).Should().Be(expected);
	}

	[Fact]
	public void FindTicket_LongerTextWins_WhateverTheOrder()
	{
		TicketRule[] rules = [Contains("Standup", "ARCH-42"), Contains("Standup KLOW", "MO-3139")];

		TicketRuleMatcher.FindTicket(rules, "Standup KLOW").Should().Be("MO-3139");
		TicketRuleMatcher.FindTicket(rules.Reverse(), "Standup KLOW").Should().Be("MO-3139");
		TicketRuleMatcher.FindTicket(rules, "Standup ARCH").Should().Be("ARCH-42");
	}

	[Fact]
	public void FindTicket_WholeTitleWinsOverAPartOfItOfTheSameLength()
	{
		TicketRule[] rules = [Contains("Core", "ARCH-42"), Exact("Core", "ITO-55")];

		TicketRuleMatcher.FindTicket(rules, "core").Should().Be("ITO-55");
		TicketRuleMatcher.FindTicket(rules.Reverse(), "core").Should().Be("ITO-55");
		TicketRuleMatcher.FindTicket(rules, "Omnicore").Should().Be("ARCH-42");
	}

	[Fact]
	public void FindTicket_EquallySpecificRulesWithDifferentTickets_GiveNone()
	{
		TicketRule[] rules = [Contains("Review", "ARCH-3080"), Contains("Weekly", "ARCH-42"), Contains("ly", "ITO-55")];

		TicketRuleMatcher.FindTicket(rules, "Weekly review").Should().BeNull();
	}

	[Fact]
	public void FindTicket_EquallySpecificRulesWithTheSameTicket_GiveIt()
	{
		TicketRule[] rules = [Contains("Review", "ARCH-42"), Contains("Weekly", "arch-42")];

		TicketRuleMatcher.FindTicket(rules, "Weekly review").Should().Be("ARCH-42");
	}

	[Fact]
	public void FindTicket_RulesThatCannotWork_AreSkipped()
	{
		TicketRule[] rules =
		[
			Contains("", "ITO-1"),
			Contains("   ", "ITO-2"),
			Contains("Standup", " "),
			new() { Match = (TicketRuleMatch)7, Text = "Standup", TicketId = "ITO-3" },
			Contains("Stand", "ARCH-42")
		];

		TicketRuleMatcher.FindTicket(rules, "Standup").Should().Be("ARCH-42");
	}
}
