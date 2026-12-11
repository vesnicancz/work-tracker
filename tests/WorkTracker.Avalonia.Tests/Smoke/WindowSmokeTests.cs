using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Tests.ViewModels;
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
		harness.Settings.SetupGet(s => s.Settings).Returns(new ApplicationSettings { StartMinimized = true });
		var tray = new Mock<ITrayIconService>();

		var window = new MainWindow();
		using var viewModel = harness.CreateViewModel();

		window.Initialize(viewModel, tray.Object, harness.Settings.Object);

		window.IsVisible.Should().BeFalse();
		window.FindControl<ProgressBar>("LoadingPanel")!.IsVisible.Should().BeFalse();
		window.FindControl<Grid>("Sidebar")!.IsVisible.Should().BeTrue();
		window.FindControl<Border>("ContentLayer")!.IsVisible.Should().BeTrue();
		window.FindControl<StackPanel>("NotificationHost").Should().NotBeNull();
		window.DataContext.Should().BeSameAs(viewModel);
		tray.Verify(t => t.Initialize(), Times.Once);
		tray.Verify(t => t.Show(), Times.Once);
	});

	/// <summary>
	/// Starting minimized pauses the timer, so the first show — which now happens only when the user
	/// opens the window from the tray — has to resume it.
	/// </summary>
	[Fact]
	public Task MainWindow_FirstShowAfterInitialize_ResumesTimer() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.Settings.SetupGet(s => s.Settings).Returns(new ApplicationSettings { StartMinimized = true });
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
		harness.Settings.SetupGet(s => s.Settings)
			.Returns(new ApplicationSettings { CloseWindowBehavior = CloseWindowBehavior.MinimizeToTray });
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
		window.Hide();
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
		window.Hide();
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
	public Task MessageBoxWindow_CanBeConstructedAndShown() => UiThread.Dispatch(() =>
	{
		var window = new MessageBoxWindow("Title", "Message");

		window.Show();
		window.Close();
	});

	[Theory]
	[InlineData(MessageBoxButtons.Ok, "OkPanel")]
	[InlineData(MessageBoxButtons.YesNo, "YesNoPanel")]
	[InlineData(MessageBoxButtons.RetryClose, "RetryPanel")]
	public Task MessageBoxWindow_ShowsOnlyThePanelForTheRequestedButtons(MessageBoxButtons buttons, string expectedPanel)
		=> UiThread.Dispatch(() =>
		{
			var window = new MessageBoxWindow("Title", "Message", buttons);
			window.Show();

			try
			{
				foreach (var panelName in new[] { "OkPanel", "YesNoPanel", "RetryPanel" })
				{
					var panel = window.FindControl<StackPanel>(panelName);
					panel.Should().NotBeNull();
					panel!.IsVisible.Should().Be(panelName == expectedPanel, $"'{panelName}' visibility for {buttons}");
				}
			}
			finally
			{
				window.Close();
			}
		});

	[Fact]
	public Task MessageBoxWindow_RetryButton_ReportsAffirmativeResult() => UiThread.Dispatch(() =>
	{
		var window = new MessageBoxWindow("Title", "Message", MessageBoxButtons.RetryClose);
		window.Show();

		var retryButton = window.FindControl<Button>("RetryButton");
		retryButton.Should().NotBeNull();
		retryButton!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

		window.Result.Should().BeTrue();
	});

	[Fact]
	public Task MessageBoxWindow_CloseApplicationButton_ReportsNegativeResult() => UiThread.Dispatch(() =>
	{
		var window = new MessageBoxWindow("Title", "Message", MessageBoxButtons.RetryClose);
		window.Show();

		var closeAppButton = window.FindControl<Button>("CloseAppButton");
		closeAppButton.Should().NotBeNull();
		closeAppButton!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

		window.Result.Should().BeFalse();
	});

	[Theory]
	[InlineData(MessageBoxButtons.Ok, Key.Enter, true)]
	[InlineData(MessageBoxButtons.Ok, Key.Escape, true)]
	[InlineData(MessageBoxButtons.YesNo, Key.Enter, true)]
	[InlineData(MessageBoxButtons.YesNo, Key.Escape, false)]
	[InlineData(MessageBoxButtons.RetryClose, Key.Enter, true)]
	[InlineData(MessageBoxButtons.RetryClose, Key.Escape, false)]
	public Task MessageBoxWindow_EnterAndEscape_AnswerIt(MessageBoxButtons buttons, Key key, bool expected)
		=> UiThread.Dispatch(() =>
		{
			var window = new MessageBoxWindow("Title", "Message", buttons);
			var closed = false;
			window.Closed += (_, _) => closed = true;
			window.Show();

			window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);

			closed.Should().BeTrue();
			window.Result.Should().Be(expected);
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
			foreach (var window in new Window[] { new MessageBoxWindow("Title", "Message") })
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
