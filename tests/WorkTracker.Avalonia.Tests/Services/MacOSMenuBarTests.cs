using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using FluentAssertions;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class MacOSMenuBarTests
{
	private static NativeMenuItem Item(NativeMenu menu, string header)
	{
		return menu.Items.OfType<NativeMenuItem>().Single(item => item.Header == header);
	}

	private static void Click(NativeMenuItem item)
	{
		((INativeMenuItemExporterEventsImplBridge)item).RaiseClicked();
	}

	[Fact]
	public Task ApplicationMenu_OpensAboutAndSettings_AndSettingsHasCommandComma() => UiThread.Dispatch(() =>
	{
		var opened = new List<string>();

		var menu = MacOSMenuBar.CreateApplicationMenu(LocalizationService.Instance, () => opened.Add("about"), () => opened.Add("settings"));
		Click(Item(menu, LocalizationService.Instance["MenuAbout"]));
		Click(Item(menu, LocalizationService.Instance["MenuSettings"]));

		opened.Should().Equal("about", "settings");
		Item(menu, LocalizationService.Instance["MenuSettings"]).Gesture.Should().Be(new KeyGesture(Key.OemComma, KeyModifiers.Meta));
	});

	[Fact]
	public Task WindowMenus_PutFileBeforeEditAndViewAfterIt() => UiThread.Dispatch(() =>
	{
		var window = new Window();
		var localization = LocalizationService.Instance;
		var file = new NativeMenu();
		file.Items.Add(MacOSMenuBar.ShortcutItem(localization, "MenuNewEntry", AppShortcut.NewEntry, () => { }));

		try
		{
			var menu = MacOSMenuBar.CreateWindowMenus(window, localization, file, new NativeMenu());

			menu.Items.OfType<NativeMenuItem>().Select(item => item.Header)
				.Should().Equal(localization["MenuFile"], localization["MenuEdit"], localization["MenuView"], localization["MenuWindow"]);
			Item(file, localization["MenuNewEntry"]).Gesture.Should().Be(new KeyGesture(Key.N, KeyModifiers.Meta));
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task EditMenu_ActsOnTheFocusedTextBox() => UiThread.Dispatch(() =>
	{
		var box = new TextBox { Text = "one two" };
		var window = new Window { Content = box };
		window.Show();

		try
		{
			box.Focus();
			Dispatcher.UIThread.RunJobs();
			var edit = Item(MacOSMenuBar.CreateWindowMenus(window, LocalizationService.Instance, file: null, view: null), LocalizationService.Instance["MenuEdit"]).Menu!;

			Click(Item(edit, LocalizationService.Instance["MenuSelectAll"]));

			box.SelectionStart.Should().Be(0);
			box.SelectionEnd.Should().Be(7);
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task EditMenu_CutLeavesAMaskedBoxAlone() => UiThread.Dispatch(() =>
	{
		var box = new TextBox { Text = "secret", PasswordChar = '\u25CF' };
		var window = new Window { Content = box };
		window.Show();

		try
		{
			box.Focus();
			box.SelectAll();
			Dispatcher.UIThread.RunJobs();
			var edit = Item(MacOSMenuBar.CreateWindowMenus(window, LocalizationService.Instance, file: null, view: null), LocalizationService.Instance["MenuEdit"]).Menu!;

			Click(Item(edit, LocalizationService.Instance["MenuCut"]));
			Dispatcher.UIThread.RunJobs();

			box.Text.Should().Be("secret");
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task WindowMenu_ClosesTheWindow_AndOffersOnlyWhatTheWindowAllows() => UiThread.Dispatch(() =>
	{
		var window = new Window { CanMinimize = false, CanMaximize = false };
		window.Show();
		var closed = false;
		window.Closed += (_, _) => closed = true;
		var windowMenu = Item(MacOSMenuBar.CreateWindowMenus(window, LocalizationService.Instance, file: null, view: null), LocalizationService.Instance["MenuWindow"]).Menu!;

		windowMenu.Items.OfType<NativeMenuItem>().Should().ContainSingle();
		Click(Item(windowMenu, LocalizationService.Instance["MenuClose"]));

		closed.Should().BeTrue();
	});

	/// <summary>
	/// A window doesn't close under a sheet, which would lose what it holds.
	/// </summary>
	[Fact]
	public Task WindowMenu_DoesNotCloseTheWindow_WhileADialogIsOpen() => UiThread.Dispatch(() =>
	{
		var host = new DialogHost();
		var window = new Window { Content = host, CanMinimize = false, CanMaximize = false };
		window.Show();
		var closed = false;
		window.Closed += (_, _) => closed = true;

		try
		{
			_ = host.ShowAsync(new Button { Content = "Save" });
			var windowMenu = Item(MacOSMenuBar.CreateWindowMenus(window, LocalizationService.Instance, file: null, view: null), LocalizationService.Instance["MenuWindow"]).Menu!;
			var close = Item(windowMenu, LocalizationService.Instance["MenuClose"]);

			Click(close);
			closed.Should().BeFalse();

			host.Close();
			Click(close);
			closed.Should().BeTrue();
		}
		finally
		{
			window.Close();
		}
	});
}
