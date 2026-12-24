using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Tests.ViewModels;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The keys of the main window's commands on Windows and Linux; macOS takes them in its menus.
/// </summary>
public class MainWindowShortcutsSmokeTests
{
	private static (MainWindow Window, MainViewModel ViewModel) ShowWindow()
	{
		Assert.SkipWhen(OperatingSystem.IsMacOS(), "macOS takes the keys in the menus of the menu bar.");
		var viewModel = new MainViewModelHarness().CreateViewModel();
		var window = new MainWindow { DataContext = viewModel };
		window.FindControl<Grid>("Sidebar")!.IsVisible = true;
		window.FindControl<Border>("ContentLayer")!.IsVisible = true;
		window.Show();
		Dispatcher.UIThread.RunJobs();
		return (window, viewModel);
	}

	[Fact]
	public Task CtrlT_GoesToToday() => UiThread.Dispatch(() =>
	{
		var (window, viewModel) = ShowWindow();
		var today = viewModel.SelectedDate.Date;
		viewModel.PreviousDayCommand.Execute(null);

		try
		{
			window.KeyPress(Key.T, RawInputModifiers.Control, PhysicalKey.T, "t");
			Dispatcher.UIThread.RunJobs();

			viewModel.SelectedDate.Date.Should().Be(today);
		}
		finally
		{
			window.Close();
			viewModel.Dispose();
		}
	});

	/// <summary>
	/// The text box would move its caret with the arrow; the window takes the keys first.
	/// </summary>
	[Fact]
	public Task AltLeft_InATextBox_GoesToThePreviousDay() => UiThread.Dispatch(() =>
	{
		var (window, viewModel) = ShowWindow();
		var today = viewModel.SelectedDate.Date;

		try
		{
			window.GetVisualDescendants().OfType<TextBox>().First(box => box.Classes.Contains("workInput")).Focus();
			window.KeyPress(Key.Left, RawInputModifiers.Alt, PhysicalKey.ArrowLeft, null);
			Dispatcher.UIThread.RunJobs();

			viewModel.SelectedDate.Date.Should().Be(today.AddDays(-1));
		}
		finally
		{
			window.Close();
			viewModel.Dispose();
		}
	});

	[Fact]
	public Task Shortcut_WithADialogOpen_DoesNothing() => UiThread.Dispatch(() =>
	{
		var (window, viewModel) = ShowWindow();
		var today = viewModel.SelectedDate.Date;
		var host = window.FindControl<DialogHost>("DialogHost")!;

		try
		{
			_ = host.ShowAsync(new TextBox());
			Dispatcher.UIThread.RunJobs();
			window.KeyPress(Key.Left, RawInputModifiers.Alt, PhysicalKey.ArrowLeft, null);
			Dispatcher.UIThread.RunJobs();

			viewModel.SelectedDate.Date.Should().Be(today);
		}
		finally
		{
			host.CloseAll();
			window.Close();
			viewModel.Dispose();
		}
	});
}
