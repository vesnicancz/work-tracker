using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Application;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Tests.Common.Helpers;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The pages and the navigation between them live in the view and its styles, so these render the
/// real SettingsWindow. The Plugins page has tests of its own.
/// </summary>
[Collection("LocalizationTests")]
public class SettingsWindowSmokeTests
{
	private static readonly string[] NavItems = ["NavGeneral", "NavFavorites", "NavPomodoro", "NavPlugins", "NavAbout"];

	[Theory]
	[InlineData(Key.W, KeyModifiers.Meta, DesignPlatform.MacOS, true)]
	[InlineData(Key.W, KeyModifiers.Control, DesignPlatform.MacOS, false)]
	[InlineData(Key.W, KeyModifiers.None, DesignPlatform.MacOS, false)]
	[InlineData(Key.W, KeyModifiers.Meta, DesignPlatform.Windows, false)]
	[InlineData(Key.W, KeyModifiers.Meta, DesignPlatform.Linux, false)]
	public void CommandW_ClosesTheWindow_OnlyOnMacOS(Key key, KeyModifiers modifiers, DesignPlatform platform, bool expected)
	{
		SettingsWindow.IsMacCloseKey(key, modifiers, platform).Should().Be(expected);
	}

	[Theory]
	[InlineData(DesignPlatform.Windows, true)]
	[InlineData(DesignPlatform.Linux, true)]
	[InlineData(DesignPlatform.MacOS, false)]
	public void Escape_ClosesTheWindow_ExceptOnMacOS(DesignPlatform platform, bool expected)
	{
		SettingsWindow.EscapeClosesWindow(platform).Should().Be(expected);
	}

	/// <summary>
	/// The window over a real view model whose orchestrator records what it is asked to store.
	/// </summary>
	private sealed class Context
	{
		public Mock<ISettingsOrchestrator> Orchestrator { get; } = new();

		public Mock<IClipboardService> Clipboard { get; } = new();
		public Mock<IFileManagerService> FileManager { get; } = new();
		public Mock<IHotkeyService> Hotkeys { get; } = new();
		public Mock<ISettingsService> Settings { get; } = new();

		/// <summary>
		/// Every setting, autostart change and plugin the view model asked to store, in order.
		/// </summary>
		public List<string> Stored { get; } = new();

