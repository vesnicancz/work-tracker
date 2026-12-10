using FluentAssertions;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Domain.Entities;
using WorkTracker.Tests.Common.Builders;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class DayOverviewTests
{
	private static readonly DateTime Day = new(2026, 12, 9);

	private static DateTime At(int hour, int minute = 0) => Day.AddHours(hour).AddMinutes(minute);

	private static WorkEntry Entry(string? ticket, DateTime start, DateTime end) =>
		new WorkEntryBuilder().WithTicketId(ticket).WithTimes(start, end).Build();

	private static WorkEntry Running(string? ticket, DateTime start) =>
		new WorkEntryBuilder().WithTicketId(ticket).WithStartTime(start).Active().Build();

	[Fact]
	public void Empty_HasDefaultAxisAndNothingElse()
	{
		var overview = DayOverview.Empty;

		overview.Total.Should().Be(TimeSpan.Zero);
		overview.Categories.Should().BeEmpty();
		overview.Segments.Should().BeEmpty();
		overview.NowPosition.Should().BeNull();
		overview.Hours.Select(h => h.Hour).Should().Equal(Enumerable.Range(8, 11));
	}

	[Fact]
	public void Build_NoEntries_HasDefaultAxis()
	{
		var overview = DayOverview.Build([], Day, At(12), TimelineRange.Default);

		overview.Hours.Should().HaveCount(11);
		overview.Hours[0].Should().Be(new DayOverviewHour(8, 0));
		overview.Hours[^1].Should().Be(new DayOverviewHour(18, 1));
		overview.Hours[5].Position.Should().BeApproximately(0.5, 1e-9);
		overview.NowPosition.Should().BeApproximately(0.4, 1e-9);
	}

	[Fact]
	public void Build_CustomRange_SpansThatRange()
	{
		var overview = DayOverview.Build([Entry("PROJ-1", At(7), At(8))], Day, At(9), new TimelineRange(6, 15));

		overview.Hours.Select(h => h.Hour).Should().Equal(Enumerable.Range(6, 10));
		overview.Segments.Single().Should().Be(new DayOverviewSegment(1.0 / 9, 1.0 / 9, 0, false));
		overview.NowPosition.Should().BeApproximately(3.0 / 9, 1e-9);
	}

	[Fact]
	public void Build_CustomRange_StillWidensToHoldTheEntries()
	{
		var overview = DayOverview.Build([Entry("A-1", At(5, 30), At(6, 30)), Entry("A-2", At(15, 10), At(16))], Day, At(20), new TimelineRange(6, 15));

		overview.Hours.First().Hour.Should().Be(5);
		overview.Hours.Last().Hour.Should().Be(16);
	}

	[Fact]
	public void Build_WholeDayRange_CoversMidnightToMidnight()
	{
		var overview = DayOverview.Build([], Day, At(12), new TimelineRange(0, 24));

		overview.Hours.Should().HaveCount(25);
		overview.NowPosition.Should().BeApproximately(0.5, 1e-9);
	}

	[Fact]
	public void Build_EntryWithinDefaultAxis_KeepsAxisAndPlacesSegment()
	{
		var overview = DayOverview.Build([Entry("PROJ-1", At(9), At(10, 30))], Day, At(20), TimelineRange.Default);

		overview.Hours.Select(h => h.Hour).Should().Equal(Enumerable.Range(8, 11));
		overview.Total.Should().Be(TimeSpan.FromMinutes(90));
		overview.Segments.Should().ContainSingle().Which.Should().Be(new DayOverviewSegment(0.1, 0.15, 0, false));
	}

	[Fact]
	public void Build_EarlyStart_WidensAxisToWholeHour()
	{
		var overview = DayOverview.Build([Entry("A-1", At(6, 30), At(9))], Day, At(20), TimelineRange.Default);

		overview.Hours.First().Should().Be(new DayOverviewHour(6, 0));
		overview.Hours.Last().Hour.Should().Be(18);
		overview.Hours.Should().HaveCount(13);
		var segment = overview.Segments.Single();
		segment.Start.Should().BeApproximately(0.5 / 12, 1e-9);
		segment.Length.Should().BeApproximately(2.5 / 12, 1e-9);
	}

	[Fact]
	public void Build_LateEnd_WidensAxisToWholeHour()
	{
		var overview = DayOverview.Build([Entry("A-1", At(17), At(19, 10))], Day, At(21), TimelineRange.Default);

		overview.Hours.Last().Should().Be(new DayOverviewHour(20, 1));
		overview.Hours.First().Hour.Should().Be(8);
		overview.Segments.Single().Length.Should().BeApproximately(130.0 / 720, 1e-9);
	}

	[Fact]
	public void Build_EntryCrossingMidnight_IsClippedAtEndOfDay()
	{
		var overview = DayOverview.Build([Entry("A-1", At(22), Day.AddDays(1).AddHours(2))], Day, At(12), TimelineRange.Default);

		overview.Hours.Last().Should().Be(new DayOverviewHour(24, 1));
		overview.Hours.First().Hour.Should().Be(8);
		overview.Total.Should().Be(TimeSpan.FromHours(4));
		var segment = overview.Segments.Single();
		(segment.Start + segment.Length).Should().BeApproximately(1, 1e-9);
		segment.Length.Should().BeApproximately(2.0 / 16, 1e-9);
	}

	[Fact]
	public void Build_EntryStartedBeforeTheDay_IsClippedAtStartOfDay()
	{
		var overview = DayOverview.Build([Entry("A-1", Day.AddHours(-1), At(2))], Day, At(12), TimelineRange.Default);

		overview.Hours.First().Should().Be(new DayOverviewHour(0, 0));
		overview.Segments.Single().Start.Should().Be(0);
	}

	[Fact]
	public void Build_RunningEntry_EndsAtNowAndIsMarkedRunning()
	{
		var overview = DayOverview.Build([Running("A-1", At(9))], Day, At(11), TimelineRange.Default);

		overview.Total.Should().Be(TimeSpan.FromHours(2));
		overview.Segments.Single().IsRunning.Should().BeTrue();
		overview.Segments.Single().Length.Should().BeApproximately(0.2, 1e-9);
		overview.NowPosition.Should().BeApproximately(0.3, 1e-9);
	}

	[Fact]
	public void Build_RunningEntryStartedAfterNow_CountsNothing()
	{
		var overview = DayOverview.Build([Running("A-1", At(11))], Day, At(10), TimelineRange.Default);

		overview.Total.Should().Be(TimeSpan.Zero);
		overview.Segments.Should().BeEmpty();
	}

	[Fact]
	public void Build_RanksProjectsByDurationAndPutsNoTicketLast()
	{
		var overview = DayOverview.Build(
			[
				Entry(null, At(8), At(14)),
				Entry("beta-1", At(14), At(15)),
				Entry("ALPHA-7", At(15), At(18)),
				Entry("beta-2", At(9), At(10))
			],
			Day,
			At(20),
			TimelineRange.Default);

		overview.Categories.Should().Equal(
			new DayOverviewCategory("ALPHA", TimeSpan.FromHours(3), 0),
			new DayOverviewCategory("BETA", TimeSpan.FromHours(2), 1),
			new DayOverviewCategory(null, TimeSpan.FromHours(6), -1));
		overview.Total.Should().Be(TimeSpan.FromHours(11));
		overview.Segments.Select(s => s.CategoryIndex).Should().Equal(-1, 1, 1, 0);
	}

	[Fact]
	public void Build_EqualDurations_AreOrderedByName()
	{
		var overview = DayOverview.Build(
			[Entry("ZED-1", At(8), At(9)), Entry("ABC-1", At(9), At(10))],
			Day,
			At(20),
			TimelineRange.Default);

		overview.Categories.Select(c => c.Project).Should().Equal("ABC", "ZED");
		overview.Categories.Select(c => c.Index).Should().Equal(0, 1);
	}

	[Fact]
	public void Build_TicketWithoutProjectPrefix_GoesToNoTicketCategory()
	{
		var overview = DayOverview.Build([Entry("nodash", At(9), At(10))], Day, At(20), TimelineRange.Default);

		overview.Categories.Should().ContainSingle().Which.Index.Should().Be(-1);
	}

	[Fact]
	public void Build_NowOnAnotherDay_HasNoNowPosition()
	{
		DayOverview.Build([], Day, Day.AddDays(1).AddHours(12), TimelineRange.Default).NowPosition.Should().BeNull();
		DayOverview.Build([], Day, Day.AddDays(-1).AddHours(12), TimelineRange.Default).NowPosition.Should().BeNull();
	}

	[Fact]
	public void Build_NowOutsideTheAxis_HasNoNowPosition()
	{
		DayOverview.Build([], Day, At(7), TimelineRange.Default).NowPosition.Should().BeNull();
		DayOverview.Build([], Day, At(19), TimelineRange.Default).NowPosition.Should().BeNull();
	}

	[Theory]
	[InlineData("PROJ-123", "PROJ")]
	[InlineData("proj-1", "PROJ")]
	[InlineData("A1-5", "A1")]
	[InlineData("PROJ", null)]
	[InlineData("-1", null)]
	[InlineData("", null)]
	[InlineData(null, null)]
	public void ProjectOf_ReturnsUpperCasedPrefix(string? ticket, string? expected)
	{
		DayOverview.ProjectOf(ticket).Should().Be(expected);
	}
}
