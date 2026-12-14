using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Views;

/// <summary>
/// What the panel of the notification area asks its host to do: the actions that take the user to
/// the main window, and quitting.
/// </summary>
public enum TrayPanelAction
{
	OpenMainWindow,
	NewEntry,
	SubmitWorklogs,
	Settings,
	Quit
}

/// <summary>
/// The content of the panel of the tray icon or the menu bar item: the running work, a quick start, the
/// favorites, the work to continue, Pomodoro and the way to the main window. Its data and commands
/// are the main view model's. It knows nothing of the window it lies in, so another host can show it.
/// </summary>
public partial class TrayPanel : UserControl
{
	public TrayPanel()
	{
		InitializeComponent();
		AddHandler(Button.ClickEvent, OnFavoriteClick, RoutingStrategies.Bubble);
		AddHandler(KeyDownEvent, OnShortcutKeyDown, RoutingStrategies.Tunnel);
	}

	/// <summary>
	/// Raised for the actions the panel cannot do itself. The host closes first.
	/// </summary>
	public event EventHandler<TrayPanelAction>? ActionRequested;

	/// <summary>
	/// The keys of the global shortcut beside a new entry; none while it has no keys.
	/// </summary>
	public void ShowGlobalShortcut(string? keys)
	{
		GlobalShortcutText.Text = keys;
		GlobalShortcutText.IsVisible = keys != null;
	}

	/// <summary>
	/// Puts the focus in the quick start field, for the panel as it opens.
	/// </summary>
	public void FocusWorkInput()
	{
		WorkInput.Focus(NavigationMethod.Tab);
	}

	private void OnActionClick(object? sender, RoutedEventArgs e)
	{
		if (sender is Control { Tag: TrayPanelAction action })
		{
			ActionRequested?.Invoke(this, action);
		}
	}

	/// <summary>
	/// The shortcuts the menu rows of the panel show on macOS: Command-O for the main window and
	/// Command-comma for the settings. Command-Q, shown on the row to quit, is taken by the
	/// application menu before it gets here.
	/// </summary>
	private void OnShortcutKeyDown(object? sender, KeyEventArgs e)
	{
		if (e.KeyModifiers != KeyModifiers.Meta)
		{
			return;
		}

		TrayPanelAction? action = e.Key switch
		{
			Key.O => TrayPanelAction.OpenMainWindow,
			Key.OemComma => TrayPanelAction.Settings,
			_ => null
		};

		if (action is { } requested)
		{
			e.Handled = true;
			ActionRequested?.Invoke(this, requested);
		}
	}

	/// <summary>
	/// A favorite kept as a template opens the form in the main window, so the panel makes way for it
	/// before the favorite's command runs.
	/// </summary>
	private void OnFavoriteClick(object? sender, RoutedEventArgs e)
	{
		if (e.Source is Button { DataContext: FavoriteWorkItem { ShowAsTemplate: true } })
		{
			ActionRequested?.Invoke(this, TrayPanelAction.OpenMainWindow);
		}
	}
}
