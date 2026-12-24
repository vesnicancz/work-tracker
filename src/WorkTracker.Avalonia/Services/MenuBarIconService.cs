using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services.MacOS;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The item in the macOS menu bar. A click opens the panel right below it or the main window, as set,
/// and with Option held the other one; the panel carries every action, so there is no menu. While
/// work is going on, the item shows how long beside its image.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed class MenuBarIconService : TrayIconServiceBase
{
	private StatusItem? _statusItem;

	public MenuBarIconService(
		IDialogService dialogService,
		IWorklogStateService worklogStateService,
		ISettingsService settingsService,
		ILocalizationService localizationService,
		IActionFeedbackService actionFeedback,
		IMainWindowAccessor mainWindowAccessor,
		IHotkeyService hotkeys,
		MainViewModel viewModel,
		TimeProvider timeProvider,
		ILogger<MenuBarIconService> logger)
		: base(dialogService, worklogStateService, settingsService, localizationService, actionFeedback, mainWindowAccessor, hotkeys, viewModel, timeProvider, logger)
	{
	}

	public override void Show()
	{
		_statusItem?.SetVisible(true);
	}

	public override void Hide()
	{
		_statusItem?.SetVisible(false);
	}

	/// <summary>
	/// The panel lists the favorites from the main view model, which keeps them up to date itself.
	/// </summary>
	public override void RefreshFavoritesMenu()
	{
	}

	protected override void CreateIcon()
	{
		try
		{
			_statusItem = new StatusItem(Logger);
			_statusItem.Clicked += OnClicked;
		}
		catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException)
		{
			// The app works without the item; the window, the Dock and the global shortcut still reach it.
			Logger.LogWarning(ex, "Could not add the item to the menu bar");
		}
	}

	protected override void UpdateWorkState()
	{
		if (_statusItem == null)
		{
			return;
		}

		var isWorking = WorklogStateService.IsWorking;
		if (AppIconProvider.GetTrayTemplatePng(isWorking) is { } image)
		{
			_statusItem.SetImage(image);
		}

		_statusItem.SetToolTip(ToolTipText);
		_statusItem.SetTitle(Elapsed is { } elapsed ? DurationFormatter.FormatHoursMinutes(elapsed) : string.Empty);

		// The template image carries the dot of running work in the color of the menu bar; the overlay
		// paints it green on top, after the title, which moves the image.
		_statusItem.SetOverlay(isWorking ? AppIconProvider.GetTrayDotPng() : null);
		if (isWorking)
		{
			Dispatcher.UIThread.Post(() => _statusItem?.AlignOverlay(), DispatcherPriority.Background);
		}
	}

	protected override void DisposeIcon()
	{
		if (_statusItem != null)
		{
			_statusItem.Clicked -= OnClicked;
			_statusItem.Dispose();
			_statusItem = null;
		}
	}

	/// <summary>
	/// The click comes from inside AppKit's handling of the mouse; the panel or the window opens once
	/// that is done.
	/// </summary>
	private void OnClicked(bool optionHeld)
	{
		Dispatcher.UIThread.Post(() =>
		{
			if (IsDisposed || _statusItem == null)
			{
				return;
			}

			if (ClickOpens(optionHeld) == TrayIconClickBehavior.OpenWindow)
			{
				ToggleMainWindow();
			}
			else
			{
				Flyout.ToggleBelow(_statusItem.Frame);
			}
		});
	}

	/// <summary>
	/// Hides the main window when it is the one in front, and brings it forward otherwise: a window
	/// behind another application's is not hidden by the click, it comes up.
	/// </summary>
	private void ToggleMainWindow()
	{
		var window = MainWindowAccessor.MainWindow;
		if (window is MainWindow { IsVisible: true, IsActive: true } mainWindow && mainWindow.WindowState != WindowState.Minimized)
		{
			mainWindow.HideToTray();
		}
		else
		{
			MainWindowAccessor.BringForward();
		}
	}
}
