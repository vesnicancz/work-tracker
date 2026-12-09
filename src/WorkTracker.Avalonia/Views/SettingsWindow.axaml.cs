using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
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

		DataContextChanged += (_, _) =>
		{
			if (DataContext is SettingsViewModel vm)
			{
				vm.CloseAction = () => Close(vm.DialogResult);
			}
		};

		// The system's close button closes the window without a result, so Cancel() is not the only way out -
		// undo the live previews (language, appearance and accent color) here to cover every dismissal path.
		Closed += (_, _) =>
		{
			if (DataContext is SettingsViewModel { DialogResult: false } vm)
			{
				vm.RevertPreview();
			}
		};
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
