using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;
using WorkTracker.Domain.Entities;
using WorkTracker.Tests.Common.Builders;

namespace WorkTracker.Avalonia.Tests.Services;

public class TrayMenuTests
{
	private static readonly DateTime s_start = new(2026, 12, 14, 9, 0, 0);

	private static Mock<ILocalizationService> Localization()
	{
		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
		localization.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
			.Returns((string key, object[] args) => $"{key}({string.Join(", ", args)})");
		return localization;
	}

	private static TrayMenu Create(DesignPlatform platform, List<string>? clicks = null)
	{
		var log = clicks ?? [];
		return new TrayMenu(Localization().Object, platform, new TrayMenuActions(
			StopWork: () => log.Add("stop"),
			NewEntry: () => log.Add("new"),
			OpenPanel: () => log.Add("panel"),
			OpenWindow: () => log.Add("window"),
			StartFavorite: favorite => log.Add($"favorite {favorite.Name}"),
			OpenSettings: () => log.Add("settings"),
			Quit: () => log.Add("quit")));
	}

	private static List<FavoriteWorkItem> Favorites(int count) =>
		Enumerable.Range(1, count).Select(i => new FavoriteWorkItem { Name = $"F{i}", TicketId = $"DEMO-{i}" }).ToList();

	/// <summary>The headers in order, a separator as "-".</summary>
	private static List<string?> Headers(NativeMenu menu) =>
		menu.Items.Select(item => item is NativeMenuItem menuItem ? menuItem.Header : "-").ToList();

	private static WorkEntry Running(string? ticket) =>
		new WorkEntryBuilder().WithTicketId(ticket).WithDescription("Review").WithStartTime(s_start).Active().Build();

	[Fact]
	public Task NothingRunning_ShowsNoStopItem() => UiThread.Dispatch(() =>
	{
		var menu = Create(DesignPlatform.Windows);

		Headers(menu.Menu).Should().Equal("TrayNewEntry", "TrayOpenPanel", "OpenWorkTracker", "-", "MenuSettings", "QuitWorkTracker");
	});

	[Fact]
	public Task RunningWork_PutsItsStopItemOnTop_AndTakesItAwayWhenItEnds() => UiThread.Dispatch(() =>
	{
		var menu = Create(DesignPlatform.Windows);

		menu.ShowWork(Running("DEMO-151"), new TimeSpan(1, 25, 0));
		Headers(menu.Menu).Take(3).Should().Equal("TrayStopTicket(DEMO-151, 1:25)", "-", "TrayNewEntry");

		var stop = menu.Menu.Items[0];
		menu.ShowWork(Running("DEMO-151"), new TimeSpan(1, 26, 0));
		menu.Menu.Items[0].Should().BeSameAs(stop, "a new minute changes the header, not the items of an open menu");
		((NativeMenuItem)stop).Header.Should().Be("TrayStopTicket(DEMO-151, 1:26)");

		menu.ShowWork(null, TimeSpan.Zero);
		Headers(menu.Menu)[0].Should().Be("TrayNewEntry");
	});

	[Fact]
	public void StopHeader_WithoutATicket_SaysWork()
	{
		TrayMenu.StopHeader(Localization().Object, Running(null), TimeSpan.FromMinutes(7))
			.Should().Be("TrayStopWorkRunning(0:07)");
	}

	[Theory]
	[InlineData(0, 0, 0)]
	[InlineData(6, 6, 0)]
	[InlineData(7, 5, 2)]
	public void SplitFavorites_KeepsSixInTheMenu_AndPutsTheRestBehindTheLastPlace(int count, int direct, int more)
	{
		var (inMenu, rest) = TrayMenu.SplitFavorites(Favorites(count));

		inMenu.Should().HaveCount(direct);
		rest.Should().HaveCount(more);
	}

	[Fact]
	public Task SevenFavorites_ShowFive_AndMoreFavoritesWithTheRest() => UiThread.Dispatch(() =>
	{
		var clicks = new List<string>();
		var menu = Create(DesignPlatform.Windows, clicks);
		var favorites = Favorites(7);
		favorites[2].ShowAsTemplate = true;

		menu.ShowFavorites(favorites);

		Headers(menu.Menu).Should().Equal(
			"TrayNewEntry", "TrayOpenPanel", "OpenWorkTracker",
			"-", "F1", "F2", "TrayFavoriteTemplate(F3)", "F4", "F5", "TrayMoreFavorites",
			"-", "MenuSettings", "QuitWorkTracker");
		var more = (NativeMenuItem)menu.Menu.Items[9];
		Headers(more.Menu!).Should().Equal("F6", "F7");

		((INativeMenuItemExporterEventsImplBridge)more.Menu!.Items[1]).RaiseClicked();
		clicks.Should().Equal("favorite F7");
	});

	[Fact]
	public Task SixFavorites_AreAllInTheMenu() => UiThread.Dispatch(() =>
	{
		var menu = Create(DesignPlatform.Windows);

		menu.ShowFavorites(Favorites(6));

		Headers(menu.Menu).Should().NotContain("TrayMoreFavorites");
		Headers(menu.Menu).Should().Contain("F6");
	});

