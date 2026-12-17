using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Moq;
using WorkTracker.Application.Common;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.Tests.ViewModels;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Domain.Entities;
using WorkTracker.Tests.Common.Builders;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The flyout of the notification area over a real main view model, in the window that hosts it on Windows.
/// </summary>
public class TrayFlyoutSmokeTests
{
	private static DateTime LocalNow => MainViewModelHarness.LocalNow;

	private static WorkEntry Finished(int id, string ticket, string description, double hoursAgo) =>
		new WorkEntryBuilder().WithId(id).WithTicketId(ticket).WithDescription(description)
			.WithTimes(LocalNow.AddHours(-hoursAgo - 1), LocalNow.AddHours(-hoursAgo)).Build();

	private static (TrayFlyoutWindow Window, TrayPanel Panel) Open(MainViewModel viewModel)
	{
		var window = new TrayFlyoutWindow { DataContext = viewModel };
		window.Open();
		Dispatcher.UIThread.RunJobs();
		return (window, window.GetVisualDescendants().OfType<TrayPanel>().Single());
	}

	private static bool IsShown(TrayPanel panel, string name) => panel.FindControl<Control>(name)!.IsEffectivelyVisible;

	[Fact]
	public Task Flyout_WithWorkRunning_ShowsTheRunningWorkAndTheListsThatHaveItems() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(Finished(1, "DEMO-151", "Prototype", 1));
		harness.AppSettings.FavoriteWorkItems = [new FavoriteWorkItem { Name = "Daily standup", Description = "Daily standup" }];
		var work = new WorkEntryBuilder().WithId(2).WithTicketId("DEMO-148").WithDescription("Merge request")
			.WithStartTime(LocalNow.AddMinutes(-42)).Active().Build();
		harness.WorklogState.SetupGet(s => s.IsWorking).Returns(true);
		harness.WorklogState.SetupGet(s => s.CurrentWork).Returns(work);
		using var viewModel = harness.CreateViewModel();

		var (window, panel) = Open(viewModel);
		try
		{
			window.IsVisible.Should().BeTrue();
			IsShown(panel, "RunningCard").Should().BeTrue();
			IsShown(panel, "IdleCard").Should().BeFalse();
			IsShown(panel, "RunningDay").Should().BeTrue("today has work");
			panel.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text)
				.Should().Contain(["DEMO-148", "Merge request", "0:42:00", "Daily standup", "Prototype"]);
			IsShown(panel, "PomodoroRow").Should().BeFalse("Pomodoro is not enabled");
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Flyout_WithNothingRunning_ShowsTodaysTotalAndHidesTheEmptyLists() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.AppSettings.Pomodoro = new PomodoroSettings { Enabled = true };
		using var viewModel = harness.CreateViewModel();

