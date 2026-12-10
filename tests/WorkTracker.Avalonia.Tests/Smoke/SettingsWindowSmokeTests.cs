using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Tests.Common.Helpers;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The pages, the navigation between them and the plugin cards live in the view and its styles,
/// so these render the real SettingsWindow.
/// </summary>
[Collection("LocalizationTests")]
public class SettingsWindowSmokeTests
{
	private static readonly string[] NavItems = ["NavGeneral", "NavFavorites", "NavPomodoro", "NavPlugins", "NavAbout"];

	/// <summary>
	/// The window over a real view model whose orchestrator records what it is asked to store.
	/// </summary>
	private sealed class Context
	{
		public Mock<ISettingsOrchestrator> Orchestrator { get; } = new();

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
				.Callback(() => Stored.Add("settings"))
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
			var settingsService = new Mock<ISettingsService>();
			settingsService.SetupGet(s => s.Settings).Returns(settings);

			return new SettingsViewModel(
				Orchestrator.Object,
				settingsService.Object,
				NullLogger<SettingsViewModel>.Instance,
				new Mock<IAutostartManager>().Object,
				localization,
				new Mock<IAppearanceService>().Object);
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

	private static TextBox WorkMinutesBox(SettingsWindow window)
	{
		window.FindControl<ListBoxItem>("NavPomodoro")!.IsSelected = true;
		window.UpdateLayout();
		return window.GetVisualDescendants().OfType<TextBox>().First(box => box.Classes.Contains("number") && box.IsEffectivelyVisible);
	}

	private static ApplicationSettings PomodoroEnabled() => new() { Pomodoro = new PomodoroSettings { Enabled = true, WorkMinutes = 25 } };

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
	public Task Escape_ClosesTheWindow() => InWindow((window, _) =>
	{
		var closed = false;
		window.Closed += (_, _) => closed = true;
		window.FindControl<ListBoxItem>("NavGeneral")!.Focus(NavigationMethod.Tab);

		window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

		closed.Should().BeTrue();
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
	public Task ExpandingAPluginCard_SelectsItsPlugin_AndCollapsesTheOthers() => InWindow((window, viewModel) =>
	{
		window.FindControl<ListBoxItem>("NavPlugins")!.IsSelected = true;
		window.UpdateLayout();
		var cards = window.GetVisualDescendants().OfType<Expander>().ToList();
		cards.Should().HaveCount(2);

		cards[1].IsExpanded = true;

		viewModel.Plugins.SelectedItem.Should().BeSameAs(viewModel.Plugins.Items[1], "Apply and Test connection act on the expanded card");

		cards[0].IsExpanded = true;

		viewModel.Plugins.SelectedItem.Should().BeSameAs(viewModel.Plugins.Items[0]);
		cards[1].IsExpanded.Should().BeFalse("only the selected card is expanded");
	});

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
	public Task ClosingTheWindow_StoresTheNumberBeingTyped() => InWindow((window, viewModel) =>
	{
		var box = WorkMinutesBox(window);
		box.Focus(NavigationMethod.Tab);
		box.Text = "40";
		viewModel.Pomodoro.WorkMinutes.Should().Be(25, "the box stores its value when it loses focus");

		window.Close();

		viewModel.Pomodoro.WorkMinutes.Should().Be(40);
	}, PomodoroEnabled());

	[Fact]
	public Task Escape_AfterTypingANumber_StoresIt() => InWindow((window, viewModel) =>
	{
		var box = WorkMinutesBox(window);
		box.Focus(NavigationMethod.Tab);
		box.Text = "40";
		viewModel.Pomodoro.WorkMinutes.Should().Be(25, "the box stores its value when it loses focus");
		window.FindControl<ListBoxItem>("NavPomodoro")!.Focus(NavigationMethod.Tab);

		window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

		viewModel.Pomodoro.WorkMinutes.Should().Be(40);
	}, PomodoroEnabled());

	[Fact]
	public Task RefusedSwitch_OfACollapsedCard_ShowsWhy() => InWindow((window, viewModel, context) =>
	{
		context.Orchestrator
			.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(["Url is required"]);
		window.FindControl<ListBoxItem>("NavPlugins")!.IsSelected = true;
		window.UpdateLayout();
		var card = window.GetVisualDescendants().OfType<Expander>().Last();
		card.IsExpanded.Should().BeFalse();

		viewModel.Plugins.Items[1].IsEnabled = true;
		window.UpdateLayout();

		viewModel.Plugins.Items[1].IsEnabled.Should().BeFalse("the switch goes back");
		card.GetVisualDescendants().OfType<TextBlock>()
			.Should().Contain(text => text.IsEffectivelyVisible && text.Text != null && text.Text.Contains("Url is required"));
	});
}
