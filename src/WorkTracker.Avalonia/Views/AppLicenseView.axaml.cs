using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.Controls;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// The license of WorkTracker, shown in the dialog host of the settings window.
/// </summary>
public partial class AppLicenseView : UserControl
{
	public AppLicenseView()
	{
		InitializeComponent();
	}

	private void OnClose(object? sender, RoutedEventArgs e)
	{
		this.FindAncestorOfType<DialogHost>()?.Close();
	}
}
