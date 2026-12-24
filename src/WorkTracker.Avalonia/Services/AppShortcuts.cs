using Avalonia.Input;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The commands of the main window that have a key of their own.
/// </summary>
public enum AppShortcut
{
	NewEntry,
	StopWork,
	Suggestions,
	PreviousDay,
	NextDay,
	Today,
	SubmitWorklogs,
	Settings
}

/// <summary>
/// The keys of the application's own commands. They are fixed, as the applications of each system
/// have them: macOS shows them in the menus of the menu bar and lets the user change them in System
/// Settings, Windows has them in tooltips. Only the global shortcut is the user's to choose.
/// </summary>
public static class AppShortcuts
{
	public static KeyGesture GestureOf(AppShortcut shortcut, DesignPlatform platform) => platform == DesignPlatform.MacOS
		? shortcut switch
		{
			AppShortcut.NewEntry => new KeyGesture(Key.N, KeyModifiers.Meta),
			// Command-period alone cancels on macOS
			AppShortcut.StopWork => new KeyGesture(Key.OemPeriod, KeyModifiers.Meta | KeyModifiers.Shift),
			AppShortcut.Suggestions => new KeyGesture(Key.L, KeyModifiers.Meta),
			AppShortcut.PreviousDay => new KeyGesture(Key.OemOpenBrackets, KeyModifiers.Meta),
			AppShortcut.NextDay => new KeyGesture(Key.OemCloseBrackets, KeyModifiers.Meta),
			AppShortcut.Today => new KeyGesture(Key.T, KeyModifiers.Meta),
			AppShortcut.SubmitWorklogs => new KeyGesture(Key.S, KeyModifiers.Meta | KeyModifiers.Shift),
			AppShortcut.Settings => new KeyGesture(Key.OemComma, KeyModifiers.Meta),
			_ => throw new ArgumentOutOfRangeException(nameof(shortcut), shortcut, null)
		}
		: shortcut switch
		{
			AppShortcut.NewEntry => new KeyGesture(Key.N, KeyModifiers.Control),
			AppShortcut.StopWork => new KeyGesture(Key.OemPeriod, KeyModifiers.Control),
			AppShortcut.Suggestions => new KeyGesture(Key.L, KeyModifiers.Control),
			AppShortcut.PreviousDay => new KeyGesture(Key.Left, KeyModifiers.Alt),
			AppShortcut.NextDay => new KeyGesture(Key.Right, KeyModifiers.Alt),
			AppShortcut.Today => new KeyGesture(Key.T, KeyModifiers.Control),
			AppShortcut.SubmitWorklogs => new KeyGesture(Key.S, KeyModifiers.Control | KeyModifiers.Shift),
			AppShortcut.Settings => new KeyGesture(Key.OemComma, KeyModifiers.Control),
			_ => throw new ArgumentOutOfRangeException(nameof(shortcut), shortcut, null)
		};

	/// <summary>
	/// The shortcut whose keys were pressed, <c>null</c> for any other keys.
	/// </summary>
	public static AppShortcut? Match(KeyEventArgs e, DesignPlatform platform)
	{
		foreach (var shortcut in Enum.GetValues<AppShortcut>())
		{
			if (GestureOf(shortcut, platform).Matches(e))
			{
				return shortcut;
			}
		}

		return null;
	}

	/// <summary>
	/// The keys as the system writes them: "⇧⌘S" on macOS, "Ctrl+Shift+S" elsewhere.
	/// </summary>
	public static string Format(KeyGesture gesture, DesignPlatform platform)
	{
		var modifiers = gesture.KeyModifiers;
		var key = KeyText(gesture.Key);
		if (platform == DesignPlatform.MacOS)
		{
			return (modifiers.HasFlag(KeyModifiers.Control) ? "⌃" : "")
				+ (modifiers.HasFlag(KeyModifiers.Alt) ? "⌥" : "")
				+ (modifiers.HasFlag(KeyModifiers.Shift) ? "⇧" : "")
				+ (modifiers.HasFlag(KeyModifiers.Meta) ? "⌘" : "")
				+ key;
		}

		var parts = new List<string>();
		if (modifiers.HasFlag(KeyModifiers.Control))
		{
			parts.Add("Ctrl");
		}

		if (modifiers.HasFlag(KeyModifiers.Alt))
		{
			parts.Add("Alt");
		}

		if (modifiers.HasFlag(KeyModifiers.Shift))
		{
			parts.Add("Shift");
		}

		if (modifiers.HasFlag(KeyModifiers.Meta))
		{
			parts.Add("Win");
		}

		parts.Add(key);
		return string.Join("+", parts);
	}

	public static string Format(AppShortcut shortcut, DesignPlatform platform) => Format(GestureOf(shortcut, platform), platform);

	private static string KeyText(Key key) => key switch
	{
		Key.OemPeriod => ".",
		Key.OemComma => ",",
		Key.OemOpenBrackets => "[",
		Key.OemCloseBrackets => "]",
		Key.Left => "←",
		Key.Right => "→",
		Key.Up => "↑",
		Key.Down => "↓",
		_ => key.ToString()
	};
}
