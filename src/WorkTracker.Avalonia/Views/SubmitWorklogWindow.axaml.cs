using Avalonia.Controls;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// The window of <see cref="SubmitWorklogForm"/> on Windows and Linux.
/// </summary>
public partial class SubmitWorklogWindow : Window
{
	public SubmitWorklogWindow()
	{
		InitializeComponent();
	}

	/// <summary>
	/// A week is taller than a small screen: the window keeps within the screen and the table
	/// scrolls inside it.
	/// </summary>
	protected override void OnOpened(EventArgs e)
	{
		base.OnOpened(e);
		ScreenFit.KeepWithinWorkingArea(this);
	}

	/// <summary>
	/// The title bar's close button and Alt+F4 wait for a running submission, as the Close button
	/// does. Closing with the main window or the application still goes ahead.
	/// </summary>
	protected override void OnClosing(WindowClosingEventArgs e)
	{
		base.OnClosing(e);
		if (e.CloseReason == WindowCloseReason.WindowClosing && DataContext is SubmitWorklogViewModel { IsSending: true })
		{
			e.Cancel = true;
		}
	}
}
