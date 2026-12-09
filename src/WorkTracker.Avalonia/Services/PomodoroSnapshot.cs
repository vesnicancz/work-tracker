namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Immutable snapshot of Pomodoro timer state. Avoids multiple lock acquisitions
/// when reading several properties at once.
/// </summary>
public sealed record PomodoroSnapshot(
	PomodoroPhase CurrentPhase,
	TimeSpan TimeRemaining,
	TimeSpan PhaseDuration,
	int CompletedPomodoros,
	int PomodorosBeforeLongBreak,
	bool IsRunning);
