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
		var overview = DayOverview.Build([], Day, At(12), TimelineRange.Default, null);

		overview.Hours.Should().HaveCount(11);
		overview.Hours[0].Should().Be(new DayOverviewHour(8, 0));
		overview.Hours[^1].Should().Be(new DayOverviewHour(18, 1));
		overview.Hours[5].Position.Should().BeApproximately(0.5, 1e-9);
		overview.NowPosition.Should().BeApproximately(0.4, 1e-9);
	}

	[Fact]
	public void Build_CustomRange_SpansThatRange()
	{
		var overview = DayOverview.Build([Entry("PROJ-1", At(7), At(8))], Day, At(9), new TimelineRange(6, 15), null);

		overview.Hours.Select(h => h.Hour).Should().Equal(Enumerable.Range(6, 10));
		overview.Segments.Single().Should().Be(new DayOverviewSegment(1.0 / 9, 1.0 / 9, 0, false, false));
		overview.NowPosition.Should().BeApproximately(3.0 / 9, 1e-9);
	}

	[Fact]
	public void Build_CustomRange_StillWidensToHoldTheEntries()
	{
		var overview = DayOverview.Build([Entry("A-1", At(5, 30), At(6, 30)), Entry("A-2", At(15, 10), At(16))], Day, At(20), new TimelineRange(6, 15), null);

		overview.Hours.First().Hour.Should().Be(5);
		overview.Hours.Last().Hour.Should().Be(16);
	}

	[Fact]
	public void Build_WholeDayRange_CoversMidnightToMidnight()
	{
		var overview = DayOverview.Build([], Day, At(12), new TimelineRange(0, 24), null);

		overview.Hours.Should().HaveCount(25);
		overview.NowPosition.Should().BeApproximately(0.5, 1e-9);
	}

	[Fact]
	public void Build_EntryWithinDefaultAxis_KeepsAxisAndPlacesSegment()
	{
		var overview = DayOverview.Build([Entry("PROJ-1", At(9), At(10, 30))], Day, At(20), TimelineRange.Default, null);

		overview.Hours.Select(h => h.Hour).Should().Equal(Enumerable.Range(8, 11));
		overview.Total.Should().Be(TimeSpan.FromMinutes(90));
		overview.Segments.Should().ContainSingle().Which.Should().Be(new DayOverviewSegment(0.1, 0.15, 0, false, false));
	}

	[Fact]
	public void Build_EarlyStart_WidensAxisToWholeHour()
	{
		var overview = DayOverview.Build([Entry("A-1", At(6, 30), At(9))], Day, At(20), TimelineRange.Default, null);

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
		var overview = DayOverview.Build([Entry("A-1", At(17), At(19, 10))], Day, At(21), TimelineRange.Default, null);

		overview.Hours.Last().Should().Be(new DayOverviewHour(20, 1));
		overview.Hours.First().Hour.Should().Be(8);
		overview.Segments.Single().Length.Should().BeApproximately(130.0 / 720, 1e-9);
	}

	[Fact]
	public void Build_EntryCrossingMidnight_IsClippedAtEndOfDay()
	{
		var overview = DayOverview.Build([Entry("A-1", At(22), Day.AddDays(1).AddHours(2))], Day, At(12), TimelineRange.Default, null);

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
		var overview = DayOverview.Build([Entry("A-1", Day.AddHours(-1), At(2))], Day, At(12), TimelineRange.Default, null);

		overview.Hours.First().Should().Be(new DayOverviewHour(0, 0));
		overview.Segments.Single().Start.Should().Be(0);
	}

	[Fact]
	public void Build_RunningEntry_EndsAtNowAndIsMarkedRunning()
	{
		var overview = DayOverview.Build([Running("A-1", At(9))], Day, At(11), TimelineRange.Default, null);

		overview.Total.Should().Be(TimeSpan.FromHours(2));
		overview.Segments.Single().IsRunning.Should().BeTrue();
		overview.Segments.Single().Length.Should().BeApproximately(0.2, 1e-9);
		overview.NowPosition.Should().BeApproximately(0.3, 1e-9);
	}

	[Fact]
	public void Build_RunningEntryStartedAfterNow_CountsNothing()
	{
		var overview = DayOverview.Build([Running("A-1", At(11))], Day, At(10), TimelineRange.Default, null);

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
			TimelineRange.Default, null);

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
			TimelineRange.Default, null);

		overview.Categories.Select(c => c.Project).Should().Equal("ABC", "ZED");
		overview.Categories.Select(c => c.Index).Should().Equal(0, 1);
	}

	[Fact]
	public void Build_TicketWithoutProjectPrefix_GoesToNoTicketCategory()
	{
		var overview = DayOverview.Build([Entry("nodash", At(9), At(10))], Day, At(20), TimelineRange.Default, null);

		overview.Categories.Should().ContainSingle().Which.Index.Should().Be(-1);
	}

	[Fact]
	public void Build_NowOnAnotherDay_HasNoNowPosition()
	{
		DayOverview.Build([], Day, Day.AddDays(1).AddHours(12), TimelineRange.Default, null).NowPosition.Should().BeNull();
		DayOverview.Build([], Day, Day.AddDays(-1).AddHours(12), TimelineRange.Default, null).NowPosition.Should().BeNull();
	}

	[Fact]
	public void Build_NowOutsideTheAxis_HasNoNowPosition()
	{
		DayOverview.Build([], Day, At(7), TimelineRange.Default, null).NowPosition.Should().BeNull();
		DayOverview.Build([], Day, At(19), TimelineRange.Default, null).NowPosition.Should().BeNull();
	}

	[Fact]
	public void Build_WithoutTarget_HasNoGoal()
	{
		DayOverview.Build([Entry("A-1", At(9), At(17))], Day, At(20), TimelineRange.Default, null).Goal.Should().BeNull();
	}

	[Fact]
	public void Build_DayWithoutEntries_HasNoGoal()
	{
		DayOverview.Build([], Day, At(12), TimelineRange.Default, TimeSpan.FromHours(8)).Goal.Should().BeNull();
		DayOverview.Build([], Day, Day.AddDays(3), TimelineRange.Default, TimeSpan.FromHours(8)).Goal.Should().BeNull();
	}

	[Fact]
	public void Build_DayStillToCome_HasNoGoal()
	{
		var overview = DayOverview.Build([Entry("A-1", At(9), At(10))], Day, Day.AddDays(-1).AddHours(12), TimelineRange.Default, TimeSpan.FromHours(8));

		overview.Goal.Should().BeNull();
	}

	[Fact]
	public void Build_TargetNotReached_HasWhatIsLeftAndNoMoment()
	{
		var overview = DayOverview.Build([Entry("A-1", At(9), At(12)), Entry(null, At(13), At(16))], Day, Day.AddDays(1).AddHours(9), TimelineRange.Default, TimeSpan.FromHours(8));

		var goal = overview.Goal!;
		goal.Worked.Should().Be(TimeSpan.FromHours(6));
		goal.IsReached.Should().BeFalse();
		goal.Remaining.Should().Be(TimeSpan.FromHours(2));
		goal.Overtime.Should().Be(TimeSpan.Zero);
		goal.Progress.Should().BeApproximately(0.75, 1e-9);
		goal.ReachedAt.Should().BeNull();
		goal.IsEstimate.Should().BeFalse();
		goal.Position.Should().BeNull();
		overview.Segments.Should().NotContain(s => s.IsOvertime);
	}

	[Fact]
	public void Build_TargetNotReachedToday_WithNothingRunning_HasNoEstimate()
	{
		var goal = DayOverview.Build([Entry("A-1", At(9), At(12))], Day, At(14), TimelineRange.Default, TimeSpan.FromHours(8)).Goal!;

		goal.ReachedAt.Should().BeNull();
		goal.Position.Should().BeNull();
	}

	[Fact]
	public void Build_MeetingUnderWayBeforeTheTarget_RunsAndEstimatesWhenTheTargetIsReached()
	{
		var overview = DayOverview.Build(
			[Entry("A-1", At(9), At(13)), Entry("B-1", At(14), At(15))], Day, At(14, 30), TimelineRange.Default, TimeSpan.FromHours(8));

		var goal = overview.Goal!;
		goal.IsEstimate.Should().BeTrue();
		goal.ReachedAt.Should().Be(At(18));
		goal.Position.Should().NotBeNull();
		overview.Segments.Select(s => s.IsRunning).Should().Equal([false, true], "the meeting under way runs, all of it");
	}

	[Fact]
	public void Build_TargetReachedExactly_HasNoOvertime()
	{
		var overview = DayOverview.Build([Entry("A-1", At(9), At(13)), Entry("B-1", At(13), At(17))], Day, At(20), TimelineRange.Default, TimeSpan.FromHours(8));

		var goal = overview.Goal!;
		goal.IsReached.Should().BeTrue();
		goal.Overtime.Should().Be(TimeSpan.Zero);
		goal.Remaining.Should().Be(TimeSpan.Zero);
		goal.Progress.Should().Be(1);
		goal.ReachedAt.Should().Be(At(17));
		goal.Position.Should().BeApproximately(0.9, 1e-9);
		overview.Segments.Should().HaveCount(2).And.NotContain(s => s.IsOvertime);
	}

	[Fact]
	public void Build_Overtime_SplitsTheEntryThatCrossesTheTarget()
	{
		var overview = DayOverview.Build([Entry("A-1", At(8), At(12)), Entry("A-2", At(13), At(18, 30))], Day, At(20), TimelineRange.Default, TimeSpan.FromHours(8));

		var goal = overview.Goal!;
		goal.ReachedAt.Should().Be(At(17));
		goal.Overtime.Should().Be(TimeSpan.FromMinutes(90));
		overview.Hours.Last().Hour.Should().Be(19);
		overview.Segments.Should().Equal(
			new DayOverviewSegment(0, 4.0 / 11, 0, false, false),
			new DayOverviewSegment(5.0 / 11, 4.0 / 11, 0, false, false),
			new DayOverviewSegment(9.0 / 11, 1.5 / 11, 0, false, true));
		goal.Position.Should().BeApproximately(9.0 / 11, 1e-9);
	}

	[Fact]
	public void Build_RunningEntryPastTheTarget_TurnsOvertimeWhereItReachedIt()
	{
		var overview = DayOverview.Build(
			[Entry(null, At(8, 30), At(9)), Entry("DEMO-142", At(9), At(12)), Entry("CORE-91", At(13), At(16, 30)), Running("DEMO-148", At(16, 30))],
			Day,
			At(17, 55),
			TimelineRange.Default,
			TimeSpan.FromHours(8));

		var goal = overview.Goal!;
		goal.IsReached.Should().BeTrue();
		goal.ReachedAt.Should().Be(At(17, 30));
		goal.Overtime.Should().Be(TimeSpan.FromMinutes(25));
		goal.Position.Should().BeApproximately(0.95, 1e-9);
		var running = overview.Segments.Where(s => s.IsRunning).ToList();
		running.Should().HaveCount(2);
		running[0].IsOvertime.Should().BeFalse();
		(running[0].Start + running[0].Length).Should().BeApproximately(0.95, 1e-9);
		running[1].IsOvertime.Should().BeTrue();
		running[1].Length.Should().BeApproximately(25.0 / 600, 1e-9);
	}

	[Fact]
	public void Build_RunningEntryBeforeTheTarget_EstimatesWhenItIsReached()
	{
		var overview = DayOverview.Build(
			[Entry(null, At(8, 30), At(9)), Entry("DEMO-142", At(9), At(12)), Entry("CORE-91", At(13), At(16, 30)), Running("DEMO-148", At(16, 30))],
			Day,
			At(17, 12).AddSeconds(18),
			TimelineRange.Default,
			TimeSpan.FromHours(8));

		var goal = overview.Goal!;
		goal.IsReached.Should().BeFalse();
		goal.IsEstimate.Should().BeTrue();
		goal.Remaining.Should().Be(TimeSpan.FromMinutes(17) + TimeSpan.FromSeconds(42));
		goal.ReachedAt.Should().Be(At(17, 30));
		goal.Position.Should().BeApproximately(0.95, 1e-9);
		overview.Segments.Should().NotContain(s => s.IsOvertime);
	}

	[Fact]
	public void Build_EstimateOnTheNextDay_HasNoMoment()
	{
		var overview = DayOverview.Build([Running("A-1", At(22))], Day, At(23), TimelineRange.Default, TimeSpan.FromHours(8));

		var goal = overview.Goal!;
		goal.ReachedAt.Should().BeNull();
		goal.IsEstimate.Should().BeFalse();
		goal.Position.Should().BeNull();
		goal.Remaining.Should().Be(TimeSpan.FromHours(7));
		overview.Hours.Last().Hour.Should().Be(23);
	}

	[Fact]
	public void Build_HalfHourTarget_IsReachedHalfAnHourIn()
	{
		var overview = DayOverview.Build([Entry("A-1", At(9), At(10))], Day, At(20), TimelineRange.Default, TimeSpan.FromHours(0.5));

		var goal = overview.Goal!;
		goal.ReachedAt.Should().Be(At(9, 30));
		goal.Overtime.Should().Be(TimeSpan.FromMinutes(30));
		overview.Segments.Select(s => s.IsOvertime).Should().Equal(false, true);
	}

	[Fact]
	public void Build_WholeDayTarget_IsNotReachedByAWorkingDay()
	{
		var overview = DayOverview.Build([Running("A-1", At(8))], Day, At(17), TimelineRange.Default, TimeSpan.FromHours(24));

		var goal = overview.Goal!;
		goal.Remaining.Should().Be(TimeSpan.FromHours(15));
		goal.Progress.Should().BeApproximately(9.0 / 24, 1e-9);
		goal.ReachedAt.Should().BeNull("now plus what is left falls on the next day");
	}

	[Fact]
	public void Build_EntryCrossingMidnight_ReachesTheTargetWithinTheDay()
	{
		var overview = DayOverview.Build([Entry("A-1", At(20), Day.AddDays(1).AddHours(2))], Day, Day.AddDays(1).AddHours(9), TimelineRange.Default, TimeSpan.FromHours(3));

		var goal = overview.Goal!;
		goal.Worked.Should().Be(TimeSpan.FromHours(6));
		goal.ReachedAt.Should().Be(At(23));
		goal.Overtime.Should().Be(TimeSpan.FromHours(3));
		overview.Segments.Select(s => s.IsOvertime).Should().Equal(false, true);
	}

	[Fact]
	public void Build_TargetReachedOnlyPastMidnight_CountsAsReachedAtTheEndOfTheDay()
	{
		var overview = DayOverview.Build([Entry("A-1", At(20), Day.AddDays(1).AddHours(2))], Day, Day.AddDays(1).AddHours(9), TimelineRange.Default, TimeSpan.FromHours(5));

		var goal = overview.Goal!;
		goal.IsReached.Should().BeTrue();
		goal.ReachedAt.Should().Be(Day.AddDays(1));
		goal.Overtime.Should().Be(TimeSpan.FromHours(1));
		goal.Position.Should().BeApproximately(1, 1e-9);
		overview.Segments.Should().ContainSingle().Which.IsOvertime.Should().BeFalse();
	}

	[Fact]
	public void Build_OverlappingEntries_CountTwiceAsInTheTotal()
	{
		var overview = DayOverview.Build([Entry("A-1", At(9), At(13)), Entry("B-1", At(10), At(11))], Day, At(20), TimelineRange.Default, TimeSpan.FromHours(4));

		var goal = overview.Goal!;
		goal.Worked.Should().Be(overview.Total).And.Be(TimeSpan.FromHours(5));
		goal.ReachedAt.Should().Be(At(12));
		goal.Overtime.Should().Be(TimeSpan.FromHours(1));
	}

	[Fact]
	public void Build_EntryAheadOfNow_DoesNotCountForTheTargetYet()
	{
		var overview = DayOverview.Build([Running("A-1", At(8)), Entry("B-1", At(15), At(16))], Day, At(10), TimelineRange.Default, TimeSpan.FromHours(8));

		overview.Total.Should().Be(TimeSpan.FromHours(3));
		var goal = overview.Goal!;
		goal.Worked.Should().Be(TimeSpan.FromHours(2));
		goal.Remaining.Should().Be(TimeSpan.FromHours(6));
		goal.ReachedAt.Should().Be(At(16));
		goal.IsEstimate.Should().BeTrue();
	}

	[Fact]
	public void Build_EntryAheadOfNow_ReachesTheTargetOnlyWhenItsTimeComes()
	{
		DayOverview Overview(DateTime now) =>
			DayOverview.Build([Running("A-1", At(8)), Entry("B-1", At(15), At(16))], Day, now, TimelineRange.Default, TimeSpan.FromHours(8));

		var atThree = Overview(At(15)).Goal!;
		atThree.IsReached.Should().BeFalse();
		atThree.Remaining.Should().Be(TimeSpan.FromHours(1));

		var justBefore = Overview(At(15, 30).AddSeconds(-1)).Goal!;
		justBefore.IsReached.Should().BeFalse();
		justBefore.Remaining.Should().Be(TimeSpan.FromSeconds(2));

		var reached = Overview(At(15, 30));
		reached.Goal!.IsReached.Should().BeTrue();
		reached.Goal.ReachedAt.Should().Be(At(15, 30));
		reached.Goal.Overtime.Should().Be(TimeSpan.Zero);
		reached.Segments.Should().NotContain(s => s.IsOvertime);

		var later = Overview(At(15, 45)).Goal!;
		later.ReachedAt.Should().Be(At(15, 30), "the moment it was reached stays put");
		later.Overtime.Should().Be(TimeSpan.FromMinutes(30));
	}

	[Fact]
	public void Build_EntryAheadOfNow_IsNotOvertimeBeforeItsTimeComes()
	{
		var overview = DayOverview.Build([Entry("A-1", At(8), At(16)), Running("A-2", At(16)), Entry("B-1", At(17), At(18))], Day, At(16, 30), TimelineRange.Default, TimeSpan.FromHours(8));

		var goal = overview.Goal!;
		goal.ReachedAt.Should().Be(At(16));
		goal.Overtime.Should().Be(TimeSpan.FromMinutes(30));
		overview.Segments.Single(s => s.CategoryIndex == 1).IsOvertime.Should().BeFalse();
	}

	[Fact]
	public void Build_PreviousDayWithEntryStillRunning_IsOpenWithoutAnEstimate()
	{
		var overview = DayOverview.Build([Running("A-1", At(22))], Day, Day.AddDays(1).AddHours(1), TimelineRange.Default, TimeSpan.FromHours(8));

		var goal = overview.Goal!;
		goal.IsOpen.Should().BeTrue();
		goal.IsReached.Should().BeFalse();
		goal.ReachedAt.Should().BeNull();
		goal.Remaining.Should().Be(TimeSpan.FromHours(5));
	}

	[Fact]
	public void Build_PastDayWithNothingRunning_IsNotOpen()
	{
		var goal = DayOverview.Build([Entry("A-1", At(9), At(12))], Day, Day.AddDays(1).AddHours(1), TimelineRange.Default, TimeSpan.FromHours(8)).Goal!;

		goal.IsOpen.Should().BeFalse();
	}

	[Fact]
	public void Build_GoalOnACustomRange_IsPlacedOnThatAxis()
	{
		var overview = DayOverview.Build([Entry("A-1", At(9), At(13))], Day, At(14), new TimelineRange(6, 15), TimeSpan.FromHours(2));

		overview.Goal!.Position.Should().BeApproximately(5.0 / 9, 1e-9);
		overview.Hours.Select(h => h.Hour).Should().Equal(Enumerable.Range(6, 10));
	}

	[Fact]
	public void Build_EstimateOutsideTheRange_WidensTheAxis()
	{
		var overview = DayOverview.Build([Entry("A-1", At(9), At(13)), Running("A-2", At(13))], Day, At(14), new TimelineRange(6, 15), TimeSpan.FromHours(8));

		overview.Goal!.ReachedAt.Should().Be(At(17));
		overview.Hours.Select(h => h.Hour).Should().Equal(Enumerable.Range(6, 12));
		overview.Goal.Position.Should().BeApproximately(1, 1e-9);
		overview.NowPosition.Should().BeApproximately(8.0 / 11, 1e-9);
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
