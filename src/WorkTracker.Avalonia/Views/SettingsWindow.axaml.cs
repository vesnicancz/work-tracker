using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Material.Icons;
using Material.Icons.Avalonia;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.Views;

public partial class SettingsWindow : Window
{
	public SettingsWindow()
	{
		InitializeComponent();
		PluginList.AddHandler(Expander.ExpandingEvent, OnPluginExpanding);
	}

	/// <summary>
	/// Every change is stored when it is made, so there is nothing to confirm and Esc just closes.
	/// A control that uses Esc itself, an open drop-down for one, handles it first. In a text box
	/// Esc does nothing: closing there would drop what is being typed into a plugin field or a
	/// favorite.
	/// </summary>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);

		if (!e.Handled && e.Key == Key.Escape && e.Source is not TextBox)
		{
			e.Handled = true;
			Close();
		}
	}

	/// <summary>
	/// The expanded card is the selected plugin, the one Test connection and Apply act on, so only
	/// one card is expanded at a time.
	/// </summary>
	private void OnPluginExpanding(object? sender, CancelRoutedEventArgs e)
	{
		if (e.Source is not Expander { DataContext: PluginViewModel plugin } expanding || DataContext is not SettingsViewModel settings)
		{
			return;
		}

		settings.Plugins.SelectedItem = plugin;
		foreach (var other in PluginList.GetVisualDescendants().OfType<Expander>())
		{
			if (other != expanding)
			{
				other.IsExpanded = false;
			}
		}
	}

	private async void OnCopyConnectionDetailClick(object? sender, RoutedEventArgs e)
	{
		if (Clipboard is not { } clipboard
			|| sender is not Button { DataContext: PluginConnectionDetail detail, Content: MaterialIcon icon })
		{
			return;
		}

		try
		{
			await clipboard.SetTextAsync(detail.Value);
			icon.Kind = MaterialIconKind.Check;
		}
		catch (Exception)
		{
			// Another program can hold the clipboard, and an exception here would end the application.
			icon.Kind = MaterialIconKind.AlertCircleOutline;
		}
	}
}
