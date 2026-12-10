using System.Runtime.CompilerServices;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The Pomodoro tab of the Settings window
/// </summary>
public class PomodoroSettingsViewModel : ViewModelBase
{
	private readonly ILocalizationService _localization;
	private bool _enabled;
	private int _workMinutes;
	private int _shortBreakMinutes;
	private int _longBreakMinutes;
	private int _pomodorosBeforeLongBreak;
	private bool _autoStartTracking;
	private bool _autoStopTracking;
	private bool _showSystemNotifications;
	private PomodoroCyclePreview _cycle;

	public PomodoroSettingsViewModel(PomodoroSettings settings, ILocalizationService localization)
	{
		_localization = localization;
		_enabled = settings.Enabled;
		_workMinutes = settings.WorkMinutes;
		_shortBreakMinutes = settings.ShortBreakMinutes;
		_longBreakMinutes = settings.LongBreakMinutes;
		_pomodorosBeforeLongBreak = settings.PomodorosBeforeLongBreak;
		_autoStartTracking = settings.AutoStartWorkTracking;
		_autoStopTracking = settings.AutoStopWorkTracking;
		_showSystemNotifications = settings.ShowSystemNotifications;
		_cycle = BuildCycle();
	}

	public bool Enabled
	{
		get => _enabled;
		set => SetProperty(ref _enabled, value);
	}

	public int WorkMinutes
	{
		get => _workMinutes;
		set => SetInterval(ref _workMinutes, value, PomodoroSettings.MinMinutes, PomodoroSettings.MaxMinutes);
	}

	public int ShortBreakMinutes
	{
		get => _shortBreakMinutes;
		set => SetInterval(ref _shortBreakMinutes, value, PomodoroSettings.MinMinutes, PomodoroSettings.MaxMinutes);
	}

	public int LongBreakMinutes
	{
		get => _longBreakMinutes;
		set => SetInterval(ref _longBreakMinutes, value, PomodoroSettings.MinMinutes, PomodoroSettings.MaxMinutes);
	}

	public int PomodorosBeforeLongBreak
	{
		get => _pomodorosBeforeLongBreak;
		set => SetInterval(ref _pomodorosBeforeLongBreak, value, PomodoroSettings.MinPomodoros, PomodoroSettings.MaxPomodoros);
	}

	public bool AutoStartTracking
	{
		get => _autoStartTracking;
		set => SetProperty(ref _autoStartTracking, value);
	}

	public bool AutoStopTracking
	{
		get => _autoStopTracking;
		set => SetProperty(ref _autoStopTracking, value);
	}

	public bool ShowSystemNotifications
	{
		get => _showSystemNotifications;
		set => SetProperty(ref _showSystemNotifications, value);
	}

	/// <summary>
	/// One cycle with the intervals as they are now.
	/// </summary>
	public PomodoroCyclePreview Cycle
	{
		get => _cycle;
		private set
		{
			if (SetProperty(ref _cycle, value))
			{
				OnPropertyChanged(nameof(CycleSummary));
			}
		}
	}

	public string CycleSummary => _localization.GetFormattedString("PomodoroCycleLength", DurationFormatter.FormatLong(Cycle.Total, _localization));

	/// <summary>
	/// Formats <see cref="CycleSummary"/> again in the language just chosen.
	/// </summary>
	public void RefreshTexts() => OnPropertyChanged(nameof(CycleSummary));

	public PomodoroSettings ToSettings() => new()
	{
		Enabled = Enabled,
		WorkMinutes = WorkMinutes,
		ShortBreakMinutes = ShortBreakMinutes,
		LongBreakMinutes = LongBreakMinutes,
		PomodorosBeforeLongBreak = PomodorosBeforeLongBreak,
		AutoStartWorkTracking = AutoStartTracking,
		AutoStopWorkTracking = AutoStopTracking,
		ShowSystemNotifications = ShowSystemNotifications
	};

	/// <summary>
	/// A value out of range is moved to the nearest one allowed, and the box shows that one.
	/// </summary>
	private void SetInterval(ref int field, int value, int min, int max, [CallerMemberName] string? propertyName = null)
	{
		var allowed = Math.Clamp(value, min, max);
		if (SetProperty(ref field, allowed, propertyName))
		{
			Cycle = BuildCycle();
		}
		else if (allowed != value)
		{
			OnPropertyChanged(propertyName);
		}
	}

	private PomodoroCyclePreview BuildCycle() =>
		PomodoroCyclePreview.Build(WorkMinutes, ShortBreakMinutes, LongBreakMinutes, PomodorosBeforeLongBreak);
}
