using Avalonia.Controls;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// A message in a window of its own, which closes with the answer.
/// </summary>
public partial class AlertWindow : Window
{
	public AlertWindow()
	{
		InitializeComponent();
		Icon = Services.AppIconProvider.GetIcon();
	}

	public AlertWindow(AlertViewModel viewModel) : this()
	{
		DataContext = viewModel;
		viewModel.CloseAction = Close;
	}
}
