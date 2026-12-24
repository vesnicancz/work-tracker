using Avalonia.Controls;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Views;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The icon in the notification area on Windows and Linux: Avalonia's TrayIcon with a NativeMenu.
/// </summary>
public sealed class TrayIconService : TrayIconServiceBase
{
	private TrayIcon? _trayIcon;
	private TrayMenu? _menu;

	public TrayIconService(
		IDialogService dialogService,
		IWorklogStateService worklogStateService,
		ISettingsService settingsService,
		ILocalizationService localizationService,
		IActionFeedbackService actionFeedback,
		IMainWindowAccessor mainWindowAccessor,
		IHotkeyService hotkeys,
		MainViewModel viewModel,
		TimeProvider timeProvider,
		ILogger<TrayIconService> logger)
		: base(dialogService, worklogStateService, settingsService, localizationService, actionFeedback, mainWindowAccessor, hotkeys, viewModel, timeProvider, logger)
	{
	}

	public override void Show()
	{
		if (_trayIcon != null)
		{
			_trayIcon.IsVisible = true;
		}
	}

	public override void Hide()
	{
		if (_trayIcon != null)
		{
			_trayIcon.IsVisible = false;
		}
	}

	protected override void ShowGlobalShortcut()
	{
		if (_menu == null)
		{
			return;
		}

		foreach (var action in Enum.GetValues<GlobalShortcutAction>())
		{
			_menu.ShowGlobalShortcut(action, Hotkeys.Gesture(action));
		}
	}

	public override void RefreshFavoritesMenu()
	{
		_menu?.ShowFavorites(SettingsService.Settings.FavoriteWorkItems);
	}

	protected override void CreateIcon()
	{
		_menu = new TrayMenu(LocalizationService, PlatformDesign.Current, new TrayMenuActions(
			StopWork: () => _ = StopWorkAsync(),
			NewEntry: () => Perform(TrayPanelAction.NewEntry),
			OpenPanel: () => Flyout.Open(),
			OpenWindow: () => Perform(TrayPanelAction.OpenMainWindow),
			StartFavorite: favorite => _ = StartFavoriteWorkAsync(favorite),
			OpenSettings: () => Perform(TrayPanelAction.Settings),
			Quit: () => Perform(TrayPanelAction.Quit)));
		_menu.RefreshIcons(MenuScaling());
		ShowGlobalShortcut();
		RefreshFavoritesMenu();

		// The menu on Windows is drawn in the theme of the application, its icons too
		if (PlatformDesign.Current == DesignPlatform.Windows && global::Avalonia.Application.Current is { } app)
		{
			app.ActualThemeVariantChanged += OnThemeChanged;
		}

		_trayIcon = new TrayIcon
		{
			ToolTipText = LocalizationService["TrayTooltip"],
			Menu = _menu.Menu,
			IsVisible = true
		};

		_trayIcon.Icon = AppIconProvider.GetTrayIcon(false);

		// The left click opens the flyout or shows or hides the window, as set; Linux has no flyout
		_trayIcon.Clicked += (_, _) => OnTrayIconClicked();

		// A TrayIcon only gets its native icon once it is registered with the application.
		TrayIcon.SetIcons(
			global::Avalonia.Application.Current ?? throw new InvalidOperationException("Application not yet initialized."),
			new TrayIcons { _trayIcon });
	}

	/// <summary>
	/// Running work shows its own icon, and the menu offers to stop it with the time so far.
	/// </summary>
	protected override void UpdateWorkState()
	{
		if (_trayIcon == null)
		{
			return;
		}

		var isWorking = WorklogStateService.IsWorking;

		_trayIcon.ToolTipText = ToolTipText;
		_trayIcon.Icon = AppIconProvider.GetTrayIcon(isWorking) ?? _trayIcon.Icon;

		_menu?.ShowWork(WorklogStateService.CurrentWork, Elapsed ?? TimeSpan.Zero);

		// The main window, which knows the screens, may have come after the menu
		_menu?.RefreshIcons(MenuScaling());
	}

