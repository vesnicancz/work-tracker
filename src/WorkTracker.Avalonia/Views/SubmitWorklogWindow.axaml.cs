using Avalonia;
using Avalonia.Controls;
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
		if (Screens.ScreenFromWindow(this) is not { } screen)
		{
			return;
		}

		var area = screen.WorkingArea;
		var scaling = screen.Scaling;
		MaxHeight = Math.Max(MinHeight, area.Height / scaling);
		var height = (int)(Math.Min(Height, MaxHeight) * scaling);
		if (Position.Y < area.Y || Position.Y + height > area.Bottom)
		{
			Position = new PixelPoint(Position.X, area.Y + Math.Max(0, (area.Height - height) / 2));
		}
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
