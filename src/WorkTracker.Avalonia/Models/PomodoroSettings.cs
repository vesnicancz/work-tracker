namespace WorkTracker.Avalonia.Models;

public class PomodoroSettings
{
	/// <summary>
	/// A phase is at least a minute long.
	/// </summary>
	public const int MinMinutes = 1;
	public const int MaxMinutes = 999;
	public const int MinPomodoros = 1;
	public const int MaxPomodoros = 99;

	public bool Enabled { get; set; }
	public int WorkMinutes { get; set; } = 25;
	public int ShortBreakMinutes { get; set; } = 5;
	public int LongBreakMinutes { get; set; } = 15;
	public int PomodorosBeforeLongBreak { get; set; } = 4;
	public bool AutoStartWorkTracking { get; set; }
	public bool AutoStopWorkTracking { get; set; }

	/// <summary>
	/// Whether to tell the user when work or a break begins.
	/// </summary>
	public bool ShowPhaseNotifications { get; set; } = true;

	/// <summary>
	/// Moves the intervals of a stored file into the limits, for a file written before they existed or edited by hand.
	/// </summary>
	public void Normalize()
	{
		WorkMinutes = Math.Clamp(WorkMinutes, MinMinutes, MaxMinutes);
		ShortBreakMinutes = Math.Clamp(ShortBreakMinutes, MinMinutes, MaxMinutes);
		LongBreakMinutes = Math.Clamp(LongBreakMinutes, MinMinutes, MaxMinutes);
		PomodorosBeforeLongBreak = Math.Clamp(PomodorosBeforeLongBreak, MinPomodoros, MaxPomodoros);
	}
}