		public Context()
		{
			Orchestrator.Setup(o => o.LoadPlugins()).Returns(
			[
				new PluginSettingsEntry(MockPluginFactory.CreatePlugin("first", "First").Object, false, new Dictionary<string, string>()),
				new PluginSettingsEntry(MockPluginFactory.CreatePlugin("second", "Second").Object, false, new Dictionary<string, string>())
			]);
			Orchestrator
				.Setup(o => o.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
				.Callback((Action<ApplicationSettings> change, CancellationToken _) =>
				{
					// As the real settings do: the view model shows its lists as they are stored after a save
					Stored.Add("settings");
					change(Settings.Object.Settings);
				})
				.Returns(Task.CompletedTask);
			Orchestrator
				.Setup(o => o.SetAutostartAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
				.Callback(() => Stored.Add("autostart"))
				.Returns(Task.CompletedTask);
			Orchestrator
				.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
				.Callback(() => Stored.Add("plugin"))
				.ReturnsAsync([]);
		}

		public SettingsViewModel CreateViewModel(ILocalizationService localization, ApplicationSettings settings)
		{
			Settings.SetupGet(s => s.Settings).Returns(settings);
			var uiDispatcher = new Mock<IUiDispatcher>();
			uiDispatcher.Setup(d => d.Post(It.IsAny<Action>())).Callback((Action action) => action());

			return new SettingsViewModel(
				Orchestrator.Object,
				Settings.Object,
				NullLogger<SettingsViewModel>.Instance,
				new Mock<IAutostartManager>().Object,
				localization,
				new Mock<IAppearanceService>().Object,
				Clipboard.Object,
				TimeProvider.System,
				FileManager.Object,
				new DatabaseLocation("worktracker.db"),
				Hotkeys.Object,
				uiDispatcher.Object);
		}
	}

	private static Task InWindow(Action<SettingsWindow, SettingsViewModel> body, ApplicationSettings? settings = null) =>
		InWindow((window, viewModel, _) => body(window, viewModel), settings);

	private static Task InWindow(Action<SettingsWindow, SettingsViewModel, Context> body, ApplicationSettings? settings = null) => UiThread.Dispatch(() =>
	{
		var originalInstance = LocalizationService.Instance;
		var localization = new LocalizationService(CultureInfo.CurrentUICulture);
		LocalizationService.SetInstance(localization);
		localization.ApplyLanguage("en");

		var context = new Context();
		var viewModel = context.CreateViewModel(localization, settings ?? new ApplicationSettings());
		var window = new SettingsWindow { DataContext = viewModel };
		window.Show();
		window.UpdateLayout();

		try
		{
			body(window, viewModel, context);
		}
		finally
		{
			window.Close();
			LocalizationService.SetInstance(originalInstance ?? new LocalizationService(CultureInfo.CurrentUICulture));
		}
	});

	[Fact]
	public Task TicketRules_AppearOnceAPluginSuggestsWork_AndListTheRules() => InWindow((window, viewModel, context) =>
	{
		var nav = window.FindControl<ListBoxItem>("NavTicketRules")!;
		nav.IsVisible.Should().BeFalse("no plugin suggests work yet");

		context.Orchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(true);
		viewModel.Plugins.Items[0].IsEnabled = true;
		nav.IsVisible.Should().BeTrue();

		nav.IsSelected = true;
		window.UpdateLayout();
		var list = window.FindControl<ListBox>("TicketRulesList")!;
		IEnumerable<string?> RowTexts(int index) => global::Avalonia.VisualTree.VisualExtensions
			.GetVisualDescendants(list.ContainerFromIndex(index)!)
			.OfType<TextBlock>()
			.Where(text => text.IsEffectivelyVisible)
			.Select(text => text.Text);

		RowTexts(0).Should().Equal("contains", "Standup", "ARCH-42");
		RowTexts(1).Should().Equal("equals", "New Core status", "ITO-55");

		// The page goes when the last plugin that suggests work is turned off
		context.Orchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(false);
		viewModel.Plugins.Items[0].IsEnabled = false;
		nav.IsVisible.Should().BeFalse();
		nav.IsSelected.Should().BeFalse();
		window.FindControl<ListBoxItem>("NavPlugins")!.IsSelected.Should().BeTrue();
	}, new ApplicationSettings
	{
		TicketRules =
		[
			new TicketRule { Match = TicketRuleMatch.Contains, Text = "Standup", TicketId = "ARCH-42" },
			new TicketRule { Match = TicketRuleMatch.Exact, Text = "New Core status", TicketId = "ITO-55" }
		]
	});

	[Fact]
	public Task GlobalShortcut_TakesTheKeysPressedAfterChange() => InWindow((window, viewModel, context) =>
	{
		context.Hotkeys.SetupGet(h => h.CanChange).Returns(true);
		context.Hotkeys.Setup(h => h.TryChange(It.IsAny<GlobalShortcutAction>(), It.IsAny<string?>())).Returns(GlobalShortcutChange.Changed);
		viewModel.ShowWindowShortcut.ChangeCommand.Execute(null);

		// A modifier alone waits for the key
		window.KeyPress(Key.LeftCtrl, RawInputModifiers.Control, PhysicalKey.ControlLeft, null);
		window.KeyPress(Key.K, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.K, null);
		Dispatcher.UIThread.RunJobs();

		var change = context.Hotkeys.Invocations.Should().ContainSingle(i => i.Method.Name == nameof(IHotkeyService.TryChange)).Subject;
		change.Arguments[0].Should().Be(GlobalShortcutAction.ShowMainWindow);
		GlobalShortcut.TryParse(change.Arguments[1] as string).Should().Be(new KeyGesture(Key.K, KeyModifiers.Control | KeyModifiers.Alt));
		viewModel.ShowWindowShortcut.IsRecording.Should().BeFalse();
	});

	/// <summary>
	/// Backspace alone while waiting takes the shortcut away; with modifiers it is keys like any other.
	/// </summary>
	[Fact]
	public Task GlobalShortcut_BackspaceWhileWaiting_TakesItAway() => InWindow((window, viewModel, context) =>
	{
		context.Hotkeys.SetupGet(h => h.CanChange).Returns(true);
		context.Hotkeys.Setup(h => h.TryChange(It.IsAny<GlobalShortcutAction>(), It.IsAny<string?>())).Returns(GlobalShortcutChange.Changed);
		viewModel.NewEntryShortcut.ChangeCommand.Execute(null);

		window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
		Dispatcher.UIThread.RunJobs();

		context.Hotkeys.Verify(h => h.TryChange(GlobalShortcutAction.NewWorkEntry, null), Times.Once);
		viewModel.NewEntryShortcut.IsRecording.Should().BeFalse();
	});

	/// <summary>
	/// Esc while waiting for the keys keeps the shortcut it was, and leaves the window open.
	/// </summary>
	[Fact]
	public Task GlobalShortcut_EscWhileWaiting_KeepsTheWindowOpen() => InWindow((window, viewModel, context) =>
	{
		context.Hotkeys.SetupGet(h => h.CanChange).Returns(true);
		viewModel.NewEntryShortcut.ChangeCommand.Execute(null);

		window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
		Dispatcher.UIThread.RunJobs();

		viewModel.NewEntryShortcut.IsRecording.Should().BeFalse();
		window.IsVisible.Should().BeTrue();
		context.Hotkeys.Verify(h => h.Register(), Times.Once);
	});

	/// <summary>
	/// On another page nothing shows that a shortcut waits for keys, and a Backspace in a text box
	/// there would take the shortcut away.
	/// </summary>
	[Fact]
	public Task GlobalShortcut_AnotherPageWhileWaiting_KeepsTheShortcut_AndLeavesTheKeysToThePage() => InWindow((window, viewModel, context) =>
	{
		context.Hotkeys.SetupGet(h => h.CanChange).Returns(true);
		viewModel.NewEntryShortcut.ChangeCommand.Execute(null);

		var box = WorkMinutesBox(window);
		box.Focus(NavigationMethod.Tab);
		box.CaretIndex = box.Text!.Length;
		window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
		Dispatcher.UIThread.RunJobs();

		Assert.False(viewModel.NewEntryShortcut.IsRecording);
		Assert.Equal("2", box.Text);
		context.Hotkeys.Verify(h => h.Register(), Times.Once);
		context.Hotkeys.Verify(h => h.TryChange(It.IsAny<GlobalShortcutAction>(), It.IsAny<string?>()), Times.Never);
	}, PomodoroEnabled());

	private static NumericUpDown NumberBox(SettingsWindow window, string nameKey)
	{
		window.FindControl<ListBoxItem>("NavPomodoro")!.IsSelected = true;
		window.UpdateLayout();
		return window.GetVisualDescendants().OfType<NumericUpDown>()
			.Single(box => AutomationProperties.GetName(box) == LocalizationService.Instance[nameKey]);
	}

	/// <summary>
	/// The text box inside the work minutes box, where the user types.
	/// </summary>
	private static TextBox WorkMinutesBox(SettingsWindow window) =>
		NumberBox(window, "PomodoroWorkMinutes").GetVisualDescendants().OfType<TextBox>().Single();

	private static ApplicationSettings PomodoroEnabled() => new()
	{
		Pomodoro = new PomodoroSettings { Enabled = true, WorkMinutes = 25, ShortBreakMinutes = 5, LongBreakMinutes = 15, PomodorosBeforeLongBreak = 4 }
	};

	private static List<ScrollViewer> VisiblePages(SettingsWindow window) =>
		window.GetVisualDescendants().OfType<ScrollViewer>()
			.Where(page => page.IsEffectivelyVisible && page.GetVisualParent() is Panel { Name: null } && page.FindAncestorOfType<ScrollViewer>() is null)
			.ToList();

	[Fact]
	public Task EachNavigationItem_ShowsItsOwnPage() => InWindow((window, _) =>
	{
		var shown = new List<ScrollViewer>();
		foreach (var name in NavItems)
		{
			window.FindControl<ListBoxItem>(name)!.IsSelected = true;
			window.UpdateLayout();

			var visible = VisiblePages(window);
			visible.Should().ContainSingle($"selecting {name} shows one page");
			shown.Add(visible[0]);
		}

		shown.Should().OnlyHaveUniqueItems("every item has a page of its own");
	});

	[Fact]
	public Task ArrowKeys_InTheNavigation_SwitchThePage() => InWindow((window, _) =>
	{
		var general = window.FindControl<ListBoxItem>("NavGeneral")!;
		general.Focus(NavigationMethod.Tab);

		// The navigation is a column on Windows and Linux and a row of tabs on macOS
		var (key, physicalKey) = OperatingSystem.IsMacOS() ? (Key.Right, PhysicalKey.ArrowRight) : (Key.Down, PhysicalKey.ArrowDown);
		window.KeyPress(key, RawInputModifiers.None, physicalKey, null);

		window.FindControl<ListBoxItem>("NavFavorites")!.IsSelected.Should().BeTrue();
	});

	[Fact]
	public Task Escape_ClosesTheWindow_OfThePlatform() => InWindow((window, _) =>
	{
		var closed = false;
		window.Closed += (_, _) => closed = true;
		window.FindControl<ListBoxItem>("NavGeneral")!.Focus(NavigationMethod.Tab);

		window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

		closed.Should().Be(SettingsWindow.EscapeClosesWindow(PlatformDesign.Current));
	});

	private static ComboBox DropDown(SettingsWindow window, string nameKey) =>
		window.GetVisualDescendants().OfType<ComboBox>()
			.Single(c => AutomationProperties.GetName(c) == LocalizationService.Instance[nameKey]);

	[Fact]
	public Task CloseWindowBehavior_IsTheChoiceOfTheDropDown() => InWindow((window, viewModel) =>
	{
		var dropDown = DropDown(window, "CloseWindowAction");
		dropDown.SelectedIndex.Should().Be(1, "the stored behavior is to exit");

		dropDown.SelectedIndex = 0;

		viewModel.CloseWindowBehavior.Should().Be(CloseWindowBehavior.MinimizeToTray);
	}, new ApplicationSettings { CloseWindowBehavior = CloseWindowBehavior.ExitApplication });

	[Fact]
	public Task DailyTarget_TypedHours_AreMovedToTheNearestHalfHour() => InWindow((window, viewModel) =>
	{
		var box = window.GetVisualDescendants().OfType<TextBox>()
			.Single(b => AutomationProperties.GetName(b) == LocalizationService.Instance["DailyTarget"]);
		box.IsEffectivelyVisible.Should().BeTrue();
		box.Text.Should().Be("7.5");

		box.Focus(NavigationMethod.Tab);
		box.Text = "6.3";
		window.FindControl<ListBoxItem>("NavGeneral")!.Focus(NavigationMethod.Tab);

		viewModel.DailyTargetHours.Should().Be(6.5);
		box.Text.Should().Be("6.5");
	}, new ApplicationSettings { DailyTargetHours = 7.5 });

	[Fact]
	public Task ShowDailyTarget_IsTheSwitchInTheWorkGroup() => InWindow((window, viewModel) =>
	{
		var toggle = window.GetVisualDescendants().OfType<ToggleSwitch>()
			.Single(t => AutomationProperties.GetName(t) == LocalizationService.Instance["ShowDailyTarget"]);
		toggle.IsEffectivelyVisible.Should().BeTrue();
		toggle.IsChecked.Should().BeFalse("the stored setting hides the target");

		toggle.IsChecked = true;

		viewModel.ShowDailyTarget.Should().BeTrue();
	}, new ApplicationSettings { ShowDailyTarget = false });

	[Fact]
	public Task TrayIconClickBehavior_IsTheChoiceOfTheDropDown() => InWindow((window, viewModel) =>
	{
		var dropDown = DropDown(window, "TrayIconClick");
		dropDown.SelectedIndex.Should().Be(1, "the stored click opens the window");

		dropDown.SelectedIndex = 0;

		viewModel.TrayIconClickBehavior.Should().Be(TrayIconClickBehavior.OpenPanel);
	}, new ApplicationSettings { TrayIconClickBehavior = TrayIconClickBehavior.OpenWindow });

	[Fact]
	public Task Opening_StoresNothing() => InWindow((_, _, context) =>
	{
		context.Stored.Should().BeEmpty("showing the stored values is no change");
	});

	[Fact]
	public Task Escape_InATextBox_KeepsTheWindowOpen() => InWindow((window, _) =>
	{
		var closed = false;
		window.Closed += (_, _) => closed = true;
		WorkMinutesBox(window).Focus(NavigationMethod.Tab);

		window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

		closed.Should().BeFalse("Esc must not drop what is being typed");
	}, PomodoroEnabled());

	[Fact]
	public Task TypingANumber_StoresItAtOnce() => InWindow((window, viewModel, context) =>
	{
		var box = WorkMinutesBox(window);
		box.Focus(NavigationMethod.Tab);

		box.Text = "40";

		viewModel.Pomodoro.WorkMinutes.Should().Be(40, "the preview of the cycle follows the box as it is typed");
		viewModel.Pomodoro.Cycle.Total.Should().Be(TimeSpan.FromMinutes(4 * 40 + 3 * 5 + 15));
		context.Stored.Should().Contain("settings");
	}, PomodoroEnabled());

	[Fact]
	public Task TypingANumberOutOfRange_StoresTheNearestAllowed() => InWindow((window, viewModel) =>
	{
		var box = WorkMinutesBox(window);
		box.Focus(NavigationMethod.Tab);

		box.Text = "0";

		viewModel.Pomodoro.WorkMinutes.Should().Be(PomodoroSettings.MinMinutes);
	}, PomodoroEnabled());

	[Theory]
	[InlineData("PomodoroWorkMinutes", PomodoroSettings.MinMinutes, PomodoroSettings.MaxMinutes)]
	[InlineData("PomodoroShortBreakMinutes", PomodoroSettings.MinMinutes, PomodoroSettings.MaxMinutes)]
	[InlineData("PomodoroLongBreakMinutes", PomodoroSettings.MinMinutes, PomodoroSettings.MaxMinutes)]
	[InlineData("PomodorosBeforeLongBreak", PomodoroSettings.MinPomodoros, PomodoroSettings.MaxPomodoros)]
	public Task PomodoroNumberBoxes_HaveTheLimitsOfTheViewModel(string nameKey, int minimum, int maximum) => InWindow((window, _) =>
	{
		var box = NumberBox(window, nameKey);

		box.Minimum.Should().Be(minimum);
		box.Maximum.Should().Be(maximum);
		box.Increment.Should().Be(1);
	}, PomodoroEnabled());

	[Fact]
	public Task SwitchingPomodoroOff_DisablesItsGroups() => InWindow((window, viewModel) =>
	{
		var box = NumberBox(window, "PomodoroWorkMinutes");
		box.IsEffectivelyEnabled.Should().BeTrue();

		viewModel.Pomodoro.Enabled = false;

		box.IsEffectivelyEnabled.Should().BeFalse();
	}, PomodoroEnabled());

	[Theory]
	[InlineData("NavGeneral")]
	[InlineData("NavPomodoro")]
	[InlineData("NavAbout")]
	public Task SettingDescriptions_ShowOnEveryLook(string page) => InWindow((window, _) =>
	{
		window.FindControl<ListBoxItem>(page)!.IsSelected = true;
		window.UpdateLayout();
		Descriptions(window).Should().NotBeEmpty().And.OnlyContain(text => text.IsEffectivelyVisible);

		ApplyTheOtherLook(window);

		Descriptions(window).Should().OnlyContain(text => text.IsEffectivelyVisible);
	});

	/// <summary>
	/// On macOS the title of the page is in the middle of the window, not of the room right of the
	/// window buttons that the title bars of other windows keep free.
	/// </summary>
	[Fact]
	public Task MacTitle_IsInTheMiddleOfTheWindow()
	{
		Assert.SkipUnless(RunsTheMacLook, "The look of another platform cannot show what the running one hides.");

		return InWindow((window, _) =>
		{
			var title = window.GetLogicalDescendants().OfType<WindowTitleBar>()
				.Single(bar => bar.Classes.Contains("macOnly"))
				.GetLogicalDescendants().OfType<TextBlock>().Single();
			var left = title.TranslatePoint(new Point(0, 0), window)!.Value.X;

			(left + title.Bounds.Width / 2).Should().BeApproximately(window.Bounds.Width / 2, 1);
		});
	}

	private static bool RunsTheMacLook => PlatformDesign.Current == DesignPlatform.MacOS;

	/// <summary>
	/// The other look on top: whichever one runs, each hides the parts of the other platform.
	/// </summary>
	private static void ApplyTheOtherLook(SettingsWindow window)
	{
		var otherLook = RunsTheMacLook ? "Windows" : "MacOS";
		var styles = new Uri($"avares://WorkTracker.Avalonia/Resources/Platforms/{otherLook}/Styles.axaml");
		window.Styles.Add(new StyleInclude(styles) { Source = styles });
		window.UpdateLayout();
	}

	private static List<TextBlock> Descriptions(SettingsWindow window) =>
		VisiblePages(window).Single().GetVisualDescendants().OfType<TextBlock>()
			.Where(text => text.Classes.Contains("settingDescription") && text.FindAncestorOfType<Border>() is { IsEffectivelyVisible: true })
			.ToList();

	private static ApplicationSettings ThreeFavorites() => new()
	{
		FavoriteWorkItems =
		[
			new FavoriteWorkItem { Name = "First", TicketId = "A-1" },
			new FavoriteWorkItem { Name = "Second" },
			new FavoriteWorkItem { Name = "Third", ShowAsTemplate = true }
		]
	};

	private static ListBox FavoritesList(SettingsWindow window)
	{
		window.FindControl<ListBoxItem>("NavFavorites")!.IsSelected = true;
		window.UpdateLayout();
		return window.FindControl<ListBox>("FavoritesList")!;
	}

	private static IEnumerable<string> Names(SettingsViewModel viewModel) => viewModel.Favorites.Items.Select(item => item.Name);

	/// <summary>
	/// A point on a row of the list in the window's coordinates, <paramref name="fraction"/> of the way down the row.
	/// </summary>
	private static Point OnRow(SettingsWindow window, ListBox list, int index, double fraction)
	{
		var row = list.ContainerFromIndex(index)!;
		return row.TranslatePoint(new Point(40, row.Bounds.Height * fraction), window)!.Value;
	}

	private static void PressMoveKey(SettingsWindow window, Key key)
	{
		var physicalKey = key == Key.Up ? PhysicalKey.ArrowUp : PhysicalKey.ArrowDown;
		window.KeyPress(key, (RawInputModifiers)ListReorder.MoveModifiers, physicalKey, null);
	}

	[Fact]
	public Task FavoritesChangedElsewhere_ShowInTheList_WhichKeepsItsSelectionAndTheOpenForm() => InWindow((window, viewModel, context) =>
	{
		var list = FavoritesList(window);
		list.SelectedIndex = 1;
		viewModel.Favorites.EditingName = "Being renamed";
		var settings = context.Settings.Object.Settings;

		settings.FavoriteWorkItems.Insert(0, new FavoriteWorkItem { Name = "Added elsewhere" });
		context.Settings.Raise(s => s.SettingsChanged += null, context.Settings.Object, EventArgs.Empty);
		window.UpdateLayout();

		Names(viewModel).Should().Equal("Added elsewhere", "First", "Second", "Third");
		list.ItemCount.Should().Be(4);
		list.SelectedIndex.Should().Be(2);
		list.SelectedItem.Should().BeSameAs(viewModel.Favorites.SelectedItem);
		viewModel.Favorites.IsEditFormVisible.Should().BeTrue();
		viewModel.Favorites.EditingName.Should().Be("Being renamed");
	}, ThreeFavorites());

	[Fact]
	public Task TicketRuleFromAWorkEntry_OpensTheSettingsOnItsRuleOverTheForm_WhichLooksAtThePluginsWhenTheyClose() => UiThread.Dispatch(async () =>
	{
		var originalInstance = LocalizationService.Instance;
		var localization = new LocalizationService(CultureInfo.CurrentUICulture);
		LocalizationService.SetInstance(localization);
		var context = new Context();
		context.Orchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(true);
		var suggestions = new Mock<IWorkSuggestionOrchestrator>();
		suggestions.SetupGet(s => s.HasSuggestionPlugins).Returns(true);
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var accessor = new Mock<IMainWindowAccessor>();
		accessor.SetupGet(a => a.MainWindow).Returns(mainWindow);

		DialogService? dialogs = null;
		var services = new ServiceCollection();
		services.AddSingleton(Mock.Of<IWorkEntryEditOrchestrator>());
		services.AddSingleton(suggestions.Object);
		services.AddSingleton<IDialogService>(_ => dialogs!);
		services.AddSingleton<ILocalizationService>(localization);
		services.AddSingleton(TimeProvider.System);
		services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
		services.AddTransient<WorkEntryEditViewModel>();
		services.AddTransient(_ => context.CreateViewModel(localization, new ApplicationSettings()));
		dialogs = new DialogService(
			services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), accessor.Object, NullLogger<DialogService>.Instance);
		var closings = 0;
		dialogs.SettingsClosed += (_, _) => closings++;

		try
		{
			var formShown = dialogs.ShowNewWorkEntryDialogAsync("MO-9", "Standup 12. 1.");
			var form = (WorkEntryEditViewModel)dialogs.OpenWorkEntryForm!.DataContext!;
			var offers = new List<string?>();
			form.PropertyChanged += (_, e) => offers.Add(e.PropertyName);

			form.CreateTicketRuleCommand.Execute(null);
			Dispatcher.UIThread.RunJobs();

			var settings = (PlatformDesign.Current == DesignPlatform.MacOS ? dialogs.OpenSettings : mainWindow.OwnedWindows.OfType<SettingsWindow>().Single())!;
			settings.FindControl<ListBoxItem>("NavTicketRules")!.IsSelected.Should().BeTrue();
			var rules = ((SettingsViewModel)settings.DataContext!).TicketRules;
			(rules.IsAdding, rules.EditingText, rules.EditingTicket).Should().Be((true, "Standup 12. 1.", "MO-9"));
			mainWindow.DialogHost.IsOpen.Should().BeTrue("the form of the entry stays open behind");
			closings.Should().Be(0);

			// Asked for again with another description, the open settings take it
			form.Description = "Standup";
			form.CreateTicketRuleCommand.Execute(null);
			rules.EditingText.Should().Be("Standup");

			settings.Close();
			Dispatcher.UIThread.RunJobs();

			closings.Should().Be(1);
			offers.Should().Contain(nameof(WorkEntryEditViewModel.OffersTicketRule));
			formShown.IsCompleted.Should().BeFalse();

			form.CancelCommand.Execute(null);
			await formShown;
		}
		finally
		{
			mainWindow.Close();
			LocalizationService.SetInstance(originalInstance);
		}
	});

