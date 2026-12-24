using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Helpers;

/// <summary>
/// One phase of a Pomodoro cycle as the preview draws it.
/// </summary>
public readonly record struct PomodoroCycleSegment(PomodoroPhase Phase, int Minutes);

/// <summary>
/// One cycle of the Pomodoro as <see cref="PomodoroCycle"/> runs it: work and a short break in turn,
/// and after the last pomodoro the long break instead of the short one.
/// </summary>
public sealed record PomodoroCyclePreview(IReadOnlyList<PomodoroCycleSegment> Segments)
{
	public TimeSpan Total { get; } = TimeSpan.FromMinutes(Segments.Sum(segment => segment.Minutes));

	public static PomodoroCyclePreview Build(int workMinutes, int shortBreakMinutes, int longBreakMinutes, int pomodorosBeforeLongBreak)
	{
		// Like PomodoroCycle, which takes the long break after the first pomodoro when the count is under one
		var pomodoros = Math.Max(1, pomodorosBeforeLongBreak);
		var segments = new List<PomodoroCycleSegment>();
		for (var pomodoro = 1; pomodoro <= pomodoros; pomodoro++)
		{
			segments.Add(new PomodoroCycleSegment(PomodoroPhase.Work, workMinutes));
			segments.Add(pomodoro < pomodoros
				? new PomodoroCycleSegment(PomodoroPhase.ShortBreak, shortBreakMinutes)
				: new PomodoroCycleSegment(PomodoroPhase.LongBreak, longBreakMinutes));
		}

		return new PomodoroCyclePreview(segments);
	}
}