		var (window, panel) = Open(viewModel);
		try
		{
			IsShown(panel, "RunningCard").Should().BeFalse();
			IsShown(panel, "IdleCard").Should().BeTrue();
			IsShown(panel, "RecentWorkList").Should().BeFalse();
			IsShown(panel, "IdleDay").Should().BeFalse("today has no work");
			IsShown(panel, "IdleGoal").Should().BeFalse();
			panel.GetVisualDescendants().OfType<ItemsControl>().Where(list => list.IsEffectivelyVisible)
				.Should().BeEmpty("there are neither favorites nor finished work");
			IsShown(panel, "PomodoroRow").Should().BeTrue();
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Flyout_WithNothingRunning_ShowsTodayOnALineAndWhatIsLeftOfTheTarget() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(Finished(1, "DEMO-151", "Prototype", 1));
		using var viewModel = harness.CreateViewModel();

		var (window, panel) = Open(viewModel);
		try
		{
			IsShown(panel, "IdleDay").Should().BeTrue();
			IsShown(panel, "IdleGoal").Should().BeTrue();
			panel.FindControl<TextBlock>("IdleGoal")!.Text.Should().Be(" · DailyGoalRemaining");
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Open_PutsTheFocusInTheQuickStartField_AndEnterStartsTheWork() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.WorklogState
			.Setup(s => s.StartTrackingAsync("PROJ-1", "Something", It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(new WorkEntryBuilder().Active().Build()));
		using var viewModel = harness.CreateViewModel();

		var (window, panel) = Open(viewModel);
		try
		{
			var input = panel.FindControl<TextBox>("WorkInput")!;
			window.FocusManager!.GetFocusedElement().Should().BeSameAs(input);

			window.KeyTextInput("PROJ-1 Something");
			window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
			Dispatcher.UIThread.RunJobs();

			harness.WorklogState.Verify(s => s.StartTrackingAsync("PROJ-1", "Something", It.IsAny<CancellationToken>()), Times.Once);
			window.IsVisible.Should().BeTrue("starting work keeps the flyout open");
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Flyout_WithMoreFavoritesThanTheScreenHolds_StaysOnTheScreenWithItsFooter() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.AppSettings.FavoriteWorkItems = Enumerable.Range(1, 80)
			.Select(i => new FavoriteWorkItem { Name = $"Favorite {i}", Description = $"Favorite {i}" })
			.ToList();
		using var viewModel = harness.CreateViewModel();

		var (window, panel) = Open(viewModel);
		try
		{
			var screen = window.Screens.ScreenFromWindow(window)!;
			window.Bounds.Height.Should().BeLessThanOrEqualTo(screen.WorkingArea.Height / screen.Scaling);

			var footer = panel.GetVisualDescendants().OfType<Border>()
				.Single(border => (border.Classes.Contains("trayFooter") || border.Classes.Contains("trayMenu")) && border.IsEffectivelyVisible);
			var footerBottom = footer.TranslatePoint(new Point(0, footer.Bounds.Height), window)!.Value.Y;
			footerBottom.Should().BeLessThanOrEqualTo(window.Bounds.Height);
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Escape_ClosesTheFlyout() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var viewModel = harness.CreateViewModel();

		var (window, _) = Open(viewModel);
		try
		{
			window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

			window.IsVisible.Should().BeFalse();
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Toggle_ClosesAnOpenFlyout() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var viewModel = harness.CreateViewModel();

		var (window, _) = Open(viewModel);
		try
		{
			window.Toggle();

			window.IsVisible.Should().BeFalse();
		}
		finally
		{
			window.Close();
		}
	});

	/// <summary>
	/// The footer of the platform the tests run on: icons on Windows and Linux, menu rows on macOS.
	/// </summary>
	[Fact]
	public Task FooterButtons_OfferEveryActionOnce_AndAskTheHostForIt() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var viewModel = harness.CreateViewModel();
		var (window, panel) = Open(viewModel);
		var requested = new List<TrayPanelAction>();
		panel.ActionRequested += (_, action) => requested.Add(action);

		try
		{
			foreach (var button in panel.GetVisualDescendants().OfType<Button>().Where(b => b.Tag is TrayPanelAction && b.IsEffectivelyVisible))
			{
				button.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
			}

			requested.Should().BeEquivalentTo(Enum.GetValues<TrayPanelAction>());
		}
		finally
		{
			window.Close();
		}
	});

	[Theory]
	[InlineData(Key.O, TrayPanelAction.OpenMainWindow)]
	[InlineData(Key.OemComma, TrayPanelAction.Settings)]
	public Task CommandShortcut_AsksTheHostForItsAction(Key key, TrayPanelAction expected) => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var viewModel = harness.CreateViewModel();
		var (window, panel) = Open(viewModel);
		var requested = new List<TrayPanelAction>();
		panel.ActionRequested += (_, action) => requested.Add(action);

		try
		{
			window.KeyPress(key, RawInputModifiers.Meta, PhysicalKey.None, null);

			requested.Should().Equal(expected);
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task OpenBelow_PutsThePanelBelowTheMenuBarItem() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var viewModel = harness.CreateViewModel();
		var window = new TrayFlyoutWindow { DataContext = viewModel };
		var screen = window.Screens.Primary!;
		var item = new PixelRect(screen.WorkingArea.X + screen.WorkingArea.Width / 2, screen.Bounds.Y, 30, 24);

		window.OpenBelow(item);
		Dispatcher.UIThread.RunJobs();
		try
		{
			window.IsVisible.Should().BeTrue();
			window.Position.Should().Be(TrayFlyoutPlacement.PlaceBelow(item, screen.WorkingArea, window.Width));
			window.FocusManager!.GetFocusedElement().Should().BeSameAs(window.TrayContent.FindControl<TextBox>("WorkInput"));
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task ToggleBelow_ClosesAnOpenPanel_AndDoesNotReopenRightAway() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var viewModel = harness.CreateViewModel();
		var window = new TrayFlyoutWindow { DataContext = viewModel };
		window.ToggleBelow(null);
		Dispatcher.UIThread.RunJobs();
		try
		{
			window.IsVisible.Should().BeTrue("the first click opens it");

			window.ToggleBelow(null);
			window.IsVisible.Should().BeFalse("the second click closes it");

			window.ToggleBelow(null);
			window.IsVisible.Should().BeFalse("a click right after a close is the one that closed it");
		}
		finally
		{
			window.Close();
		}
	});

	[Theory]
	[InlineData(DesignPlatform.Windows, TrayIconClickBehavior.OpenPanel, false, TrayIconClickBehavior.OpenPanel)]
	[InlineData(DesignPlatform.Windows, TrayIconClickBehavior.OpenPanel, true, TrayIconClickBehavior.OpenPanel)]
	[InlineData(DesignPlatform.Windows, TrayIconClickBehavior.OpenWindow, false, TrayIconClickBehavior.OpenWindow)]
	[InlineData(DesignPlatform.Windows, TrayIconClickBehavior.OpenWindow, true, TrayIconClickBehavior.OpenWindow)]
	[InlineData(DesignPlatform.MacOS, TrayIconClickBehavior.OpenPanel, false, TrayIconClickBehavior.OpenPanel)]
	[InlineData(DesignPlatform.MacOS, TrayIconClickBehavior.OpenPanel, true, TrayIconClickBehavior.OpenWindow)]
	[InlineData(DesignPlatform.MacOS, TrayIconClickBehavior.OpenWindow, false, TrayIconClickBehavior.OpenWindow)]
	[InlineData(DesignPlatform.MacOS, TrayIconClickBehavior.OpenWindow, true, TrayIconClickBehavior.OpenPanel)]
	[InlineData(DesignPlatform.Linux, TrayIconClickBehavior.OpenPanel, false, TrayIconClickBehavior.OpenWindow)]
	[InlineData(DesignPlatform.Linux, TrayIconClickBehavior.OpenPanel, true, TrayIconClickBehavior.OpenWindow)]
	[InlineData(DesignPlatform.Linux, TrayIconClickBehavior.OpenWindow, false, TrayIconClickBehavior.OpenWindow)]
	[InlineData(DesignPlatform.Linux, TrayIconClickBehavior.OpenWindow, true, TrayIconClickBehavior.OpenWindow)]
	public void TrayIconClick_OpensWhatIsSet_TheOtherWithOptionOnMacOS_AndTheWindowOnLinux(
		DesignPlatform platform, TrayIconClickBehavior setting, bool optionHeld, TrayIconClickBehavior expected)
	{
		TrayIconServiceBase.ClickOpens(platform, setting, optionHeld).Should().Be(expected);
	}

	[Theory]
	[InlineData(DesignPlatform.Windows)]
	[InlineData(DesignPlatform.MacOS)]
	public void TrayIconClick_WithAnUnknownStoredValue_OpensThePanel(DesignPlatform platform)
	{
		TrayIconServiceBase.ClickOpens(platform, (TrayIconClickBehavior)7, optionHeld: false).Should().Be(TrayIconClickBehavior.OpenPanel);
	}

	[Fact]
	public Task FooterButtonTooltips_OpenAboveTheButtons() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var viewModel = harness.CreateViewModel();

		var (window, panel) = Open(viewModel);
		try
		{
			// The footer with these buttons is the Windows look; on macOS the panel has rows of a menu instead
			foreach (var button in panel.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("trayAction") && b.IsEffectivelyVisible))
			{
				ToolTip.SetIsOpen(button, true);
				Dispatcher.UIThread.RunJobs();

				var tip = (ToolTip)button.GetValue(TooltipControlProperty)!;
				var tipBottom = tip.PointToScreen(new Point(0, tip.Bounds.Height)).Y;
				var buttonTop = button.PointToScreen(new Point(0, 0)).Y;
				tipBottom.Should().BeLessThanOrEqualTo(buttonTop, "the tooltip of {0} must not cover the buttons", ToolTip.GetTip(button));

				ToolTip.SetIsOpen(button, false);
				Dispatcher.UIThread.RunJobs();
			}
		}
		finally
		{
			window.Close();
		}
	});

	/// <summary>
	/// The tooltip control Avalonia creates for a control, which it keeps in an internal attached property.
	/// </summary>
	private static AvaloniaProperty TooltipControlProperty =>
		(AvaloniaProperty)typeof(ToolTip).GetField("ToolTipProperty", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;

	[Theory]
	[InlineData(DesignPlatform.Windows, typeof(TrayIconService))]
	[InlineData(DesignPlatform.Linux, typeof(TrayIconService))]
	[InlineData(DesignPlatform.MacOS, typeof(MenuBarIconService))]
	public void TrayIconService_IsTheMenuBarItemOnlyOnMacOS(DesignPlatform platform, Type expected)
	{
		App.TrayIconServiceType(platform).Should().Be(expected);
	}
}
