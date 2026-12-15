using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// A message, in the dialog host of the main window or in a window of its own.
/// </summary>
public partial class AlertView : UserControl
{
	public AlertView()
	{
		InitializeComponent();
		KeyDown += OnKeyDown;

		// In a window of its own there is no dialog host to send Return from a button to the default one
		AddHandler(KeyDownEvent, (_, e) => DialogHost.PressDefaultButton(this, e), RoutingStrategies.Tunnel);
	}

	/// <summary>
	/// The button the message opens with: the main one, or Cancel before something that can't be undone.
	/// </summary>
	internal Button? DefaultButton => DataContext is AlertViewModel { IsPrimaryDefault: false }
		? PlatformDesign.Current == DesignPlatform.MacOS ? MacCancel : WinCancel
		: PlatformDesign.Current == DesignPlatform.MacOS ? MacPrimary : WinPrimary;

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);

		// Before the dialog host would focus the first button, once the buttons can take the focus
		Dispatcher.UIThread.Post(() => DefaultButton?.Focus(), DispatcherPriority.Loaded);
	}

	/// <summary>
	/// Escape cancels, Enter takes the default button wherever the focus is. On another button it
	/// takes that one on Windows; on macOS it never gets here.
	/// </summary>
	private void OnKeyDown(object? sender, KeyEventArgs e)
	{
		if (DataContext is not AlertViewModel viewModel)
		{
			return;
		}

		if (e.Key == Key.Escape)
		{
			e.Handled = true;
			viewModel.CancelCommand.Execute(null);
		}
		else if (e.Key == Key.Enter && e.Source is not Button && DefaultButton?.Command is { } command)
		{
			e.Handled = true;
			command.Execute(null);
		}
	}

	private async void OnCopyDetails(object? sender, RoutedEventArgs e)
	{
		if (DataContext is not AlertViewModel { Details: { } details } || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
		{
			return;
		}

		try
		{
			await clipboard.SetTextAsync(details);
		}
		catch (Exception)
		{
			// Nothing to report it in but another message; the details stay selectable in this one
		}
	}
}