	[Fact]
	public Task ShowNewTicketRule_WithoutAPluginThatSuggestsWork_LeavesThePageHidden() => InWindow((window, viewModel) =>
	{
		window.ShowNewTicketRule("Standup", "MO-9");
		Dispatcher.UIThread.RunJobs();

		window.FindControl<ListBoxItem>("NavTicketRules")!.IsSelected.Should().BeFalse();
		viewModel.TicketRules.IsAdding.Should().BeFalse();
	});

	[Fact]
	public Task ShowNewTicketRule_TurnsToTheRulesWithTheFormFilledIn_AndTheTextToShorten() => InWindow((window, viewModel, context) =>
	{
		context.Orchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(true);
		viewModel.Plugins.Items[0].IsEnabled = true;

		window.ShowNewTicketRule("Standup 12. 1.", "MO-9");
		Dispatcher.UIThread.RunJobs();

		window.FindControl<ListBoxItem>("NavTicketRules")!.IsSelected.Should().BeTrue();
		var text = window.FindControl<TextBox>("TicketRuleText")!;
		text.IsEffectivelyVisible.Should().BeTrue();
		text.Text.Should().Be("Standup 12. 1.");
		text.IsFocused.Should().BeTrue();
		text.SelectedText.Should().Be("Standup 12. 1.");
		viewModel.TicketRules.EditingTicket.Should().Be("MO-9");
		viewModel.TicketRules.Items.Should().HaveCount(1, "nothing is stored until the user saves the rule");
	}, new ApplicationSettings
	{
		TicketRules = [new TicketRule { Match = TicketRuleMatch.Contains, Text = "Standup", TicketId = "ARCH-42" }]
	});