	[Fact]
	public Task TheItems_DoWhatTheySay() => UiThread.Dispatch(() =>
	{
		var clicks = new List<string>();
		var menu = Create(DesignPlatform.Windows, clicks);
		menu.ShowWork(Running("DEMO-1"), TimeSpan.Zero);

		foreach (var item in menu.Menu.Items.OfType<NativeMenuItem>())
		{
			((INativeMenuItemExporterEventsImplBridge)item).RaiseClicked();
		}

		clicks.Should().Equal("stop", "new", "panel", "window", "settings", "quit");
	});

	[Fact]
	public Task Windows_ShowsTheShortcutOfANewEntry() => UiThread.Dispatch(() =>
	{
		var menu = Create(DesignPlatform.Windows);

		menu.ShowGlobalShortcut(GlobalShortcutAction.NewWorkEntry, "Ctrl+Alt+K");
		Item(menu, "TrayNewEntry").Gesture.Should().Be(new KeyGesture(Key.K, KeyModifiers.Control | KeyModifiers.Alt));
		Item(menu, "OpenWorkTracker").Gesture.Should().BeNull("showing the window has no shortcut");

		menu.ShowGlobalShortcut(GlobalShortcutAction.NewWorkEntry, null);
		Item(menu, "TrayNewEntry").Gesture.Should().BeNull("no shortcut is registered");
	});

	[Fact]
	public Task Windows_ShowsTheShortcutOfTheWindow() => UiThread.Dispatch(() =>
	{
		var menu = Create(DesignPlatform.Windows);

		menu.ShowGlobalShortcut(GlobalShortcutAction.ShowMainWindow, "Ctrl+Alt+O");

		Item(menu, "OpenWorkTracker").Gesture.Should().Be(new KeyGesture(Key.O, KeyModifiers.Control | KeyModifiers.Alt));
		Item(menu, "TrayNewEntry").Gesture.Should().BeNull();
	});

	private static NativeMenuItem Item(TrayMenu menu, string header)
		=> menu.Menu.Items.OfType<NativeMenuItem>().Single(item => item.Header == header);

	[Fact]
	public Task Linux_HasNoPanel_AndNoShortcut() => UiThread.Dispatch(() =>
	{
		var menu = Create(DesignPlatform.Linux);

		menu.ShowGlobalShortcut(GlobalShortcutAction.NewWorkEntry, "Ctrl+Shift+W");
		menu.ShowGlobalShortcut(GlobalShortcutAction.ShowMainWindow, "Ctrl+Alt+O");

		Headers(menu.Menu).Should().NotContain("TrayOpenPanel");
		Item(menu, "TrayNewEntry").Gesture.Should().BeNull("the desktop may bind the global shortcut to another key");
		Item(menu, "OpenWorkTracker").Gesture.Should().BeNull();
	});

	[Theory]
	[InlineData("star", false)]
	[InlineData("stop", false)]
	[InlineData("plus", true)]
	[InlineData("power", true)]
	[InlineData("settings", true)]
	public void Linux_IconsAreGrey_ButTheStarAndStop(string symbol, bool grey)
	{
		(TrayMenu.LinuxColor(symbol) == Color.FromRgb(0x80, 0x80, 0x80)).Should().Be(grey);
	}

	[Theory]
	[InlineData("star", "FavoriteStar")]
	[InlineData("stop", "StopIcon")]
	[InlineData("plus", "TextPrimary")]
	[InlineData("template", "TextPrimary")]
	public void Windows_IconsTakeTheTextColor_ButTheStarAndStop(string symbol, string token)
	{
		TrayMenu.WindowsColorToken(symbol).Should().Be(token);
	}

	[Fact]
	public Task Windows_DrawsTheIconsAgain_WhenTheThemeChanges() => UiThread.Dispatch(() =>
	{
		var app = global::Avalonia.Application.Current!;
		var before = app.RequestedThemeVariant;
		try
		{
			app.RequestedThemeVariant = ThemeVariant.Light;
			var menu = Create(DesignPlatform.Windows);
			var item = (NativeMenuItem)menu.Menu.Items[0];
			var light = item.Icon;

			app.RequestedThemeVariant = ThemeVariant.Dark;
			menu.RefreshIcons(1);

			item.Icon.Should().NotBeNull().And.NotBeSameAs(light);
		}
		finally
		{
			app.RequestedThemeVariant = before;
		}
	});

	/// <summary>
	/// The item shows the bitmap at its 16-point icon, pixel for pixel at the scaling of the screen; a
	/// bitmap of a higher DPI it would show only in part, enlarged. The test session draws with a stub,
	/// so what is drawn can be looked at only in the running app.
	/// </summary>
	[Fact]
	public Task TheIcons_HaveThePixelsOfTheScaling_At96Dpi() => UiThread.Dispatch(() =>
	{
		var menu = Create(DesignPlatform.Linux);
		var item = (NativeMenuItem)menu.Menu.Items[^1];

		menu.RefreshIcons(1.5);

		item.Icon!.PixelSize.Should().Be(new PixelSize(24, 24));
		item.Icon.Dpi.Should().Be(new Vector(96, 96));
	});
}
