using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Domain.Services;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class OverlapResolutionViewModelTests
{
	private static readonly DateTime Day = new(2025, 1, 1);

	private readonly Mock<ILocalizationService> _localization = new();

	public OverlapResolutionViewModelTests()
	{
		_localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
		_localization.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
			.Returns((string key, object[] args) => $"{key}({string.Join("|", args)})");
	}

	private OverlapResolutionViewModel Create(OverlapNewEntry entry, params OverlapAdjustment[] adjustments) =>
		new(entry, new OverlapResolutionPlan { Adjustments = adjustments }, ticket => ticket == "OLD-1" ? 0 : 3, Day.AddHours(16), _localization.Object);

	private static OverlapAdjustment Adjustment(OverlapAdjustmentKind kind, string? ticket = "OLD-1", string? description = "Review") =>
		new(7, ticket, description, kind, Day.AddHours(9), Day.AddHours(12), Day.AddHours(11), Day.AddHours(10));

	[Fact]
	public void Intro_NamesTheRangeOfTheNewEntry_AndHowManyEntriesItReachesInto()
	{
		var one = Create(new OverlapNewEntry("NEW-1", null, Day.AddHours(10), Day.AddHours(11)), Adjustment(OverlapAdjustmentKind.Delete));
		var two = Create(new OverlapNewEntry("NEW-1", null, Day.AddHours(10), null),
			Adjustment(OverlapAdjustmentKind.Delete), Adjustment(OverlapAdjustmentKind.Delete));

		one.NewEntryLabel.Should().Be("NEW-1");
		one.NewEntryIsTicket.Should().BeTrue();
		one.IntroText.Should().Be(" OverlapIntroOne(10:00–11:00)");
		two.IntroText.Should().Be(" OverlapIntroMany(10:00–OverlapRunning|2)");
	}

	[Fact]
	public void NewEntryWithoutTicket_IsNamedByItsDescription()
	{
		var viewModel = Create(new OverlapNewEntry(" ", "Meeting", Day.AddHours(10), Day.AddHours(11)), Adjustment(OverlapAdjustmentKind.Delete));

		viewModel.NewEntryLabel.Should().Be("Meeting");
		viewModel.NewEntryIsTicket.Should().BeFalse();
	}

	[Theory]
	[InlineData(OverlapAdjustmentKind.TrimEnd, "trim", "OverlapTrimEnd(12:00)", "10:00", "OverlapVerbTrimEnd")]
	[InlineData(OverlapAdjustmentKind.TrimStart, "shift", "OverlapTrimStart(9:00)", "11:00", "OverlapVerbTrimStart")]
	[InlineData(OverlapAdjustmentKind.Delete, "delete", "OverlapDelete(9:00–12:00)", null, "OverlapVerbDelete")]
	[InlineData(OverlapAdjustmentKind.Split, "split", "OverlapSplit(9:00–10:00|11:00–12:00)", null, "OverlapVerbSplit")]
	public void Row_DescribesTheChange(OverlapAdjustmentKind kind, string symbol, string detail, string? emphasis, string verb)
	{
		var row = Create(new OverlapNewEntry("NEW-1", null, Day.AddHours(10), Day.AddHours(11)), Adjustment(kind)).Rows.Single();

		row.Symbol.Should().Be(symbol);
		row.Detail.Should().Be(detail);
		row.DetailEmphasis.Should().Be(emphasis);
		row.Verb.Should().Be(verb);
		row.CategoryIndex.Should().Be(0);
	}

	[Fact]
	public void Row_SeparatesTheDescriptionFromTheTicket_OnlyWhenBothAreThere()
	{
		var entry = new OverlapNewEntry("NEW-1", null, Day.AddHours(10), Day.AddHours(11));

		Create(entry, Adjustment(OverlapAdjustmentKind.Delete)).Rows.Single().DescriptionText.Should().Be(" Review");
		Create(entry, Adjustment(OverlapAdjustmentKind.Delete, ticket: null)).Rows.Single().DescriptionText.Should().Be("Review");
		Create(entry, Adjustment(OverlapAdjustmentKind.Delete, description: null)).Rows.Single().DescriptionText.Should().BeNull();
	}

	[Fact]
	public void Confirm_AndCancel_CloseWithTheirAnswer()
	{
		var viewModel = Create(new OverlapNewEntry("NEW-1", null, Day.AddHours(10), Day.AddHours(11)), Adjustment(OverlapAdjustmentKind.Delete));
		var closed = 0;
		viewModel.CloseAction = () => closed++;

		viewModel.ConfirmCommand.Execute(null);
		viewModel.DialogResult.Should().BeTrue();
		viewModel.CancelCommand.Execute(null);
		viewModel.DialogResult.Should().BeFalse();
		closed.Should().Be(2);
	}
}