	[Fact]
	public Task ChoosingInASegmentedControl_LeavesThePageWhereItIsScrolled() => InWindow((window, viewModel) =>
	{
		var page = window.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Content is StackPanel panel && panel.Classes.Contains("settingsPage"));
		page.Extent.Height.Should().BeGreaterThan(page.Viewport.Height, "the page has to scroll for this to show anything");
		// The controls of the macOS look, which the running one may hide
		var choices = page.GetVisualDescendants().OfType<ListBox>().Where(list => list.Classes.Contains("macOnly")).ToList();
		choices.Should().NotBeEmpty();
		foreach (var list in choices)
		{
			list.IsVisible = true;
		}

		window.UpdateLayout();

		viewModel.Appearance.SelectedMode = viewModel.Appearance.AvailableModes.First(mode => mode != viewModel.Appearance.SelectedMode);
		viewModel.Appearance.SelectedAccentColor = viewModel.Appearance.AvailableAccentColors.First(color => color != viewModel.Appearance.SelectedAccentColor);
		Dispatcher.UIThread.RunJobs();
		window.UpdateLayout();

		page.Offset.Y.Should().Be(0, "a choice the user did not make with the control, as when the window opens, must not scroll to it");
	});

	[Fact]
	public Task SavingATicketRuleAsItIs_KeepsItsRowSelected() => InWindow((window, viewModel, context) =>
	{
		context.Orchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(true);
		viewModel.Plugins.Items[0].IsEnabled = true;
		window.FindControl<ListBoxItem>("NavTicketRules")!.IsSelected = true;
		window.UpdateLayout();
		var list = window.FindControl<ListBox>("TicketRulesList")!;
		list.SelectedIndex = 0;

		viewModel.TicketRules.SaveCommand.Execute(null);
		window.UpdateLayout();

		list.SelectedIndex.Should().Be(0);
		viewModel.TicketRules.IsEditFormVisible.Should().BeTrue();
	}, new ApplicationSettings
	{
		TicketRules = [new TicketRule { Match = TicketRuleMatch.Contains, Text = "Standup", TicketId = "ARCH-42" }]
	});

