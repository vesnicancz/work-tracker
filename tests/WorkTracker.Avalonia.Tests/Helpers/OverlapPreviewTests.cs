using FluentAssertions;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Domain.Services;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class OverlapPreviewTests
{
	private static readonly DateTime Day = new(2025, 1, 1);

	private static DateTime At(double hours) => Day.AddHours(hours);

	private static OverlapAdjustment Adjustment(OverlapAdjustmentKind kind, double start, double? end, double? newStart, double? newEnd) =>
		new(1, "OLD-1", null, kind, At(start), end is { } e ? At(e) : null, newStart is { } s ? At(s) : null, newEnd is { } n ? At(n) : null);

	private static OverlapPreview Build(OverlapNewEntry entry, params OverlapAdjustment[] adjustments) =>
		OverlapPreview.Build(entry, new OverlapResolutionPlan { Adjustments = adjustments }, _ => 2, At(16));

	[Fact]
	public void Axis_RunsInWholeHours_FromTheEarliestStartToTheLatestEnd()
	{
		var preview = Build(new OverlapNewEntry("NEW-1", null, At(10.5), At(11.5)),
			Adjustment(OverlapAdjustmentKind.TrimEnd, 9.25, 11, null, 10.5));

		preview.Hours.Select(hour => hour.Hour).Should().Equal(9, 10, 11, 12);
		preview.Hours[0].Position.Should().Be(0);
		preview.Hours[^1].Position.Should().Be(1);
	}

	[Fact]
	public void TrimEnd_KeepsTheStart_AndEndsWhereTheNewEntryBegins()
	{
		var preview = Build(new OverlapNewEntry("NEW-1", null, At(10), At(12)),
			Adjustment(OverlapAdjustmentKind.TrimEnd, 9, 11, null, 10));

		preview.Before.Should().HaveCount(2);
		preview.Before[0].Should().Be(new OverlapBar(0, 2 / 3.0, 2, "OLD-1", OverlapBarKind.Entry));
		preview.Before[1].Kind.Should().Be(OverlapBarKind.NewOutline);
		preview.After[0].Should().Be(new OverlapBar(0, 1 / 3.0, 2, "OLD-1", OverlapBarKind.Entry));
		preview.After[1].Should().Be(new OverlapBar(1 / 3.0, 2 / 3.0, 2, "NEW-1", OverlapBarKind.New));
	}

	[Fact]
	public void TrimStart_KeepsTheEnd_AndStartsWhereTheNewEntryEnds()
	{
		var preview = Build(new OverlapNewEntry("NEW-1", null, At(9), At(10)),
			Adjustment(OverlapAdjustmentKind.TrimStart, 9.5, 11, 10, null));

		preview.After[0].Start.Should().Be(0.5);
		preview.After[0].Length.Should().Be(0.5);
	}

	[Fact]
	public void Delete_LeavesOnlyTheNewEntryAfterTheSave()
	{
		var preview = Build(new OverlapNewEntry("NEW-1", null, At(9), At(11)),
			Adjustment(OverlapAdjustmentKind.Delete, 9.5, 10.5, null, null));

		preview.Before.Should().HaveCount(2);
		preview.After.Should().ContainSingle().Which.Kind.Should().Be(OverlapBarKind.New);
	}

	[Fact]
	public void Split_LeavesBothHalvesAroundTheNewEntry()
	{
		var preview = Build(new OverlapNewEntry("NEW-1", null, At(10), At(11)),
			Adjustment(OverlapAdjustmentKind.Split, 9, 12, 11, 10));

		preview.After.Where(bar => bar.Kind == OverlapBarKind.Entry)
			.Select(bar => (bar.Start, bar.Length))
			.Should().Equal((0, 1 / 3.0), (2 / 3.0, 1 / 3.0));
	}

	[Fact]
	public void RunningEntry_EndsNow()
	{
		var preview = Build(new OverlapNewEntry("NEW-1", null, At(14), At(15)),
			Adjustment(OverlapAdjustmentKind.TrimEnd, 13, null, null, 14));

		preview.Hours.Select(hour => hour.Hour).Should().Equal(13, 14, 15, 16);
		preview.Before[0].Length.Should().Be(1);
	}

	[Fact]
	public void EntryWithoutTicket_IsLabelledWithItsDescription()
	{
		var preview = Build(new OverlapNewEntry(null, "Meeting", At(10), At(11)),
			Adjustment(OverlapAdjustmentKind.Delete, 10, 11, null, null));

		preview.After.Single().Label.Should().Be("Meeting");
	}
}