	protected override void RefreshTexts()
	{
		_menu?.RefreshTexts();

		// Re-applies the tooltip in the new language.
		base.RefreshTexts();
	}

	protected override void DisposeIcon()
	{
		if (global::Avalonia.Application.Current is { } app)
		{
			app.ActualThemeVariantChanged -= OnThemeChanged;
		}

		_trayIcon?.Dispose();
		_trayIcon = null;
		_menu = null;
	}

	private void OnTrayIconClicked()
	{
		if (ClickOpens(optionHeld: false) == TrayIconClickBehavior.OpenPanel)
		{
			Flyout.Toggle();
		}
		else
		{
			ToggleMainWindow();
		}
	}

	private void ToggleMainWindow()
	{
		var window = MainWindowAccessor.MainWindow;
		if (window == null)
		{
			return;
		}

		if (window.IsVisible && window.WindowState != WindowState.Minimized)
		{
			if (window is MainWindow mainWindow)
			{
				mainWindow.HideToTray();
			}
			else
			{
				window.Hide();
			}
		}
		else
		{
			MainWindowAccessor.BringForward();
		}
	}

	private async Task StopWorkAsync()
	{
		try
		{
			var result = await WorklogStateService.StopCurrentWorkAsync(DisposalToken);
			if (result.IsFailure)
			{
				Logger.LogWarning("Failed to stop work from tray: {Error}", result.Error);
				await ReportFailureAsync(LocalizationService.GetFormattedString("TrayStopWorkFailed", result.Error));
			}
			else if (result.Value is { } stopped)
			{
				await ReportSuccessAsync(LocalizationService.GetFormattedString("WorkStopped", WorkDescription.Describe(stopped.TicketId, stopped.Description)));
			}
		}
		catch (OperationCanceledException) { /* Service is being disposed */ }
		catch (Exception ex)
		{
			Logger.LogWarning(ex, "Failed to stop work from tray");
			await ReportFailureAsync(LocalizationService.GetFormattedString("TrayStopWorkFailed", ex.Message));
		}
	}

	private void OnThemeChanged(object? sender, EventArgs e)
	{
		_menu?.RefreshIcons(MenuScaling());
	}

	/// <summary>
	/// The scaling of the primary screen, whose taskbar has the notification area, so the icons of
	/// the menu are drawn pixel for pixel.
	/// </summary>
	private double MenuScaling()
	{
		return MainWindowAccessor.MainWindow?.Screens.Primary?.Scaling ?? 1;
	}

	private async Task StartFavoriteWorkAsync(FavoriteWorkItem favorite)
	{
		try
		{
			if (favorite.ShowAsTemplate)
			{
				// Open dialog with pre-filled values for user to edit before starting
				await DialogService.ShowNewWorkEntryDialogAsync(favorite.TicketId, favorite.Description);
				return;
			}

			var result = await WorklogStateService.StartTrackingAsync(favorite.TicketId, favorite.Description, DisposalToken);
			if (result.IsFailure)
			{
				Logger.LogWarning("Failed to start favorite work from tray: {Error}", result.Error);
				await ReportFailureAsync(LocalizationService.GetFormattedString("TrayStartFavoriteFailed", favorite.Name, result.Error));
			}
			else
			{
				await ReportSuccessAsync(LocalizationService.GetFormattedString("WorkStarted", WorkDescription.Describe(favorite.TicketId, favorite.Description)));
			}
		}
		catch (OperationCanceledException) { /* Service is being disposed */ }
		catch (Exception ex)
		{
			Logger.LogWarning(ex, "Failed to start favorite work '{FavoriteName}' from tray", favorite.Name);
			await ReportFailureAsync(LocalizationService.GetFormattedString("TrayStartFavoriteFailed", favorite.Name, ex.Message));
		}
	}
}