	[Fact]
	public Task TicketRulesChangedElsewhere_ShowInTheList_WhichKeepsItsSelection() => InWindow((window, viewModel, context) =>
	{
		context.Orchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(true);
		viewModel.Plugins.Items[0].IsEnabled = true;
		window.FindControl<ListBoxItem>("NavTicketRules")!.IsSelected = true;
		window.UpdateLayout();
		var list = window.FindControl<ListBox>("TicketRulesList")!;
		list.SelectedIndex = 0;
		var settings = context.Settings.Object.Settings;

		// The selected rule stays as it is, so the one selected after equals the one selected before
		settings.TicketRules.Insert(0, new TicketRule { Match = TicketRuleMatch.Exact, Text = "Added elsewhere", TicketId = "MO-1" });
		context.Settings.Raise(s => s.SettingsChanged += null, context.Settings.Object, EventArgs.Empty);
		window.UpdateLayout();

		list.ItemCount.Should().Be(2);
		list.SelectedIndex.Should().Be(1);
		viewModel.TicketRules.SelectedItem!.Text.Should().Be("Standup");
		viewModel.TicketRules.IsEditFormVisible.Should().BeTrue();
	}, new ApplicationSettings
	{
		TicketRules = [new TicketRule { Match = TicketRuleMatch.Contains, Text = "Standup", TicketId = "ARCH-42" }]
	});

