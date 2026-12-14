using System.ComponentModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using WorkTracker.Application;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// ViewModel for the Settings window: the general settings, and storing every change when it is made.
/// The other tabs have a view model each. Only a plugin's settings wait for its Apply.
/// </summary>
public class SettingsViewModel : ViewModelBase
{
	private readonly ISettingsOrchestrator _orchestrator;
	private readonly ILocalizationService _localization;
	private readonly ILogger<SettingsViewModel> _logger;
	private readonly IHotkeyService _hotkeys;
	private bool _isRecordingGlobalShortcut;
	private string? _globalShortcutError;
	private CloseWindowBehavior _closeWindowBehavior;
	private TrayIconClickBehavior _trayIconClickBehavior;
	private double _dailyTargetHours;
	private bool _showDailyTarget;
	private bool _startWithWindows;
	private bool _startMinimized;
	private bool _checkForUpdates;
	private bool _showRemoteControlNotifications;
	private string? _saveError;
	private readonly List<Action<ApplicationSettings>> _unsaved = [];

	public SettingsViewModel(
		ISettingsOrchestrator orchestrator,
		ISettingsService settingsService,
		ILogger<SettingsViewModel> logger,
		IAutostartManager autostartManager,
		ILocalizationService localization,
		IAppearanceService appearanceService,
		IClipboardService clipboard,
		TimeProvider timeProvider,
		IFileManagerService fileManager,
		DatabaseLocation database,
		IHotkeyService hotkeys)
	{
		_orchestrator = orchestrator;
		_logger = logger;
		_localization = localization;
		_hotkeys = hotkeys;
		_hotkeys.ShortcutChanged += OnShortcutChanged;
		ChangeGlobalShortcutCommand = new RelayCommand(StartRecordingGlobalShortcut);
		CancelGlobalShortcutCommand = new RelayCommand(CancelRecordingGlobalShortcut);

		var settings = settingsService.Settings;
		_closeWindowBehavior = settings.CloseWindowBehavior;
		_trayIconClickBehavior = settings.TrayIconClickBehavior;
		_dailyTargetHours = settings.DailyTargetHours;
		_showDailyTarget = settings.ShowDailyTarget;
		_startWithWindows = autostartManager.IsEnabled;
		_startMinimized = settings.StartMinimized;
		_checkForUpdates = settings.CheckForUpdates;
		_showRemoteControlNotifications = settings.ShowRemoteControlNotifications;

		Appearance = new AppearanceSettingsViewModel(settings, localization, appearanceService);
		Appearance.PropertyChanged += OnAppearancePropertyChanged;
		Favorites = new FavoritesSettingsViewModel(settings.FavoriteWorkItems);
		Favorites.Changed += (_, _) =>
		{
			var favorites = Favorites.ToSettings();
			Persist(stored => stored.FavoriteWorkItems = favorites);
		};
		Timeline = new TimelineSettingsViewModel(settings.Timeline);
		Timeline.Changed += (_, _) =>
		{
			var timeline = Timeline.ToSettings();
			Persist(stored => stored.Timeline = timeline);
		};
		Pomodoro = new PomodoroSettingsViewModel(settings.Pomodoro, localization);
		Pomodoro.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName is nameof(PomodoroSettingsViewModel.Cycle) or nameof(PomodoroSettingsViewModel.CycleSummary))
			{
				return;
			}

