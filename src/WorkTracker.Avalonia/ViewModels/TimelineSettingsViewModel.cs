using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The hour range of the day timeline in the Settings window. Picking a start at or after the end, or
/// an end at or before the start, moves the other one so that at least an hour stays between them.
/// </summary>
public class TimelineSettingsViewModel : ViewModelBase
{
	private TimelineHourOption _start;
	private TimelineHourOption _end;

	public TimelineSettingsViewModel(TimelineRange range)
	{
		StartHours = [.. Enumerable.Range(TimelineRange.FirstHour, TimelineRange.LastHour - TimelineRange.FirstHour).Select(hour => new TimelineHourOption(hour))];
		EndHours = [.. Enumerable.Range(TimelineRange.FirstHour + 1, TimelineRange.LastHour - TimelineRange.FirstHour).Select(hour => new TimelineHourOption(hour))];
		_start = StartHours[range.StartHour - TimelineRange.FirstHour];
		_end = EndHours[range.EndHour - TimelineRange.FirstHour - 1];
	}

	/// <summary>
	/// Raised once per change the user makes, after both ends are settled.
	/// </summary>
	public event EventHandler? Changed;

	public IReadOnlyList<TimelineHourOption> StartHours { get; }

	public IReadOnlyList<TimelineHourOption> EndHours { get; }

	public TimelineHourOption Start
	{
		get => _start;
		set
		{
			if (value is null || !SetProperty(ref _start, value))
			{
				return;
			}

			if (_end.Hour <= value.Hour)
			{
				SetProperty(ref _end, EndHours.First(option => option.Hour == value.Hour + 1), nameof(End));
			}

			Changed?.Invoke(this, EventArgs.Empty);
		}
	}

	public TimelineHourOption End
	{
		get => _end;
		set
		{
			if (value is null || !SetProperty(ref _end, value))
			{
				return;
			}

			if (_start.Hour >= value.Hour)
			{
				SetProperty(ref _start, StartHours.First(option => option.Hour == value.Hour - 1), nameof(Start));
			}

			Changed?.Invoke(this, EventArgs.Empty);
		}
	}

	public TimelineRange ToSettings() => new(Start.Hour, End.Hour);
}