	[Fact]
	public Task DraggingARow_MovesItWhereTheLineShows_AndStoresTheList() => InWindow((window, viewModel, context) =>
	{
		var list = FavoritesList(window);
		var first = viewModel.Favorites.Items[0];
		var start = OnRow(window, list, 0, 0.5);

		window.MouseDown(start, MouseButton.Left);
		window.MouseMove(start + new Vector(0, 10));
		window.MouseMove(OnRow(window, list, 2, 0.8));
		window.MouseUp(OnRow(window, list, 2, 0.8), MouseButton.Left);

		Names(viewModel).Should().Equal("Second", "Third", "First");
		viewModel.Favorites.SelectedItem.Should().BeSameAs(first, "the dragged row stays selected");
		list.SelectedIndex.Should().Be(2);
		context.Stored.Should().Contain("settings");
	}, ThreeFavorites());

	[Fact]
	public Task FavoritesChangedElsewhere_DuringADrag_CancelIt() => InWindow((window, viewModel) =>
	{
		var list = FavoritesList(window);
		var start = OnRow(window, list, 0, 0.5);

		window.MouseDown(start, MouseButton.Left);
		window.MouseMove(start + new Vector(0, 10));
		var stored = viewModel.Favorites.Items.ToList();
		stored.Insert(0, new FavoriteWorkItem { Name = "Added elsewhere" });
		viewModel.Favorites.Refresh(stored);
		Dispatcher.UIThread.RunJobs();
		window.MouseMove(OnRow(window, list, 3, 0.8));
		window.MouseUp(OnRow(window, list, 3, 0.8), MouseButton.Left);

		Names(viewModel).Should().Equal(["Added elsewhere", "First", "Second", "Third"], "the row under the pointer is not the one that was pressed");
	}, ThreeFavorites());

