using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// What a click on one of the items of <see cref="TrayMenu"/> does.
/// </summary>
internal sealed record TrayMenuActions(
	Action StopWork,
	Action NewEntry,
	Action OpenPanel,
	Action OpenWindow,
	Action<FavoriteWorkItem> StartFavorite,
	Action OpenSettings,
	Action Quit);

/// <summary>
/// The menu of the icon in the notification area: the running work to stop, new entry, the panel and
/// the window, the favorites, the settings and quit.
/// <para>
/// On Windows Avalonia draws the menu itself, with the styles of the application, so the icons are in
/// the text color of the application's theme and are drawn again when it changes. On Linux the desktop
/// draws it in its own theme, which the application cannot know, so the icons are in mid tones that
/// read on a light and a dark menu. A menu item takes only a bitmap; it is drawn with the pixels the
/// scaling of the screen with the notification area needs, so the item shows it at its 16 points
/// without resampling, and with the thinner stroke of the system's menus.
/// </para>
/// <para>
/// An open menu on Windows shows <see cref="Menu"/>'s items as they change, so the items are only
/// put in again when the set of them changes; the time of the running work changes the header alone.
/// </para>
/// </summary>
internal sealed class TrayMenu
{
	/// <summary>Up to this many favorites are in the menu itself; with more, the last place opens the rest.</summary>
	internal const int MaxDirectFavorites = 6;

	private const int IconSize = 16;

	// The context menus of Windows 11 draw thinner lines than the rest of the application
	private const double IconStrokeThickness = 1.5;

	// Stop is a smaller square than the outlined one of the icon set, filled and without an outline,
	// in the 24×24 grid. A geometry belongs to the thread that made it, so it is not kept in a static.
	private static readonly Rect StopSquare = new(5, 5, 14, 14);
	private const double StopSquareRadius = 2.5;

	private static readonly Color LinuxIconColor = Color.FromRgb(0x80, 0x80, 0x80);

	private static readonly Dictionary<string, Color> s_linuxIconColors = new()
	{
		["stop"] = Color.FromRgb(0xF0, 0x6A, 0x2B),
		["star"] = Color.FromRgb(0xE5, 0xA5, 0x0A),
	};

	// The bitmaps are shared by the items and never disposed, a menu item may still hold one.
	private static readonly Dictionary<(string Symbol, bool Filled, Color Color, int Pixels), Bitmap> s_icons = new();

	private readonly ILocalizationService _localization;
	private readonly DesignPlatform _platform;
	private readonly TrayMenuActions _actions;
	private readonly Dictionary<NativeMenuItem, (string Symbol, bool Filled)> _iconSymbols = new();
	private readonly NativeMenuItem _stopItem;
	private readonly NativeMenuItemSeparator _stopSeparator = new();
	private readonly NativeMenuItem _newEntryItem;
	private readonly NativeMenuItem? _panelItem;
	private readonly NativeMenuItem _openItem;
	private readonly NativeMenuItemSeparator _settingsSeparator = new();
	private readonly NativeMenuItem _settingsItem;
	private readonly NativeMenuItem _quitItem;
	private readonly List<NativeMenuItemBase> _favoriteItems = new();
	private IReadOnlyList<FavoriteWorkItem> _favorites = [];
	private NativeMenuItem? _moreFavoritesItem;
	private WorkEntry? _work;
	private TimeSpan _elapsed;
	private double _scaling = 1;

	public TrayMenu(ILocalizationService localization, DesignPlatform platform, TrayMenuActions actions)
	{
		_localization = localization;
		_platform = platform;
		_actions = actions;

		_stopItem = Item("stop", filled: true, actions.StopWork);

		_newEntryItem = Item("plus", filled: false, actions.NewEntry);

		// Linux has no panel
		if (platform == DesignPlatform.Windows)
		{
			_panelItem = Item("tray", filled: false, actions.OpenPanel);
		}

		_openItem = Item("window", filled: false, actions.OpenWindow);
		_settingsItem = Item("settings", filled: false, actions.OpenSettings);
		_quitItem = Item("power", filled: false, actions.Quit);

		RefreshTexts();
		Arrange();
	}

	public NativeMenu Menu { get; } = new();

