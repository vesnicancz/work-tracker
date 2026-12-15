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
	/// </summary>
	private void OnKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.Key == Key.Escape && DataContext is OverlapResolutionViewModel viewModel)
		{
			e.Handled = true;
			viewModel.CancelCommand.Execute(null);
		}
	}
}
