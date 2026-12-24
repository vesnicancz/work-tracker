using FluentAssertions;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class PomodoroCyclePreviewTests
{
	[Fact]
	public void Build_AlternatesWorkAndShortBreaks_AndEndsWithTheLongBreak()
	{
		var cycle = PomodoroCyclePreview.Build(25, 5, 15, 4);

		cycle.Segments.Should().Equal(
			new PomodoroCycleSegment(PomodoroPhase.Work, 25),
			new PomodoroCycleSegment(PomodoroPhase.ShortBreak, 5),
			new PomodoroCycleSegment(PomodoroPhase.Work, 25),
			new PomodoroCycleSegment(PomodoroPhase.ShortBreak, 5),
			new PomodoroCycleSegment(PomodoroPhase.Work, 25),
			new PomodoroCycleSegment(PomodoroPhase.ShortBreak, 5),
			new PomodoroCycleSegment(PomodoroPhase.Work, 25),
			new PomodoroCycleSegment(PomodoroPhase.LongBreak, 15));
	}

	[Theory]
	[InlineData(25, 5, 15, 4, 130)]
	[InlineData(50, 10, 30, 2, 140)]
	[InlineData(1, 1, 1, 1, 2)]
	[InlineData(999, 999, 999, 99, 999 * 99 + 999 * 98 + 999)]
	public void Total_IsTheSumOfThePhases(int work, int shortBreak, int longBreak, int pomodoros, int expectedMinutes)
	{
		var cycle = PomodoroCyclePreview.Build(work, shortBreak, longBreak, pomodoros);

		cycle.Total.Should().Be(TimeSpan.FromMinutes(expectedMinutes));
		cycle.Segments.Sum(segment => segment.Minutes).Should().Be(expectedMinutes);
	}

	[Theory]
	[InlineData(1)]
	[InlineData(2)]
	[InlineData(6)]
	public void Build_HasAWorkPhasePerPomodoro_AndOneLongBreak(int pomodoros)
	{
		var cycle = PomodoroCyclePreview.Build(25, 5, 15, pomodoros);

		cycle.Segments.Should().HaveCount(2 * pomodoros);
		cycle.Segments.Count(segment => segment.Phase == PomodoroPhase.Work).Should().Be(pomodoros);
		cycle.Segments.Count(segment => segment.Phase == PomodoroPhase.ShortBreak).Should().Be(pomodoros - 1);
		cycle.Segments.Should().ContainSingle(segment => segment.Phase == PomodoroPhase.LongBreak)
			.Which.Should().Be(cycle.Segments[^1]);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-3)]
	public void Build_WithFewerThanOnePomodoro_TakesTheLongBreakAfterTheFirst(int pomodoros)
	{
		// PomodoroCycle does the same: its count of finished pomodoros is at once past the limit
		var cycle = PomodoroCyclePreview.Build(25, 5, 15, pomodoros);

		cycle.Segments.Should().Equal(
			new PomodoroCycleSegment(PomodoroPhase.Work, 25),
			new PomodoroCycleSegment(PomodoroPhase.LongBreak, 15));
	}
}