	/// <summary>
	/// The work going on, with how long it has run; null when nothing runs.
	/// </summary>
	public void ShowWork(WorkEntry? work, TimeSpan elapsed)
	{
		_work = work;
		_elapsed = elapsed;
		if (work != null)
		{
			_stopItem.Header = StopHeader(_localization, work, elapsed);
		}

		Arrange();
	}

	/// <summary>
	/// Shows the keys of the global shortcut of <paramref name="action"/> beside its item, <c>null</c>
	/// while none are registered. Only shown: the shortcut is registered elsewhere. On Linux the
	/// desktop assigns the keys, and the menu there shows none.
	/// </summary>
	public void ShowGlobalShortcut(GlobalShortcutAction action, string? gesture)
	{
		if (_platform != DesignPlatform.Windows)
		{
			return;
		}

		var item = action == GlobalShortcutAction.NewWorkEntry ? _newEntryItem : _openItem;
		item.Gesture = GlobalShortcut.TryParse(gesture);
	}

	public void ShowFavorites(IReadOnlyList<FavoriteWorkItem>? favorites)
	{
		_favorites = favorites ?? [];
		foreach (var item in _favoriteItems.OfType<NativeMenuItem>())
		{
			_iconSymbols.Remove(item);
		}

		_favoriteItems.Clear();
		_moreFavoritesItem = null;

		if (_favorites.Count > 0)
		{
			var (direct, more) = SplitFavorites(_favorites);
			_favoriteItems.Add(new NativeMenuItemSeparator());
			_favoriteItems.AddRange(direct.Select(FavoriteItem));

			if (more.Count > 0)
			{
				var submenu = new NativeMenu();
				foreach (var favorite in more)
				{
					submenu.Items.Add(FavoriteItem(favorite));
				}

				_moreFavoritesItem = new NativeMenuItem(_localization["TrayMoreFavorites"]) { Menu = submenu };
				_favoriteItems.Add(_moreFavoritesItem);
			}
		}

		Arrange();
	}

	/// <summary>
	/// The headers are plain strings taken when they were set, so a switch of the language puts them in again.
	/// </summary>
	public void RefreshTexts()
	{
		_newEntryItem.Header = _localization["TrayNewEntry"];
		if (_panelItem != null)
		{
			_panelItem.Header = _localization["TrayOpenPanel"];
		}

		_openItem.Header = _localization["OpenWorkTracker"];
		_settingsItem.Header = _localization["MenuSettings"];
		_quitItem.Header = _localization["QuitWorkTracker"];
		if (_work != null)
		{
			_stopItem.Header = StopHeader(_localization, _work, _elapsed);
		}

		ShowFavorites(_favorites);
	}

	/// <summary>
	/// Draws the icons again, for the current theme of the application and for
	/// <paramref name="scaling"/>, the scaling of the screen the menu opens on.
	/// </summary>
	public void RefreshIcons(double scaling)
	{
		_scaling = Math.Max(1, scaling);
		foreach (var (item, (symbol, filled)) in _iconSymbols)
		{
			item.Icon = Render(symbol, filled);
		}
	}

	/// <summary>
	/// The header of the item that stops the running work: its ticket, or nothing more than "work"
	/// without one, and the time so far.
	/// </summary>
	internal static string StopHeader(ILocalizationService localization, WorkEntry work, TimeSpan elapsed)
	{
		var time = DurationFormatter.FormatHoursMinutes(elapsed);
		return string.IsNullOrWhiteSpace(work.TicketId)
			? localization.GetFormattedString("TrayStopWorkRunning", time)
			: localization.GetFormattedString("TrayStopTicket", work.TicketId, time);
	}

	/// <summary>
	/// The favorites in the menu itself and the rest, in a submenu that takes the place of the last one.
	/// </summary>
	internal static (IReadOnlyList<FavoriteWorkItem> Direct, IReadOnlyList<FavoriteWorkItem> More) SplitFavorites(IReadOnlyList<FavoriteWorkItem> favorites)
	{
		if (favorites.Count <= MaxDirectFavorites)
		{
			return (favorites, []);
		}

		return (favorites.Take(MaxDirectFavorites - 1).ToList(), favorites.Skip(MaxDirectFavorites - 1).ToList());
	}

