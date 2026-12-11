using Avalonia.Controls;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// The Plugins page as macOS settings have it: the list with the headings of the kinds, and the
/// selected plugin beside it. A heading is a row of the list that cannot be selected.
/// </summary>
public partial class PluginSettingsPageMacOS : UserControl
{
	public PluginSettingsPageMacOS()
	{
		InitializeComponent();
		PluginList.ContainerPrepared += OnContainerPrepared;
	}

	private void OnContainerPrepared(object? sender, ContainerPreparedEventArgs e)
	{
		var isHeading = PluginList.Items[e.Index] is PluginGroupViewModel;
		e.Container.Classes.Set("groupHeading", isHeading);
		e.Container.IsEnabled = !isHeading;
		e.Container.Focusable = !isHeading;
	}
}