			var pomodoro = Pomodoro.ToSettings();
			Persist(stored => stored.Pomodoro = pomodoro);
		};
		var clipboardCopy = new ClipboardCopy(clipboard, timeProvider, logger);
		Plugins = new PluginSettingsViewModel(orchestrator, localization, clipboardCopy, logger);
		About = new AboutSettingsViewModel(AboutInfo.Current, DataLocations.Current(database), localization, clipboardCopy, fileManager);
	}

	public AppearanceSettingsViewModel Appearance { get; }
	public FavoritesSettingsViewModel Favorites { get; }
	public TimelineSettingsViewModel Timeline { get; }
	public PomodoroSettingsViewModel Pomodoro { get; }
	public PluginSettingsViewModel Plugins { get; }
	public AboutSettingsViewModel About { get; }

	public CloseWindowBehavior CloseWindowBehavior
	{
		get => _closeWindowBehavior;
		set
		{
			if (SetProperty(ref _closeWindowBehavior, value))
			{
				Persist(stored => stored.CloseWindowBehavior = value);
			}
		}
	}

	public TrayIconClickBehavior TrayIconClickBehavior
	{
		get => _trayIconClickBehavior;
		set
		{
			if (SetProperty(ref _trayIconClickBehavior, value))
			{
				Persist(stored => stored.TrayIconClickBehavior = value);
			}
		}
	}

	/// <summary>
	/// A typed value is moved to the nearest one the settings allow.
	/// </summary>
	public double DailyTargetHours
	{
		get => _dailyTargetHours;
		set
		{
			var hours = WorkTarget.Coerce(value);
			if (SetProperty(ref _dailyTargetHours, hours))
			{
				Persist(stored => stored.DailyTargetHours = hours);
			}
			else if (hours != value)
			{
				// The box still shows what was typed
				OnPropertyChanged();
			}
		}
	}

	public bool ShowDailyTarget
	{
		get => _showDailyTarget;
		set
		{
			if (SetProperty(ref _showDailyTarget, value))
			{
				Persist(stored => stored.ShowDailyTarget = value);
			}
		}
	}

	public bool StartWithWindows
	{
		get => _startWithWindows;
		set
		{
			if (SetProperty(ref _startWithWindows, value))
			{
				_ = PersistAutostartAsync(value);
			}
		}
	}

	public bool StartMinimized
	{
		get => _startMinimized;
		set
		{
			if (SetProperty(ref _startMinimized, value))
			{
				Persist(stored => stored.StartMinimized = value);
			}
		}
	}

	public bool CheckForUpdates
	{
		get => _checkForUpdates;
		set
		{
			if (SetProperty(ref _checkForUpdates, value))
			{
				Persist(stored => stored.CheckForUpdates = value);
			}
		}
	}

	/// <summary>
	/// The keys of the global shortcut for a new entry, or what is shown in their place.
	/// </summary>
	public string GlobalShortcut => _isRecordingGlobalShortcut
		? _localization["PressShortcut"]
		: _hotkeys.ShortcutText ?? _localization["NoShortcut"];

	/// <summary>
	/// On Linux the desktop assigns the keys, and they are changed in its settings.
	/// </summary>
	public bool CanChangeGlobalShortcut => _hotkeys.CanChange;

	public string GlobalShortcutDescription => _localization[CanChangeGlobalShortcut ? "GlobalShortcutDesc" : "GlobalShortcutDescLinux"];

	public bool IsRecordingGlobalShortcut
	{
		get => _isRecordingGlobalShortcut;
		private set
		{
			if (SetProperty(ref _isRecordingGlobalShortcut, value))
			{
				OnPropertyChanged(nameof(GlobalShortcut));
			}
		}
	}

	/// <summary>
	/// Why the keys pressed last did not become the shortcut.
	/// </summary>
	public string? GlobalShortcutError
	{
		get => _globalShortcutError;
		private set => SetProperty(ref _globalShortcutError, value);
	}

	public ICommand ChangeGlobalShortcutCommand { get; }

	public ICommand CancelGlobalShortcutCommand { get; }

	/// <summary>
	/// Waits for the keys. The current shortcut is released meanwhile, so pressing it doesn't open a
	/// new entry and can be chosen again.
	/// </summary>
	private void StartRecordingGlobalShortcut()
	{
		if (!CanChangeGlobalShortcut || IsRecordingGlobalShortcut)
		{
			return;
		}

		GlobalShortcutError = null;
		IsRecordingGlobalShortcut = true;
		_hotkeys.Unregister();
	}

	/// <summary>
	/// The window is gone: a shortcut still waiting for keys keeps the one it was, and the view model
	/// stops listening to the service that outlives it.
	/// </summary>
	public void OnWindowClosed()
	{
		CancelRecordingGlobalShortcut();
		_hotkeys.ShortcutChanged -= OnShortcutChanged;
	}

	/// <summary>
	/// Keeps the shortcut it was.
	/// </summary>
	private void CancelRecordingGlobalShortcut()
	{
		if (!IsRecordingGlobalShortcut)
		{
			return;
		}

		IsRecordingGlobalShortcut = false;
		GlobalShortcutError = null;
		_hotkeys.Register();
	}

	/// <summary>
	/// The keys pressed while waiting, as <c>KeyGesture</c> text. Keys that are not allowed leave it
	/// waiting for others; keys another application has bring the previous shortcut back.
	/// </summary>
	public void RecordGlobalShortcut(string gesture)
	{
		if (!IsRecordingGlobalShortcut)
		{
			return;
		}

		switch (_hotkeys.TryChange(gesture))
		{
			case GlobalShortcutChange.Changed:
				IsRecordingGlobalShortcut = false;
				GlobalShortcutError = null;
				Persist(stored => stored.GlobalShortcut = gesture);
				break;
			case GlobalShortcutChange.Taken:
				IsRecordingGlobalShortcut = false;
				GlobalShortcutError = _localization["GlobalShortcutTaken"];
				break;
			default:
				GlobalShortcutError = _localization["GlobalShortcutNotAllowed"];
				break;
		}
	}

	private void OnShortcutChanged(object? sender, EventArgs e)
	{
		OnPropertyChanged(nameof(GlobalShortcut));
	}

	public bool ShowRemoteControlNotifications
	{
		get => _showRemoteControlNotifications;
		set
		{
			if (SetProperty(ref _showRemoteControlNotifications, value))
			{
				Persist(stored => stored.ShowRemoteControlNotifications = value);
			}
		}
	}

	/// <summary>
	/// Why the last change could not be stored. Changes are saved as they are made, so without a
	/// message the window would show a setting that is not in effect.
	/// </summary>
	public string? SaveError
	{
		get => _saveError;
		private set
		{
			if (SetProperty(ref _saveError, value))
			{
				OnPropertyChanged(nameof(HasSaveError));
			}
		}
	}

	public bool HasSaveError => !string.IsNullOrEmpty(_saveError);

	/// <summary>
	/// Appearance and language are already applied by their view model; here they are stored. The
	/// version line, the length of a Pomodoro cycle and the headings of the plugins are computed from
	/// resources, so a language switch has to refresh them too.
	/// </summary>
	private void OnAppearancePropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		switch (e.PropertyName)
		{
			case nameof(AppearanceSettingsViewModel.SelectedMode):
				var appearance = Appearance.SelectedMode.Value;
				Persist(stored => stored.Appearance = appearance);
				break;
			case nameof(AppearanceSettingsViewModel.SelectedAccentColor):
				var accentColor = Appearance.SelectedAccentColor.Value;
				Persist(stored => stored.AccentColor = accentColor);
				break;
			case nameof(AppearanceSettingsViewModel.SelectedLanguage):
				var language = Appearance.SelectedLanguage.Code;
				Persist(stored => stored.Language = language);
				break;
			case null or "":
				About.RefreshTexts();
				Pomodoro.RefreshTexts();
				Plugins.RefreshTexts();
				break;
		}
	}

	/// <summary>
	/// The change can run on another thread, after a save that is under way, so it takes the value
	/// as it was when it was made and does not read the view models.
	/// </summary>
	private void Persist(Action<ApplicationSettings> change)
	{
		_ = PersistAsync(change);
	}

	private async Task PersistAsync(Action<ApplicationSettings> change)
	{
		// A change whose save failed goes along with the next one, so a save that went through
		// means everything shown is stored and the message can go.
		_unsaved.Add(change);
		var changes = _unsaved.ToList();

		try
		{
			await _orchestrator.UpdateSettingsAsync(
				stored =>
				{
					foreach (var pending in changes)
					{
						pending(stored);
					}
				},
				CancellationToken.None);

			_unsaved.RemoveAll(changes.Contains);
			if (_unsaved.Count == 0)
			{
				SaveError = null;
			}
		}
		catch (Exception ex)
		{
			ReportSaveFailure(ex);
		}
	}

	/// <summary>
	/// Autostart is not retried with the next save, so a failure puts the switch back to what holds.
	/// </summary>
	private async Task PersistAutostartAsync(bool enabled)
	{
		try
		{
			await _orchestrator.SetAutostartAsync(enabled, CancellationToken.None);
		}
		catch (Exception ex)
		{
			ReportSaveFailure(ex);
			_startWithWindows = !enabled;
			OnPropertyChanged(nameof(StartWithWindows));
		}
	}

	private void ReportSaveFailure(Exception ex)
	{
		_logger.LogError(ex, "Failed to save settings");
		SaveError = _localization.GetFormattedString("SettingsSaveFailed", ex.Message);
	}
}
