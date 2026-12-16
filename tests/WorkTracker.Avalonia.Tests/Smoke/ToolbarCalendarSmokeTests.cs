using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using WorkTracker.Avalonia.Tests.ViewModels;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The calendar that drops down from the toolbar of the main window: the arrow keys walk through
/// the days without closing it or changing the selected day, Enter confirms the day and Escape
/// leaves the selected day as it was.
/// </summary>
public class ToolbarCalendarSmokeTests
{
	private static (MainWindow Window, MainViewModel ViewModel, Flyout Flyout, Calendar Calendar) OpenCalendar()
	{
		var viewModel = new MainViewModelHarness().CreateViewModel();
		var window = new MainWindow { DataContext = viewModel };
		window.Show();

		var button = window.FindControl<Button>("CalendarButton")!;
		var flyout = (Flyout)button.Flyout!;
		flyout.ShowAt(button);
		Dispatcher.UIThread.RunJobs();
		var calendar = (Calendar)flyout.Content!;
		calendar.GetVisualDescendants().OfType<CalendarDayButton>()
			.First(day => day.DataContext is DateTime date && date == viewModel.SelectedDate.Date)
			.Focus();
		return (window, viewModel, flyout, calendar);
	}

	[Fact]
	public Task ArrowKeys_WalkThroughTheDays_AndEnterConfirmsTheDay() => UiThread.Dispatch(() =>
	{
		var (window, viewModel, flyout, calendar) = OpenCalendar();
		var before = viewModel.SelectedDate.Date;

		try
		{
			calendar.SelectedDate.Should().Be(before);

			window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
			Dispatcher.UIThread.RunJobs();

			calendar.SelectedDate.Should().Be(before.AddDays(1));
			flyout.IsOpen.Should().BeTrue();
			viewModel.SelectedDate.Date.Should().Be(before);

			window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
			Dispatcher.UIThread.RunJobs();

			flyout.IsOpen.Should().BeFalse();
			viewModel.SelectedDate.Date.Should().Be(before.AddDays(1));
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Closing_WithoutConfirming_KeepsTheDay_AndTheCalendarShowsItAgain() => UiThread.Dispatch(() =>
	{
		var (window, viewModel, flyout, calendar) = OpenCalendar();
		var before = viewModel.SelectedDate.Date;

		try
		{
			window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
			flyout.Hide();
			Dispatcher.UIThread.RunJobs();

			viewModel.SelectedDate.Date.Should().Be(before);

			flyout.ShowAt(window.FindControl<Button>("CalendarButton")!);
			Dispatcher.UIThread.RunJobs();

			calendar.SelectedDate.Should().Be(before);
		}
		finally
		{
			window.Close();
		}
	});

	/// <summary>
	/// The date field of the Windows toolbar is a date picker; its frame is the picker's, so the text
	/// field inside stays clear when the pointer is over it, as it does over the calendar button.
	/// </summary>
	[Fact]
	public Task DatePicker_HoveredOverItsField_KeepsTheFieldClear() => UiThread.Dispatch(() =>
	{
		var picker = new CalendarDatePicker { Width = 150, SelectedDate = new DateTime(2026, 12, 16) };
		var window = new Window { Content = picker };
		window.Show();
		Dispatcher.UIThread.RunJobs();

		try
		{
			var field = picker.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "PART_TextBox");
			((IPseudoClasses)field.Classes).Set(":pointerover", true);
			((IPseudoClasses)picker.Classes).Set(":pointerover", true);
			Dispatcher.UIThread.RunJobs();

			var fill = field.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_BorderElement").Background;
			fill.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.A.Should().Be(0, "the field must not fill a box of its own");
		}
		finally
		{
			window.Close();
		}
	});
}
