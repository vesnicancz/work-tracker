using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.Controls;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The menus a macOS application shows in the menu bar: its own menu with About and Settings, and
/// with a window in front Edit and Window, the main window also File and View with its commands.
/// Without them the application menu offers "About Avalonia" and the text commands have no place
/// in the menu bar. The titles follow the language.
/// </summary>
public static class MacOSMenuBar
{
	/// <summary>
	/// To be called from <c>Application.Initialize</c>: Avalonia exports the menu right after it and
	/// never looks at one set later.
	/// </summary>
	public static void AttachApplicationMenu(global::Avalonia.Application application, ILocalizationService localization, Action about, Action settings)
	{
		NativeMenu.SetMenu(application, CreateApplicationMenu(localization, about, settings));
	}

	public static void AttachWindowMenus(Window window, ILocalizationService localization)
	{
		NativeMenu.SetMenu(window, CreateWindowMenus(window, localization, file: null, view: null));
	}

	/// <summary>
	/// The menus of a window with commands of its own, in File and View around Edit.
	/// </summary>
	public static void AttachWindowMenus(Window window, ILocalizationService localization, NativeMenu file, NativeMenu view)
	{
		NativeMenu.SetMenu(window, CreateWindowMenus(window, localization, file, view));
	}

	/// <summary>
	/// An item that runs <paramref name="action"/> on its keys; the menu shows them beside its title.
	/// </summary>
	public static NativeMenuItem ShortcutItem(ILocalizationService localization, string key, AppShortcut shortcut, Action action) =>
		Item(localization, key, action, AppShortcuts.GestureOf(shortcut, DesignPlatform.MacOS));

	/// <summary>
	/// The start of the application menu; the system's Services, Hide and Quit follow it.
	/// </summary>
	internal static NativeMenu CreateApplicationMenu(ILocalizationService localization, Action about, Action settings)
	{
		var menu = new NativeMenu();
		menu.Items.Add(Item(localization, "MenuAbout", about));
		menu.Items.Add(new NativeMenuItemSeparator());
		menu.Items.Add(Item(localization, "MenuSettings", settings, new KeyGesture(Key.OemComma, KeyModifiers.Meta)));
		return menu;
	}

	internal static NativeMenu CreateWindowMenus(Window window, ILocalizationService localization, NativeMenu? file, NativeMenu? view)
	{
		var edit = new NativeMenu();
		edit.Items.Add(Item(localization, "MenuUndo", () => InTextBox(window, box => box.Undo()), new KeyGesture(Key.Z, KeyModifiers.Meta)));
		edit.Items.Add(Item(localization, "MenuRedo", () => InTextBox(window, box => box.Redo()), new KeyGesture(Key.Z, KeyModifiers.Meta | KeyModifiers.Shift)));
		edit.Items.Add(new NativeMenuItemSeparator());
		edit.Items.Add(Item(localization, "MenuCut", () => InTextBox(window, Cut), new KeyGesture(Key.X, KeyModifiers.Meta)));
		edit.Items.Add(Item(localization, "MenuCopy", () => Copy(window), new KeyGesture(Key.C, KeyModifiers.Meta)));
		edit.Items.Add(Item(localization, "MenuPaste", () => InTextBox(window, box => box.Paste()), new KeyGesture(Key.V, KeyModifiers.Meta)));
		edit.Items.Add(Item(localization, "MenuSelectAll", () => SelectAll(window), new KeyGesture(Key.A, KeyModifiers.Meta)));

		var windowMenu = new NativeMenu();
		if (window.CanMinimize)
		{
			windowMenu.Items.Add(Item(localization, "MenuMinimize", () => window.WindowState = WindowState.Minimized, new KeyGesture(Key.M, KeyModifiers.Meta)));
		}

		if (window.CanMaximize)
		{
			windowMenu.Items.Add(Item(localization, "MenuZoom", () => window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized));
		}

		// A window with a sheet open doesn't close, as in AppKit: the sheet would lose what it holds
		var close = Item(localization, "MenuClose", () => CloseUnlessDialogOpen(window), new KeyGesture(Key.W, KeyModifiers.Meta));
		windowMenu.Items.Add(close);
		windowMenu.NeedsUpdate += (_, _) => close.IsEnabled = !HasOpenDialog(window);

		var menu = new NativeMenu();
		if (file != null)
		{
			menu.Items.Add(Submenu(localization, "MenuFile", file));
		}

		menu.Items.Add(Submenu(localization, "MenuEdit", edit));
		if (view != null)
		{
			menu.Items.Add(Submenu(localization, "MenuView", view));
		}

		menu.Items.Add(Submenu(localization, "MenuWindow", windowMenu));
		return menu;
	}

	private static bool HasOpenDialog(Window window) => window.GetVisualDescendants().OfType<DialogHost>().Any(host => host.IsOpen);

	private static void CloseUnlessDialogOpen(Window window)
	{
		if (!HasOpenDialog(window))
		{
			window.Close();
		}
	}

	private static NativeMenuItem Item(ILocalizationService localization, string key, Action action, KeyGesture? gesture = null)
	{
		var item = new NativeMenuItem { Gesture = gesture };
		item.Bind(NativeMenuItem.HeaderProperty, new Binding($"[{key}]") { Source = localization });
		item.Click += (_, _) => action();
		return item;
	}

	private static NativeMenuItem Submenu(ILocalizationService localization, string key, NativeMenu menu)
	{
		var item = new NativeMenuItem { Menu = menu };
		item.Bind(NativeMenuItem.HeaderProperty, new Binding($"[{key}]") { Source = localization });
		return item;
	}

	private static void InTextBox(Window window, Action<TextBox> action)
	{
		if (window.FocusManager?.GetFocusedElement() is TextBox box)
		{
			action(box);
		}
	}

	/// <summary>
	/// A masked box gives nothing to the clipboard, from the menu as from the keyboard.
	/// </summary>
	private static bool IsMasked(TextBox box) => box.PasswordChar != default && !box.RevealPassword;

	private static void Cut(TextBox box)
	{
		if (!IsMasked(box))
		{
			box.Cut();
		}
	}

	private static void Copy(Window window)
	{
		switch (window.FocusManager?.GetFocusedElement())
		{
			case TextBox box when !IsMasked(box):
				box.Copy();
				break;
			case SelectableTextBlock block:
				block.Copy();
				break;
		}
	}

	private static void SelectAll(Window window)
	{
		switch (window.FocusManager?.GetFocusedElement())
		{
			case TextBox box:
				box.SelectAll();
				break;
			case SelectableTextBlock block:
				block.SelectAll();
				break;
		}
	}
}