	/// <summary>
	/// The color of an icon on Linux: the star and stop keep theirs, the rest are grey.
	/// </summary>
	internal static Color LinuxColor(string symbol) => s_linuxIconColors.GetValueOrDefault(symbol, LinuxIconColor);

	/// <summary>
	/// The design token an icon on Windows takes its color from: the star and stop have their own, the
	/// rest are in the color of the text.
	/// </summary>
	internal static string WindowsColorToken(string symbol) => symbol switch
	{
		"star" => "FavoriteStar",
		"stop" => "StopIcon",
		_ => "TextPrimary",
	};

	/// <summary>
	/// Puts the items in again when the set of them changed: the stop item while work runs, the
	/// favorites while there are some.
	/// </summary>
	private void Arrange()
	{
		var items = new List<NativeMenuItemBase>();
		if (_work != null)
		{
			items.Add(_stopItem);
			items.Add(_stopSeparator);
		}

		items.Add(_newEntryItem);
		if (_panelItem != null)
		{
			items.Add(_panelItem);
		}

		items.Add(_openItem);
		items.AddRange(_favoriteItems);
		items.Add(_settingsSeparator);
		items.Add(_settingsItem);
		items.Add(_quitItem);

		if (Menu.Items.SequenceEqual(items))
		{
			return;
		}

		Menu.Items.Clear();
		foreach (var item in items)
		{
			Menu.Items.Add(item);
		}
	}

	/// <summary>
	/// A template opens the new entry dialog, which its header says with the three dots.
	/// </summary>
	private NativeMenuItem FavoriteItem(FavoriteWorkItem favorite)
	{
		var header = favorite.ShowAsTemplate ? _localization.GetFormattedString("TrayFavoriteTemplate", favorite.Name) : favorite.Name;
		var item = new NativeMenuItem(header);
		SetIcon(item, favorite.ShowAsTemplate ? "template" : "star", filled: !favorite.ShowAsTemplate);
		item.Click += (_, _) => _actions.StartFavorite(favorite);
		return item;
	}

	private NativeMenuItem Item(string symbol, bool filled, Action click)
	{
		var item = new NativeMenuItem();
		SetIcon(item, symbol, filled);
		item.Click += (_, _) => click();
		return item;
	}

	private void SetIcon(NativeMenuItem item, string symbol, bool filled)
	{
		_iconSymbols[item] = (symbol, filled);
		item.Icon = Render(symbol, filled);
	}

	private Bitmap Render(string symbol, bool filled)
	{
		var color = IconColor(symbol);
		var pixels = (int)Math.Ceiling(IconSize * _scaling);
		var key = (symbol, filled, color, pixels);
		if (s_icons.TryGetValue(key, out var cached))
		{
			return cached;
		}

		// At 96 DPI: the image of a menu item draws a bitmap of a higher DPI as a part of it, enlarged
		var bitmap = new RenderTargetBitmap(new PixelSize(pixels, pixels));
		Geometry? geometry = null;
		var isStop = symbol == "stop";
		if (isStop || Icon.TryGetGeometry(symbol, out geometry))
		{
			using var context = bitmap.CreateDrawingContext();
			var scale = pixels / Icon.GridSize;
			using (context.PushTransform(Matrix.CreateScale(scale, scale)))
			{
				var brush = new SolidColorBrush(color);
				if (isStop)
				{
					context.DrawGeometry(brush, null, new RectangleGeometry(StopSquare, StopSquareRadius, StopSquareRadius));
				}
				else
				{
					Icon.Draw(context, geometry!, brush, filled, IconStrokeThickness);
				}
			}
		}

		s_icons[key] = bitmap;
		return bitmap;
	}

	private Color IconColor(string symbol)
	{
		if (_platform != DesignPlatform.Windows)
		{
			return LinuxColor(symbol);
		}

		var app = global::Avalonia.Application.Current;
		if (app != null
			&& app.TryGetResource(WindowsColorToken(symbol), app.ActualThemeVariant, out var value)
			&& value is ISolidColorBrush brush)
		{
			return brush.Color;
		}

		return LinuxColor(symbol);
	}
}
