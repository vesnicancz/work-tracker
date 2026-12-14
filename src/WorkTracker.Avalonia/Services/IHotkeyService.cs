namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Service for managing global hotkeys
/// </summary>
public interface IHotkeyService : IDisposable
{
	/// <summary>
	/// Registers the global hotkey for new work entry
	/// </summary>
	void Register();

	/// <summary>
	/// Unregisters the global hotkey
	/// </summary>
	void Unregister();

	/// <summary>
	/// Event raised when the hotkey is pressed
	/// </summary>
	event EventHandler? HotkeyPressed;

	/// <summary>
	/// The registered keys as the system writes them ("Ctrl+Shift+W", "⌃⇧W"); on Linux the ones the
	/// desktop assigned. <c>null</c> while no shortcut is registered.
	/// </summary>
	string? ShortcutText { get; }

	/// <summary>
	/// The registered keys as the settings keep them, <c>null</c> while none are registered or when
	/// the desktop assigns them.
	/// </summary>
	string? Gesture { get; }

	/// <summary>
	/// Whether the application chooses the keys. On Linux the desktop does.
	/// </summary>
	bool CanChange { get; }

	/// <summary>
	/// Registers other keys in place of the current ones, which stay when the new ones can't be had.
	/// </summary>
	GlobalShortcutChange TryChange(string gesture);

	/// <summary>
	/// Raised on the UI thread when <see cref="ShortcutText"/> changes.
	/// </summary>
	event EventHandler? ShortcutChanged;
}
