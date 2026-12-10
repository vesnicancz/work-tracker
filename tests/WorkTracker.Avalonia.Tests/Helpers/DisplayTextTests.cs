using System.Globalization;
using FluentAssertions;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class DisplayTextTests
{
	private static readonly ILocalizationService Czech = new LocalizationService(CultureInfo.GetCultureInfo("cs"), DesignPlatform.Windows);
	private static readonly ILocalizationService English = new LocalizationService(CultureInfo.GetCultureInfo("en"), DesignPlatform.Windows);

	[Theory]
	[InlineData(1, "Odeslat 1 záznam")]
	[InlineData(2, "Odeslat 2 záznamy")]
	[InlineData(4, "Odeslat 4 záznamy")]
	[InlineData(5, "Odeslat 5 záznamů")]
	[InlineData(0, "Odeslat 0 záznamů")]
	[InlineData(22, "Odeslat 22 záznamů")]
	public void FormatCount_PicksTheCzechFormOfTheCount(int count, string expected)
	{
		DisplayText.FormatCount(Czech, "SubmitEntryCount", count).Should().Be(expected);
	}

	[Theory]
	[InlineData(1, "Submit 1 worklog")]
	[InlineData(3, "Submit 3 worklogs")]
	[InlineData(8, "Submit 8 worklogs")]
	public void FormatCount_InEnglish_RepeatsThePluralForFewAndMany(int count, string expected)
	{
		DisplayText.FormatCount(English, "SubmitWorklogCount", count).Should().Be(expected);
	}

	[Fact]
	public void FormatCount_PassesTheOtherArgumentsAfterTheCount()
	{
		DisplayText.FormatCount(Czech, "MissingTicketReason", 1, "Tempo").Should().Be("Tempo ho nepřijme, proto není vybraný.");
	}

	[Theory]
	[InlineData(2, true)]
	[InlineData(3, true)]
	[InlineData(4, true)]
	[InlineData(6, true)]
	[InlineData(7, true)]
	[InlineData(12, true)]
	[InlineData(17, true)]
	[InlineData(23, true)]
	[InlineData(100, true)]
	[InlineData(150, true)]
	[InlineData(200, true)]
	[InlineData(2000, true)]
	[InlineData(0, false)]
	[InlineData(1, false)]
	[InlineData(5, false)]
	[InlineData(8, false)]
	[InlineData(11, false)]
	[InlineData(15, false)]
	[InlineData(19, false)]
	[InlineData(51, false)]
	[InlineData(90, false)]
	[InlineData(500, false)]
	[InlineData(1000, false)]
	[InlineData(5000, false)]
	public void TakesZe_FollowsHowTheNumberIsReadAloud(int number, bool expected)
	{
		DisplayText.TakesZe(number).Should().Be(expected);
	}

	[Fact]
	public void TakesZe_RejectsANegativeNumber()
	{
		var act = () => DisplayText.TakesZe(-1);

		act.Should().Throw<ArgumentOutOfRangeException>();
	}

	[Theory]
	[InlineData("středa 9. prosince", "Středa 9. prosince")]
	[InlineData("Monday", "Monday")]
	[InlineData("", "")]
	public void Capitalize_UpperCasesTheFirstLetter(string text, string expected)
	{
		DisplayText.Capitalize(text, CultureInfo.GetCultureInfo("cs")).Should().Be(expected);
	}
}
