using Avalonia.Controls;
using Avalonia.Input;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// The overlap of a saved entry with others, shown in the dialog host of the main window over the
/// form it was saved from.
/// </summary>
public partial class OverlapResolutionView : UserControl
{
	public OverlapResolutionView()
	{
		InitializeComponent();
		KeyDown += OnKeyDown;
	}

	/// <summary>
	/// Escape cancels wherever the focus is; Enter is left to the focused button, on macOS to the default one.
	/// The rows take no focus, so the keys that scroll them work from the buttons.
	/// </summary>
	private void OnKeyDown(object? sender, KeyEventArgs e)
	{
		if (ScrollRows(e.Key))
		{
			e.Handled = true;
			return;
		}

		if (e.Key == Key.Escape && DataContext is OverlapResolutionViewModel viewModel)
		{
			e.Handled = true;
			viewModel.CancelCommand.Execute(null);
		}
	}

	private bool ScrollRows(Key key)
	{
		switch (key)
		{
			case Key.Up:
				RowsScroller.LineUp();
				return true;
			case Key.Down:
				RowsScroller.LineDown();
				return true;
			case Key.PageUp:
				RowsScroller.PageUp();
				return true;
			case Key.PageDown:
				RowsScroller.PageDown();
				return true;
			case Key.Home:
				RowsScroller.ScrollToHome();
				return true;
			case Key.End:
				RowsScroller.ScrollToEnd();
				return true;
			default:
				return false;
		}
	}
}
