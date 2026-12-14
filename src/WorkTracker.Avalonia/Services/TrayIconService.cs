using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Controls;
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
	private NativeMenu? _menu;
	private readonly List<NativeMenuItem> _favoriteMenuItems = new();
	private NativeMenuItemSeparator? _favoritesSeparator;
	private NativeMenuItem? _stopWorkItem;
	private NativeMenuItem? _showItem;
	private NativeMenuItem? _panelItem;
	private NativeMenuItem? _newEntryItem;
	private NativeMenuItem? _exitItem;
	private int _favoritesInsertIndex;

	public TrayIconService(
		IDialogService dialogService,
		IWorklogStateService worklogStateService,
		ISettingsService settingsService,
		ILocalizationService localizationService,
		IActionFeedbackService actionFeedback,
		IMainWindowAccessor mainWindowAccessor,
		MainViewModel viewModel,
		TimeProvider timeProvider,
		ILogger<TrayIconService> logger)
		: base(dialogService, worklogStateService, settingsService, localizationService, actionFeedback, mainWindowAccessor, viewModel, timeProvider, logger)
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

	public override void RefreshFavoritesMenu()
	{
		if (_menu == null)
		{
			return;
		}

		// Remove existing favorites
		if (_favoritesSeparator != null)
		{
			_menu.Items.Remove(_favoritesSeparator);
			_favoritesSeparator = null;
		}
		foreach (var item in _favoriteMenuItems)
		{
			_menu.Items.Remove(item);
		}
		_favoriteMenuItems.Clear();

		var favorites = SettingsService.Settings.FavoriteWorkItems;
		if (favorites is { Count: > 0 })
		{
			var insertIndex = _favoritesInsertIndex;
			_favoritesSeparator = new NativeMenuItemSeparator();
			_menu.Items.Insert(insertIndex, _favoritesSeparator);
			insertIndex++;

			foreach (var favorite in favorites)
			{
				var menuItem = new NativeMenuItem(favorite.Name);
				menuItem.Icon = favorite.ShowAsTemplate
					? RenderMenuIcon("template", filled: false)
					: RenderMenuIcon("star", filled: true);
				menuItem.Click += async (_, _) => await StartFavoriteWorkAsync(favorite);
				_menu.Items.Insert(insertIndex, menuItem);
				_favoriteMenuItems.Add(menuItem);
				insertIndex++;
			}
		}
	}

	protected override void CreateIcon()
	{
		_menu = new NativeMenu();

		// Show window
		_showItem = new NativeMenuItem(LocalizationService["OpenWorkTracker"]);
		_showItem.Icon = RenderMenuIcon("window", filled: false);
		_showItem.Click += (_, _) => MainWindowAccessor.BringForward();
		_menu.Items.Add(_showItem);

		// The flyout, also when the left click is set to show the window (Windows only, Linux has none)
		if (PlatformDesign.Current == DesignPlatform.Windows)
		{
			_panelItem = new NativeMenuItem(LocalizationService["TrayOpenPanel"]);
			_panelItem.Icon = RenderMenuIcon("tray", filled: false);
			_panelItem.Click += (_, _) => Flyout.Open();
			_menu.Items.Add(_panelItem);
		}

		// New work entry
		_newEntryItem = new NativeMenuItem(LocalizationService["NewEntry"]);
		_newEntryItem.Icon = RenderMenuIcon("plus", filled: false);
		_newEntryItem.Click += async (_, _) => await OpenNewWorkEntryAsync();
		_menu.Items.Add(_newEntryItem);

		// Stop work
		_stopWorkItem = new NativeMenuItem(LocalizationService["TrayStopWork"]);
		_stopWorkItem.Icon = RenderMenuIcon("stop", filled: true);
		_stopWorkItem.IsEnabled = WorklogStateService.IsWorking;
		_stopWorkItem.Click += async (_, _) => await StopWorkAsync();
		_menu.Items.Add(_stopWorkItem);

		// Remember position for favorites (they will be inserted here)
		_favoritesInsertIndex = _menu.Items.Count;

		// Add favorites directly to menu
		RefreshFavoritesMenu();

		// Separator before exit
		_menu.Items.Add(new NativeMenuItemSeparator());

		// Exit
		_exitItem = new NativeMenuItem(LocalizationService["QuitWorkTracker"]);
		_exitItem.Icon = RenderMenuIcon("power", filled: false);
		_exitItem.Click += (_, _) => MainWindowAccessor.RequestShutdown();
		_menu.Items.Add(_exitItem);

		_trayIcon = new TrayIcon
		{
			ToolTipText = LocalizationService["TrayTooltip"],
			Menu = _menu,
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
	/// Running work shows its own icon and can be ended early from the menu.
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

		_stopWorkItem!.IsEnabled = isWorking;
	}

	/// <summary>
	/// Tray menu headers are native strings captured when the menu was built, so a live language
	/// switch has to push the new text into them.
	/// </summary>
	protected override void RefreshTexts()
	{
		if (_showItem != null)
		{
			_showItem.Header = LocalizationService["OpenWorkTracker"];
		}

		if (_panelItem != null)
		{
			_panelItem.Header = LocalizationService["TrayOpenPanel"];
		}

		if (_newEntryItem != null)
		{
			_newEntryItem.Header = LocalizationService["NewEntry"];
		}

		if (_stopWorkItem != null)
		{
			_stopWorkItem.Header = LocalizationService["TrayStopWork"];
		}

		if (_exitItem != null)
		{
			_exitItem.Header = LocalizationService["QuitWorkTracker"];
		}

		// Re-applies the tooltip in the new language.
		base.RefreshTexts();
	}

	protected override void DisposeIcon()
	{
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
		}
		catch (OperationCanceledException) { /* Service is being disposed */ }
		catch (Exception ex)
		{
			Logger.LogWarning(ex, "Failed to stop work from tray");
			await ReportFailureAsync(LocalizationService.GetFormattedString("TrayStopWorkFailed", ex.Message));
		}
	}

	// Cache lives for process lifetime; bitmaps are intentionally never disposed
	// because NativeMenuItems hold references to them.
	private static readonly ConcurrentDictionary<(string, bool), Bitmap> s_iconCache = new();

	// A native menu takes only a bitmap and draws it as it is on a light or a dark menu, so the
	// icons are in mid tones that read on both. The colour says what the item does; the rest are grey.
	private static readonly Color DefaultMenuIconColor = Color.FromRgb(0x80, 0x80, 0x80);

	private static readonly Dictionary<string, Color> s_menuIconColors = new()
	{
		["plus"] = Color.FromRgb(0x3F, 0xA3, 0x4D),
		["stop"] = Color.FromRgb(0xF0, 0x6A, 0x2B),
		["star"] = Color.FromRgb(0xE5, 0xA5, 0x0A),
		["template"] = Color.FromRgb(0x3B, 0x8E, 0xEA),
		["power"] = Color.FromRgb(0xD9, 0x3A, 0x4A),
	};

	internal static Color MenuIconColor(string symbol) => s_menuIconColors.GetValueOrDefault(symbol, DefaultMenuIconColor);

	private const int MenuIconSize = 16;

	private static Bitmap RenderMenuIcon(string symbol, bool filled)
	{
		return s_iconCache.GetOrAdd((symbol, filled), _ =>
		{
			var bitmap = new RenderTargetBitmap(new PixelSize(MenuIconSize, MenuIconSize));
			if (!Icon.TryGetGeometry(symbol, out var geometry))
			{
				return bitmap;
			}

			using (var context = bitmap.CreateDrawingContext())
			{
				var scale = MenuIconSize / Icon.GridSize;
				using (context.PushTransform(Matrix.CreateScale(scale, scale)))
				{
					Icon.Draw(context, geometry, new SolidColorBrush(MenuIconColor(symbol)), filled);
				}
			}

			return bitmap;
		});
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
		}
		catch (OperationCanceledException) { /* Service is being disposed */ }
		catch (Exception ex)
		{
			Logger.LogWarning(ex, "Failed to start favorite work '{FavoriteName}' from tray", favorite.Name);
			await ReportFailureAsync(LocalizationService.GetFormattedString("TrayStartFavoriteFailed", favorite.Name, ex.Message));
		}
	}
}
