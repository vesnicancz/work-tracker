using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Controls;
using Avalonia.Threading;
using WorkTracker.Avalonia.Tests.ViewModels;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Tests.Common.Builders;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Smoke;

public class WindowSmokeTests
{
	[Fact]
	public Task MainWindow_CanBeConstructedAndShown() => UiThread.Dispatch(() =>
	{
		var window = new MainWindow();

		window.Show();
		window.Close();
	});

	/// <summary>
	/// The tint behind the sidebar is as wide as the design says. A sidebar grown with a text in it
	/// would show strips without the tint on both sides.
	/// </summary>
	[Fact]
	public Task MainWindow_LongTextInTheSidebar_KeepsItsWidth() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		var window = new MainWindow();
		using var viewModel = harness.CreateViewModel();
		window.Initialize(viewModel, Mock.Of<ITrayIconService>(), harness.Settings.Object);
		viewModel.WorkInput = "PROJ-123 " + new string('x', 150);
		window.Show();

		try
		{
			Assert.True(window.TryFindResource("SidebarWidth", out var width));
			Assert.Equal(((GridLength)width!).Value, window.FindControl<Border>("ContentLayer")!.Bounds.X);
		}
		finally
		{
			window.Close();
		}
	});

	/// <summary>
	/// The ring of a focused field reaches 3 beyond it, and the scrolling part of the sidebar clips
	/// to its bounds.
	/// </summary>
	[Fact]
	public Task MainWindow_NewWorkField_HasRoomForItsFocusRing() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		var window = new MainWindow();
		using var viewModel = harness.CreateViewModel();
		window.Initialize(viewModel, Mock.Of<ITrayIconService>(), harness.Settings.Object);
		window.Show();

		try
		{
			var field = window.GetVisualDescendants().OfType<TextBox>().Single(box => box.Classes.Contains("workInput"));
			var scroller = field.FindAncestorOfType<ScrollViewer>()!;
			var left = field.TranslatePoint(default, scroller)!.Value.X;

			Assert.True(left >= 3, $"Only {left} on the left");
			var right = scroller.Bounds.Width - left - field.Bounds.Width;
			Assert.True(right >= 3, $"Only {right} on the right");
		}
		finally
		{
			window.Close();
		}
	});

	/// <summary>
	/// The window has a fixed size; on a small screen at a large scaling it would reach under the
	/// taskbar, so once open it is capped at the working area of its screen.
	/// </summary>
	[Fact]
	public Task MainWindow_OnceOpen_IsCappedAtTheWorkingAreaOfItsScreen() => UiThread.Dispatch(() =>
	{
		var window = new MainWindow();

		window.Show();
		try
		{
			var screen = window.Screens.ScreenFromWindow(window)!;
			window.MaxHeight.Should().BeLessThanOrEqualTo(screen.WorkingArea.Height / screen.Scaling);
			window.MaxWidth.Should().BeLessThanOrEqualTo(screen.WorkingArea.Width / screen.Scaling);
		}
		finally
		{
			window.Close();
		}
	});

	/// <summary>
	/// The menu of the notification area is the content of a frameless window of its own and draws
	/// its shadow into its margin; a context menu, the one of a text field, is not and keeps the
	/// Fluent look.
	/// </summary>
	[Fact]
	public Task TrayMenuStyle_TakesOnlyAMenuThatIsTheContentOfItsWindow() => UiThread.Dispatch(() =>
	{
		Assert.SkipWhen(PlatformDesign.Current == DesignPlatform.MacOS, "macOS draws the menu natively");
		var trayMenu = new MenuFlyoutPresenter();
		var otherMenu = new MenuFlyoutPresenter();
		var trayWindow = new Window { Content = trayMenu };
		var otherWindow = new Window { Content = new Panel { Children = { otherMenu } } };

		trayWindow.Show();
		otherWindow.Show();
		try
		{
			trayMenu.CornerRadius.Should().Be(new global::Avalonia.CornerRadius(8));
			trayMenu.Margin.Should().Be(new global::Avalonia.Thickness(8));
			otherMenu.Margin.Should().Be(default(global::Avalonia.Thickness));
		}
		finally
		{
			trayWindow.Close();
			otherWindow.Close();
		}
	});

	/// <summary>
	/// Runs <paramref name="body"/> once per theme variant and puts the application back on the
	/// variant it had, so one test cannot leak its variant into the next.
	/// </summary>
	private static void InEveryVariant(Action<ThemeVariant> body)
	{
		var app = global::Avalonia.Application.Current!;
		var original = app.RequestedThemeVariant;
		try
		{
			foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
			{
				app.RequestedThemeVariant = variant;
				body(variant);
			}
		}
		finally
		{
			app.RequestedThemeVariant = original;
		}
	}

	[Theory]
	[InlineData(PomodoroPhase.Work, "PomodoroWorkForeground", "PomodoroWorkFill")]
	[InlineData(PomodoroPhase.ShortBreak, "PomodoroBreakForeground", "SuccessFill")]
	[InlineData(PomodoroPhase.LongBreak, "PomodoroLongBreakForeground", "Accent")]
	[InlineData(PomodoroPhase.Idle, "TextPrimary", null)]
	public Task PomodoroCard_ShowsThePhaseAndTheRingInTheColorOfThePhase(PomodoroPhase phase, string foreground, string? ring) => UiThread.Dispatch(() =>
	{
		InEveryVariant(variant =>
		{
			var harness = new MainViewModelHarness();
			var window = new MainWindow();
			using var viewModel = harness.CreateViewModel();
			window.Initialize(viewModel, new Mock<ITrayIconService>().Object, harness.Settings.Object);
			window.Show();

			try
			{
				viewModel.Pomodoro.UpdatePhase(phase);

				window.FindControl<TextBlock>("PomodoroPhaseText")!.Foreground.Should().BeSameAs(FindBrush(window, foreground), $"in the {variant} variant");
				var stroke = window.FindControl<ProgressRing>("PomodoroRing")!.Stroke;
				if (ring == null)
				{
					stroke.Should().BeNull($"in the {variant} variant");
				}
				else
				{
					stroke.Should().BeSameAs(FindBrush(window, ring), $"in the {variant} variant");
				}
			}
			finally
			{
				window.Close();
			}
		});
	});

	[Fact]
	public Task PomodoroCard_VariantSwitch_FollowsTheNewVariant() => UiThread.Dispatch(() =>
	{
		var app = global::Avalonia.Application.Current!;
		var original = app.RequestedThemeVariant;
		var harness = new MainViewModelHarness();
		var window = new MainWindow();
		using var viewModel = harness.CreateViewModel();
		window.Initialize(viewModel, new Mock<ITrayIconService>().Object, harness.Settings.Object);
		window.Show();

		try
		{
			viewModel.Pomodoro.UpdatePhase(PomodoroPhase.Work);
			app.RequestedThemeVariant = ThemeVariant.Light;
			var phaseText = window.FindControl<TextBlock>("PomodoroPhaseText")!;
			var light = phaseText.Foreground;

			app.RequestedThemeVariant = ThemeVariant.Dark;

			phaseText.Foreground.Should().NotBeSameAs(light);
			phaseText.Foreground.Should().BeSameAs(FindBrush(window, "PomodoroWorkForeground"));
		}
		finally
		{
			window.Close();
			app.RequestedThemeVariant = original;
		}
	});

	private static MainWindow ShowWithEntries(params WorkTracker.Domain.Entities.WorkEntry[] entries)
	{
		var harness = new MainViewModelHarness();
		harness.Entries.AddRange(entries);
		var window = new MainWindow();
		window.Initialize(harness.CreateViewModel(), new Mock<ITrayIconService>().Object, harness.Settings.Object);
		window.Show();
		return window;
	}

	private static T Single<T>(MainWindow window, string className) where T : Control =>
		window.GetVisualDescendants().OfType<T>().Single(control => control.Classes.Contains(className));

	[Fact]
	public Task DayOverview_TargetReached_ShowsTheBadgeAndTheOvertimeInTheirColors() => UiThread.Dispatch(() =>
	{
		InEveryVariant(variant =>
		{
			var day = MainViewModelHarness.LocalNow.Date;
			var window = ShowWithEntries(new WorkEntryBuilder().WithId(1).WithTimes(day.AddHours(3), day.AddHours(11).AddMinutes(30)).Build());

			try
			{
				var badge = Single<Border>(window, "goalBadge");
				badge.IsEffectivelyVisible.Should().BeTrue();
				badge.Background.Should().BeSameAs(FindBrush(window, "AccentTint"), $"in the {variant} variant");
				var overtime = Single<TextBlock>(window, "overtime");
				overtime.IsEffectivelyVisible.Should().BeTrue();
				overtime.Foreground.Should().BeSameAs(FindBrush(window, "OvertimeText"), $"in the {variant} variant");
				Single<ProgressBar>(window, "dailyGoal").IsVisible.Should().BeFalse();
				window.FindControl<DayTimeline>("Timeline")!.GoalLabel.Should().NotBeNullOrEmpty();
			}
			finally
			{
				window.Close();
			}
		});
	});

	[Fact]
	public Task DayOverview_TargetNotReached_ShowsTheProgress() => UiThread.Dispatch(() =>
	{
		var day = MainViewModelHarness.LocalNow.Date;
		var window = ShowWithEntries(new WorkEntryBuilder().WithId(1).WithTimes(day.AddHours(8), day.AddHours(11)).Build());

		try
		{
			var progress = Single<ProgressBar>(window, "dailyGoal");
			progress.IsEffectivelyVisible.Should().BeTrue();
			progress.Value.Should().BeApproximately(3.0 / 8, 1e-9);
			Single<Border>(window, "goalBadge").IsVisible.Should().BeFalse();
			window.FindControl<DayTimeline>("Timeline")!.GoalLabel.Should().BeNull("nothing runs, so there is no moment to mark");
		}
		finally
		{
			window.Close();
		}
	});

	private static object? FindBrush(MainWindow window, string key)
	{
		window.TryFindResource(key, window.ActualThemeVariant, out var brush).Should().BeTrue($"{key} should exist");
		return brush;
	}

	/// <summary>
	/// With StartMinimized the window is wired up but never shown on Linux and macOS, because
	/// mapping and immediately unmapping a toplevel leaves a stale task manager entry. Everything
	/// Initialize touches has to work on a window that has no mapped surface yet.
	/// </summary>
	[Fact]
	public Task MainWindow_Initialize_SucceedsOnAWindowThatWasNeverShown() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.AppSettings.StartMinimized = true;
		var tray = new Mock<ITrayIconService>();

		var window = new MainWindow();
		using var viewModel = harness.CreateViewModel();

		window.Initialize(viewModel, tray.Object, harness.Settings.Object);

		try
		{
			window.IsVisible.Should().BeFalse();
			window.FindControl<Grid>("StartupSidebar")!.IsVisible.Should().BeFalse();
			window.FindControl<Border>("StartupContent")!.IsVisible.Should().BeFalse();
			window.FindControl<Grid>("Sidebar")!.IsVisible.Should().BeTrue();
			window.FindControl<Border>("ContentLayer")!.IsVisible.Should().BeTrue();
			window.FindControl<StackPanel>("NotificationHost").Should().NotBeNull();
			window.DataContext.Should().BeSameAs(viewModel);
			tray.Verify(t => t.Initialize(), Times.Once);
			tray.Verify(t => t.Show(), Times.Once);
		}
		finally
		{
			window.Close();
		}
	});

	/// <summary>
	/// Starting minimized pauses the timer, so the first show — which now happens only when the user
	/// opens the window from the tray — has to resume it.
	/// </summary>
	[Fact]
	public Task MainWindow_FirstShowAfterInitialize_ResumesTimer() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.AppSettings.StartMinimized = true;
		harness.WorklogState.SetupGet(w => w.IsWorking).Returns(true);
		harness.WorklogState.SetupGet(w => w.CurrentWork)
			.Returns(new WorkEntryBuilder().WithId(1).WithStartTime(MainViewModelHarness.LocalNow.AddHours(-1)).Build());

		var window = new MainWindow();
		using var viewModel = harness.CreateViewModel();
		window.Initialize(viewModel, new Mock<ITrayIconService>().Object, harness.Settings.Object);

		viewModel.ElapsedTime.Should().Be("0:00:00", "starting minimized pauses the timer");

		window.Show();

		try
		{
			viewModel.ElapsedTime.Should().Be("1:00:00");
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task MainWindow_ClosingWithMinimizeToTray_CancelsTheCloseAndHides() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.AppSettings.CloseWindowBehavior = CloseWindowBehavior.MinimizeToTray;
		var tray = new Mock<ITrayIconService>();

		var window = new MainWindow();
		using var viewModel = harness.CreateViewModel();
		window.Initialize(viewModel, tray.Object, harness.Settings.Object);
		window.Show();

		window.Close();

		window.IsVisible.Should().BeFalse();
		tray.Verify(t => t.Show(), Times.AtLeastOnce);

		// The window was hidden, not closed — it can be shown again.
		window.Show();
		window.IsVisible.Should().BeTrue();

		harness.AppSettings.CloseWindowBehavior = CloseWindowBehavior.ExitApplication;
		window.Close();
	});

	/// <summary>
	/// Clicking the tray icon hides the window instead of minimizing it, so nothing is left behind in
	/// the task bar.
	/// </summary>
	[Fact]
	public Task MainWindow_HideToTray_HidesTheWindowAndPausesTheTimer() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.WorklogState.SetupGet(w => w.IsWorking).Returns(true);
		harness.WorklogState.SetupGet(w => w.CurrentWork)
			.Returns(new WorkEntryBuilder().WithId(1).WithStartTime(MainViewModelHarness.LocalNow.AddHours(-1)).Build());
		var tray = new Mock<ITrayIconService>();

		var window = new MainWindow();
		using var viewModel = harness.CreateViewModel();
		window.Initialize(viewModel, tray.Object, harness.Settings.Object);
		window.Show();
		viewModel.ElapsedTime.Should().Be("1:00:00");

		window.HideToTray();

		window.IsVisible.Should().BeFalse();
		window.WindowState.Should().NotBe(WindowState.Minimized, "minimizing would leave a task bar entry");
		tray.Verify(t => t.Show(), Times.AtLeastOnce);

		// Showing it again resumes the display timer.
		window.Show();
		viewModel.ElapsedTime.Should().Be("1:00:00");
		window.Close();
	});

	/// <summary>
	/// A window hidden with its owner is gone for good, its ShowDialog ends without Closing or Closed.
	/// So a click on the tray icon and a close that goes to the tray bring the modal window forward.
	/// </summary>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task MainWindow_GoingToTheTrayUnderAModalWindow_BringsThatWindowForward(bool byClosing) => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.AppSettings.CloseWindowBehavior = CloseWindowBehavior.MinimizeToTray;
		var window = new MainWindow();
		using var viewModel = harness.CreateViewModel();
		window.Initialize(viewModel, Mock.Of<ITrayIconService>(), harness.Settings.Object);
		window.Show();
		var modal = new Window();
		var shown = modal.ShowDialog(window);
		Dispatcher.UIThread.RunJobs();
		var activated = 0;
		modal.Activated += (_, _) => activated++;

		try
		{
			if (byClosing)
			{
				window.Close();
			}
			else
			{
				window.HideToTray();
			}

			Dispatcher.UIThread.RunJobs();

			Assert.True(window.IsVisible);
			Assert.True(modal.IsVisible);
			Assert.False(shown.IsCompleted);
			Assert.Equal(1, activated);

			// Once it is closed, the window goes to the tray as always
			modal.Close();
			window.HideToTray();
			Assert.False(window.IsVisible);
		}
		finally
		{
			harness.AppSettings.CloseWindowBehavior = CloseWindowBehavior.ExitApplication;
			window.Close();
		}
	});

	[Theory]
	// Only a user-initiated close may be turned into a hide.
	[InlineData(WindowCloseReason.WindowClosing, CloseWindowBehavior.MinimizeToTray, true)]
	[InlineData(WindowCloseReason.WindowClosing, CloseWindowBehavior.ExitApplication, false)]
	// Cancelling these would abort the shutdown and block OS power-off on Linux.
	[InlineData(WindowCloseReason.ApplicationShutdown, CloseWindowBehavior.MinimizeToTray, false)]
	[InlineData(WindowCloseReason.OSShutdown, CloseWindowBehavior.MinimizeToTray, false)]
	[InlineData(WindowCloseReason.OwnerWindowClosing, CloseWindowBehavior.MinimizeToTray, false)]
	public void ShouldMinimizeToTray_OnlyForUserInitiatedCloses(
		WindowCloseReason reason, CloseWindowBehavior behavior, bool expected)
	{
		MainWindow.ShouldMinimizeToTray(reason, behavior).Should().Be(expected);
	}

	[Fact]
	public Task AlertWindow_CanBeConstructedAndShown() => UiThread.Dispatch(() =>
	{
		var window = new AlertWindow(new AlertViewModel(new Alert("Title", "Message", AlertKind.Error, "OK", Details: "Details")));

		window.Show();
		window.Close();
	});

	[Theory]
	[InlineData(AlertKind.Error, null, Key.Enter, true)]
	[InlineData(AlertKind.Error, null, Key.Escape, false)]
	[InlineData(AlertKind.Warning, "Quit", Key.Enter, true)]
	[InlineData(AlertKind.Warning, "Quit", Key.Escape, false)]
	[InlineData(AlertKind.Destructive, "Cancel", Key.Enter, false)]
	[InlineData(AlertKind.Destructive, "Cancel", Key.Escape, false)]
	public Task AlertWindow_EnterAndEscape_AnswerIt(AlertKind kind, string? cancel, Key key, bool expected)
		=> UiThread.Dispatch(() =>
		{
			var viewModel = new AlertViewModel(new Alert("Title", "Message", kind, "OK", cancel));
			var window = new AlertWindow(viewModel);
			var closed = false;
			window.Closed += (_, _) => closed = true;
			window.Show();
			Dispatcher.UIThread.RunJobs();

			window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);

			closed.Should().BeTrue();
			viewModel.DialogResult.Should().Be(expected);
		});

	[Theory]
	[InlineData(Key.Back, KeyModifiers.None, DesignPlatform.MacOS, true)]
	[InlineData(Key.Back, KeyModifiers.Meta, DesignPlatform.MacOS, true)]
	[InlineData(Key.Back, KeyModifiers.Shift, DesignPlatform.MacOS, false)]
	[InlineData(Key.Back, KeyModifiers.None, DesignPlatform.Windows, false)]
	[InlineData(Key.Back, KeyModifiers.None, DesignPlatform.Linux, false)]
	[InlineData(Key.A, KeyModifiers.None, DesignPlatform.MacOS, false)]
	public void BackspaceDeletesARow_OnlyOnMacOS(Key key, KeyModifiers modifiers, DesignPlatform platform, bool expected)
	{
		MainWindow.IsMacDeleteKey(key, modifiers, platform).Should().Be(expected);
	}

	[Fact]
	public Task Dialogs_OpenInEveryVariant() => UiThread.Dispatch(() =>
	{
		InEveryVariant(variant =>
		{
			foreach (var window in new Window[] { new AlertWindow(new AlertViewModel(new Alert("Title", "Message", AlertKind.Error, "OK", Details: "Details"))) })
			{
				window.Show();
				try
				{
					window.IsVisible.Should().BeTrue($"{window.GetType().Name} in the {variant} variant");
					window.ActualThemeVariant.Should().Be(variant);
				}
				finally
				{
					window.Close();
				}
			}
		});
	});
}