	[Fact]
	public Task DraggingARowUp_PutsItAboveTheRowItIsDroppedOnTheTopHalfOf() => InWindow((window, viewModel) =>
	{
		var list = FavoritesList(window);
		var start = OnRow(window, list, 2, 0.5);

		window.MouseDown(start, MouseButton.Left);
		window.MouseMove(start - new Vector(0, 10));
		window.MouseMove(OnRow(window, list, 1, 0.2));
		window.MouseUp(OnRow(window, list, 1, 0.2), MouseButton.Left);

		Names(viewModel).Should().Equal("First", "Third", "Second");
	}, ThreeFavorites());

	[Fact]
	public Task DraggingARow_ShowsNoLineWhereItWouldStayInPlace() => InWindow((window, _) =>
	{
		var list = FavoritesList(window);
		var start = OnRow(window, list, 1, 0.5);
		bool LineShown() => global::Avalonia.Controls.Primitives.AdornerLayer.GetAdornerLayer(list)!.Children
			.Any(child => child.Classes.Contains("dropIndicator"));

		window.MouseDown(start, MouseButton.Left);
		window.MouseMove(OnRow(window, list, 1, 0.9));
		LineShown().Should().BeFalse("above its own row the item stays where it is");

		window.MouseMove(OnRow(window, list, 2, 0.2));
		LineShown().Should().BeFalse("right below its own row too");

		window.MouseMove(OnRow(window, list, 2, 0.8));
		LineShown().Should().BeTrue();

		window.MouseMove(OnRow(window, list, 0, 0.8));
		LineShown().Should().BeFalse("back at its own upper edge");

		window.MouseMove(OnRow(window, list, 0, 0.2));
		LineShown().Should().BeTrue();
		window.MouseUp(OnRow(window, list, 0, 0.2), MouseButton.Left);
	}, ThreeFavorites());

	[Fact]
	public Task Escape_DuringADrag_CancelsIt_AndKeepsTheWindowOpen() => InWindow((window, viewModel, context) =>
	{
		var closed = false;
		window.Closed += (_, _) => closed = true;
		var list = FavoritesList(window);
		var start = OnRow(window, list, 0, 0.5);

		window.MouseDown(start, MouseButton.Left);
		window.MouseMove(OnRow(window, list, 2, 0.8));
		window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
		window.MouseUp(OnRow(window, list, 2, 0.8), MouseButton.Left);

		Names(viewModel).Should().Equal("First", "Second", "Third");
		closed.Should().BeFalse("Esc ends the drag first");
		context.Stored.Should().BeEmpty();
	}, ThreeFavorites());

	[Fact]
	public Task ClickingARow_SelectsIt_WithoutAMove() => InWindow((window, viewModel, context) =>
	{
		var list = FavoritesList(window);
		var point = OnRow(window, list, 1, 0.5);

		window.MouseDown(point, MouseButton.Left);
		window.MouseMove(point + new Vector(1, 1));
		window.MouseUp(point + new Vector(1, 1), MouseButton.Left);

		Names(viewModel).Should().Equal("First", "Second", "Third");
		viewModel.Favorites.SelectedItem.Should().BeSameAs(viewModel.Favorites.Items[1]);
		context.Stored.Should().BeEmpty();
	}, ThreeFavorites());

