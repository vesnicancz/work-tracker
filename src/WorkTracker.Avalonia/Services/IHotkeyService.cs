using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Service for managing the global hotkeys, one for each <see cref="GlobalShortcutAction"/>
/// </summary>
public interface IHotkeyService : IDisposable
{
	/// <summary>
	/// Registers the global hotkeys that have keys and are not registered yet
	/// </summary>
	void Register();

	/// <summary>
	/// Unregisters all the global hotkeys
	/// </summary>
	void Unregister();

	/// <summary>
	/// Event raised with the action of the hotkey pressed
	/// </summary>
	event EventHandler<GlobalShortcutAction>? HotkeyPressed;

	/// <summary>
	/// The registered keys of <paramref name="action"/> as the system writes them ("Ctrl+Shift+W",
	/// "⌃⇧W"); on Linux the ones the desktop assigned. <c>null</c> while the action has no registered keys.
	/// </summary>
	string? ShortcutText(GlobalShortcutAction action);

	/// <summary>
	/// The registered keys of <paramref name="action"/> as the settings keep them, <c>null</c> while
	/// it has none registered or when the desktop assigns them.
	/// </summary>
	string? Gesture(GlobalShortcutAction action);

	/// <summary>
	/// Whether the application chooses the keys. On Linux the desktop does.
	/// </summary>
	bool CanChange { get; }

	/// <summary>
	/// Registers other keys for <paramref name="action"/>, or none for <c>null</c>. The current keys
	/// stay when the new ones can't be had.
	/// </summary>
	GlobalShortcutChange TryChange(GlobalShortcutAction action, string? gesture);

	/// <summary>
	/// Raised on the UI thread when the text of any shortcut changes.
	/// </summary>
	event EventHandler? ShortcutChanged;
}
