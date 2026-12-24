using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.Controls;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// The licenses of the third-party components, shown in the dialog host of the settings window.
/// </summary>
public partial class ThirdPartyLicensesView : UserControl
{
	public ThirdPartyLicensesView()
	{
		InitializeComponent();
	}

	private void OnClose(object? sender, RoutedEventArgs e)
	{
		this.FindAncestorOfType<DialogHost>()?.Close();
	}
}
