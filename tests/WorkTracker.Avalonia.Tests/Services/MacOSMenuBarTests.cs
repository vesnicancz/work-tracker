using System.Globalization;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.Tests.ViewModels;
using WorkTracker.Avalonia.ViewModels;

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

	/// <summary>
	/// A menu attached any later than this never shows, "About Avalonia" stays in its place.
	/// </summary>
	[Fact]
	public Task ApplicationMenu_IsThereWhenAvaloniaExportsIt() => UiThread.Dispatch(() =>
	{
		Assert.SkipUnless(OperatingSystem.IsMacOS(), "Only macOS has a menu of the application.");

		var menu = TestAppBuilder.ApplicationMenuAtExport;

		Assert.NotNull(menu);
		var items = menu.Items.OfType<NativeMenuItem>().Where(item => item is not NativeMenuItemSeparator).ToList();
		Assert.Equal(2, items.Count);

		// Nothing has started here, there is no main window; the items do nothing
		foreach (var item in items)
		{
			Click(item);
		}
	});

	/// <summary>
	/// The menu is exported before the settings with the language are read.
	/// </summary>
	[Fact]
	public Task ApplicationMenu_FollowsTheLanguage() => UiThread.Dispatch(() =>
	{
		var culture = CultureInfo.CurrentCulture;
		var uiCulture = CultureInfo.CurrentUICulture;
		try
		{
			var localization = new LocalizationService(CultureInfo.GetCultureInfo("en"));
			var menu = MacOSMenuBar.CreateApplicationMenu(localization, () => { }, () => { });
			var about = menu.Items.OfType<NativeMenuItem>().First();
			Assert.Equal("About WorkTracker", about.Header);

			localization.ApplyLanguage("cs");

			Assert.Equal("O aplikaci WorkTracker", about.Header);
		}
		finally
		{
			CultureInfo.CurrentCulture = culture;
			CultureInfo.CurrentUICulture = uiCulture;
		}
	});

	/// <summary>
	/// The menu is there before the main window, and the window before its view model; after a failed
	/// start the main window is a message.
	/// </summary>
	[Fact]
	public Task ApplicationMenu_BeforeTheApplicationIsReady_DoesNothing() => UiThread.Dispatch(() =>
	{
		var asked = false;
		ICommand Command(MainViewModel viewModel)
		{
			asked = true;
			return viewModel.OpenSettingsCommand;
		}

		App.RunFromApplicationMenu(null, Command);
		App.RunFromApplicationMenu(new Window(), Command);
		App.RunFromApplicationMenu(new Window { DataContext = new AlertViewModel(new Alert("Title", "Message", AlertKind.Error, "OK")) }, Command);

		Assert.False(asked);
	});

	[Fact]
	public Task ApplicationMenu_OnceTheApplicationIsReady_RunsTheCommandOfTheMainWindow() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var viewModel = harness.CreateViewModel();
		var window = new Window { DataContext = viewModel };

		App.RunFromApplicationMenu(window, main => main.OpenAboutCommand);

		harness.Dialogs.Verify(d => d.ShowAboutAsync(), Times.Once);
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
