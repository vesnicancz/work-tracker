using System.ComponentModel;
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
	private CloseWindowBehavior _closeWindowBehavior;
	private TrayIconClickBehavior _trayIconClickBehavior;
	private double _dailyTargetHours;
	private bool _showDailyTarget;
	private bool _startWithWindows;
	private bool _startMinimized;
	private bool _checkForUpdates;
	private bool _notifyActionsOutsideWindow;
	private bool _notifyAutomaticChanges;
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
		NewEntryShortcut = CreateGlobalShortcut(GlobalShortcutAction.NewWorkEntry);
		ShowWindowShortcut = CreateGlobalShortcut(GlobalShortcutAction.ShowMainWindow);

		var settings = settingsService.Settings;
		_closeWindowBehavior = settings.CloseWindowBehavior;
		_trayIconClickBehavior = settings.TrayIconClickBehavior;
		_dailyTargetHours = settings.DailyTargetHours;
		_showDailyTarget = settings.ShowDailyTarget;
		_startWithWindows = autostartManager.IsEnabled;
		_startMinimized = settings.StartMinimized;
		_checkForUpdates = settings.CheckForUpdates;
		_notifyActionsOutsideWindow = settings.NotifyActionsOutsideWindow;
		_notifyAutomaticChanges = settings.NotifyAutomaticChanges;

		Appearance = new AppearanceSettingsViewModel(settings, localization, appearanceService);
		Appearance.PropertyChanged += OnAppearancePropertyChanged;
		Favorites = new FavoritesSettingsViewModel(settings.FavoriteWorkItems);
		Favorites.Changed += (_, _) =>
		{
			var favorites = Favorites.ToSettings();
			Persist(stored => stored.FavoriteWorkItems = favorites);
		};
		TicketRules = new TicketRulesSettingsViewModel(settings.TicketRules);
		TicketRules.Changed += (_, _) =>
		{
			var rules = TicketRules.ToSettings();
			Persist(stored => stored.TicketRules = rules);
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
		Plugins.Applied += (_, _) => OnPropertyChanged(nameof(ShowTicketRules));
		About = new AboutSettingsViewModel(AboutInfo.Current, DataLocations.Current(database), localization, clipboardCopy, fileManager);
	}

	public AppearanceSettingsViewModel Appearance { get; }
	public FavoritesSettingsViewModel Favorites { get; }
	public TicketRulesSettingsViewModel TicketRules { get; }

	/// <summary>
	/// The rules give tickets to suggestions, so their tab is there only while a plugin suggests work.
	/// </summary>
	public bool ShowTicketRules => _orchestrator.HasSuggestionPlugins;
	public TimelineSettingsViewModel Timeline { get; }
	public PomodoroSettingsViewModel Pomodoro { get; }
	public PluginSettingsViewModel Plugins { get; }
	public AboutSettingsViewModel About { get; }
	public GlobalShortcutSettingsViewModel NewEntryShortcut { get; }
	public GlobalShortcutSettingsViewModel ShowWindowShortcut { get; }

	/// <summary>
	/// The shortcut waiting for keys, if one does.
	/// </summary>
	public GlobalShortcutSettingsViewModel? RecordingShortcut => GlobalShortcuts.FirstOrDefault(shortcut => shortcut.IsRecording);

	private IEnumerable<GlobalShortcutSettingsViewModel> GlobalShortcuts => [NewEntryShortcut, ShowWindowShortcut];

	/// <summary>
	/// One shortcut waits for keys at a time: the one that starts makes another give up first.
	/// </summary>
	private GlobalShortcutSettingsViewModel CreateGlobalShortcut(GlobalShortcutAction action)
	{
		var key = action.ToString();
		var shortcut = new GlobalShortcutSettingsViewModel(
			action,
			_hotkeys,
			_localization,
			gesture => Persist(stored => stored.GlobalShortcuts[key] = gesture));
		shortcut.RecordingStarting += (_, _) =>
		{
			foreach (var other in GlobalShortcuts.Where(other => other != shortcut))
			{
				other.CancelRecording();
			}
		};
		return shortcut;
	}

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
	/// The window is gone: a shortcut still waiting for keys keeps the one it was, and the view model
	/// stops listening to the service that outlives it.
	/// </summary>
	public void OnWindowClosed()
	{
		foreach (var shortcut in GlobalShortcuts)
		{
			shortcut.CancelRecording();
		}

		_hotkeys.ShortcutChanged -= OnShortcutChanged;
	}

	private void OnShortcutChanged(object? sender, EventArgs e)
	{
		foreach (var shortcut in GlobalShortcuts)
		{
			shortcut.RefreshTexts();
		}
	}

	public bool NotifyActionsOutsideWindow
	{
		get => _notifyActionsOutsideWindow;
		set
		{
			if (SetProperty(ref _notifyActionsOutsideWindow, value))
			{
				Persist(stored => stored.NotifyActionsOutsideWindow = value);
			}
		}
	}

	public bool NotifyAutomaticChanges
	{
		get => _notifyAutomaticChanges;
		set
		{
			if (SetProperty(ref _notifyAutomaticChanges, value))
			{
				Persist(stored => stored.NotifyAutomaticChanges = value);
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
	/// version line, the length of a Pomodoro cycle, the headings of the plugins and the descriptions
	/// of the shortcuts are computed from resources, so a language switch has to refresh them too.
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
				NewEntryShortcut.RefreshTexts();
				ShowWindowShortcut.RefreshTexts();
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