	[Fact]
	public Task MoveShortcut_MovesTheSelectedRow_AndStopsAtTheEnds() => InWindow((window, viewModel) =>
	{
		var list = FavoritesList(window);
		viewModel.Favorites.SelectedItem = viewModel.Favorites.Items[0];
		window.UpdateLayout();
		list.ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);

		PressMoveKey(window, Key.Up);
		Names(viewModel).Should().Equal(["First", "Second", "Third"], "the first row cannot go higher");
		list.SelectedIndex.Should().Be(0, "the shortcut is not a plain arrow that moves the selection");

		PressMoveKey(window, Key.Down);
		PressMoveKey(window, Key.Down);
		Names(viewModel).Should().Equal("Second", "Third", "First");

		PressMoveKey(window, Key.Down);
		Names(viewModel).Should().Equal(["Second", "Third", "First"], "the last row cannot go lower");
		viewModel.Favorites.SelectedItem!.Name.Should().Be("First");
		list.SelectedIndex.Should().Be(2);
	}, ThreeFavorites());

	[Fact]
	public Task Favorites_WithoutASelection_ShowNoForm() => InWindow((window, _) =>
	{
		var list = FavoritesList(window);

		list.IsEffectivelyVisible.Should().BeTrue();
		EmptyNote(window).IsEffectivelyVisible.Should().BeFalse();
		FavoriteForm(window).IsEffectivelyVisible.Should().BeFalse("there is nothing to edit");
	}, ThreeFavorites());

	[Fact]
	public Task Favorites_WhenEmpty_SayIt_AndCanStillAdd() => InWindow((window, viewModel) =>
	{
		var list = FavoritesList(window);

		list.IsEffectivelyVisible.Should().BeFalse();
		EmptyNote(window).IsEffectivelyVisible.Should().BeTrue();
		FavoriteForm(window).IsEffectivelyVisible.Should().BeFalse();
		viewModel.Favorites.AddCommand.CanExecute(null).Should().BeTrue();
	});

	[Fact]
	public Task Favorites_SelectedRow_IsEditedInTheFormBelow() => InWindow((window, viewModel) =>
	{
		FavoritesList(window);
		viewModel.Favorites.SelectedItem = viewModel.Favorites.Items[2];
		window.UpdateLayout();

		FavoriteForm(window).IsEffectivelyVisible.Should().BeTrue();
		var title = string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["EditFavoriteTitle"], "Third");
		VisiblePages(window).Single().GetVisualDescendants().OfType<TextBlock>()
			.Should().Contain(text => text.IsEffectivelyVisible && text.Text == title);
	}, ThreeFavorites());

	private static TextBlock EmptyNote(SettingsWindow window) =>
		window.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains("listEmpty"));

	private static StackPanel FavoriteForm(SettingsWindow window) =>
		window.GetVisualDescendants().OfType<StackPanel>().Single(panel => panel.Classes.Contains("favoriteEditor"));

	private static ScrollViewer AboutPage(SettingsWindow window)
	{
		window.FindControl<ListBoxItem>("NavAbout")!.IsSelected = true;
		window.UpdateLayout();
		return VisiblePages(window).Single();
	}

	[Fact]
	public Task About_Links_OpenTheProjectPages() => InWindow((window, viewModel) =>
	{
		var page = AboutPage(window);

		page.GetVisualDescendants().OfType<HyperlinkButton>()
			.Where(link => link.IsEffectivelyVisible && link.NavigateUri != null)
			.Select(link => link.NavigateUri)
			.Should().Equal(AboutInfo.AuthorUri, AboutInfo.UserGuideUri,viewModel.About.ReleaseNotesUri, viewModel.About.ReportBugUri, AboutInfo.RepositoryUri);
	});

	[Fact]
	public Task About_Open_ShowsTheDataFolderInTheFileManager() => InWindow((window, _, context) =>
	{
		var page = AboutPage(window);
		var open = page.GetVisualDescendants().OfType<Button>().First(button => button.IsEffectivelyVisible
			&& button.CommandParameter is DataLocation);
		var center = open.TranslatePoint(new Point(open.Bounds.Width / 2, open.Bounds.Height / 2), window)!.Value;

		window.MouseDown(center, MouseButton.Left);
		window.MouseUp(center, MouseButton.Left);

		context.FileManager.Verify(f => f.Reveal(WorkTrackerPaths.AppDataDirectory), Times.Once);
	});

	[Fact]
	public Task About_Licenses_OpenInADialog_AndEscapeClosesOnlyTheDialog() => InWindow((window, _, _) =>
	{
		var page = AboutPage(window);
		var row = page.GetVisualDescendants().OfType<Button>().Single(button => button.IsEffectivelyVisible
			&& button.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == LocalizationService.Instance["ThirdPartyLicenses"]));
		row.BringIntoView();
		window.UpdateLayout();
		var center = row.TranslatePoint(new Point(row.Bounds.Width / 2, row.Bounds.Height / 2), window)!.Value;

		window.MouseDown(center, MouseButton.Left);
		window.MouseUp(center, MouseButton.Left);
		window.UpdateLayout();

		var host = window.GetVisualDescendants().OfType<DialogHost>().Single();
		host.IsOpen.Should().BeTrue();
		var components = host.GetVisualDescendants().OfType<Expander>().ToList();
		components.Should().HaveCount(ThirdPartyNotices.Components.Count);

		// Opened, the header keeps its own look; the Fluent styles of a checked toggle paint no accent on it
		components[0].IsExpanded = true;
		window.UpdateLayout();
		components[0].GetVisualDescendants().OfType<SelectableTextBlock>().Should().ContainSingle(text => text.IsEffectivelyVisible);
		components[0].GetVisualDescendants().OfType<ToggleButton>().Single()
			.GetVisualDescendants().OfType<ContentPresenter>().Should().OnlyContain(presenter => presenter.Background == null);

		window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

		host.IsOpen.Should().BeFalse();
		window.IsVisible.Should().BeTrue();
	});

	[Fact]
	public Task About_License_OpensTheLicenseOfTheApplication() => InWindow((window, _, _) =>
	{
		var page = AboutPage(window);
		var link = page.GetVisualDescendants().OfType<HyperlinkButton>().Single(button => button.IsEffectivelyVisible
			&& Equals(button.Content, LocalizationService.Instance["MitLicense"]));
		var center = link.TranslatePoint(new Point(link.Bounds.Width / 2, link.Bounds.Height / 2), window)!.Value;

		window.MouseDown(center, MouseButton.Left);
		window.MouseUp(center, MouseButton.Left);
		window.UpdateLayout();

		var host = window.GetVisualDescendants().OfType<DialogHost>().Single();
		host.Content.Should().BeOfType<AppLicenseView>();
		host.GetVisualDescendants().OfType<SelectableTextBlock>().Single().Text.Should().Be(AboutInfo.LicenseText);
	});

	[Fact]
	public Task About_Copy_CopiesTheVersionLine_AndSaysSo() => InWindow((window, _, context) =>
	{
		context.Clipboard.Setup(c => c.SetTextAsync(It.IsAny<string>())).Returns(Task.CompletedTask);
		var page = AboutPage(window);
		var copy = page.GetVisualDescendants().OfType<Button>()
			.Single(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == LocalizationService.Instance["CopyVersionInfo"]);
		var center = copy.TranslatePoint(new Point(copy.Bounds.Width / 2, copy.Bounds.Height / 2), window)!.Value;

		window.MouseDown(center, MouseButton.Left);
		window.MouseUp(center, MouseButton.Left);
		window.UpdateLayout();

		context.Clipboard.Verify(c => c.SetTextAsync(AboutInfo.Current.CopyLine), Times.Once);
		copy.GetVisualDescendants().OfType<TextBlock>()
			.Where(text => text.IsEffectivelyVisible)
			.Should().ContainSingle().Which.Text.Should().Be(LocalizationService.Instance["Copied"]);
	});

	[Fact]
	public Task About_Copy_WhenTheClipboardFails_SaysSo() => InWindow((window, _, context) =>
	{
		context.Clipboard.Setup(c => c.SetTextAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("busy"));
		var page = AboutPage(window);
		var copy = page.GetVisualDescendants().OfType<Button>()
			.Single(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == LocalizationService.Instance["CopyVersionInfo"]);

		copy.Command!.Execute(null);
		window.UpdateLayout();

		copy.GetVisualDescendants().OfType<TextBlock>()
			.Where(text => text.IsEffectivelyVisible)
			.Should().ContainSingle().Which.Text.Should().Be(LocalizationService.Instance["CopyFailed"]);
	});
}
