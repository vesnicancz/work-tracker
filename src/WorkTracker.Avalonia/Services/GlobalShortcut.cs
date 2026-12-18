using Avalonia.Input;
using WorkTracker.Avalonia.Services.MacOS;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The outcome of choosing other keys for a global shortcut.
/// </summary>
public enum GlobalShortcutChange
{
	Changed,

	/// <summary>Fewer than two modifiers, or a key other than a letter, a digit or F1–F12.</summary>
	NotAllowed,

	/// <summary>The system refused the keys, mostly because another application has them.</summary>
	Taken,

	/// <summary>Another global shortcut of this application has the keys.</summary>
	InUse
}

/// <summary>
/// The keys of the global shortcut: which ones it may have, and how Windows and macOS name them.
/// They are kept as <see cref="KeyGesture"/> text, such as "Ctrl+Shift+W".
/// </summary>
internal static class GlobalShortcut
{
	private const KeyModifiers AllModifiers = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.Meta;

	public static KeyGesture? TryParse(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}

		try
		{
			return KeyGesture.Parse(text);
		}
		catch (ArgumentException)
		{
			return null;
		}
	}

	/// <summary>
	/// At least two modifiers, so the shortcut doesn't take keys other applications use, and a key
	/// both systems can register.
	/// </summary>
	public static bool IsAllowed(KeyGesture gesture)
	{
		var modifiers = gesture.KeyModifiers & AllModifiers;
		return gesture.KeyModifiers == modifiers
			&& System.Numerics.BitOperations.PopCount((uint)modifiers) >= 2
			&& WindowsVirtualKey(gesture.Key) != null;
	}

	/// <summary>
	/// The keys as text for the settings, in the form <see cref="TryParse"/> reads back.
	/// </summary>
	public static string ToText(KeyGesture gesture) => gesture.ToString();

	public static uint WindowsModifiers(KeyModifiers modifiers) =>
		(modifiers.HasFlag(KeyModifiers.Alt) ? 0x0001u : 0)
		| (modifiers.HasFlag(KeyModifiers.Control) ? 0x0002u : 0)
		| (modifiers.HasFlag(KeyModifiers.Shift) ? 0x0004u : 0)
		| (modifiers.HasFlag(KeyModifiers.Meta) ? 0x0008u : 0);

	public static uint? WindowsVirtualKey(Key key) => key switch
	{
		>= Key.A and <= Key.Z => 0x41u + (uint)(key - Key.A),
		>= Key.D0 and <= Key.D9 => 0x30u + (uint)(key - Key.D0),
		>= Key.F1 and <= Key.F12 => 0x70u + (uint)(key - Key.F1),
		_ => null
	};

	public static uint MacModifiers(KeyModifiers modifiers) =>
		(modifiers.HasFlag(KeyModifiers.Meta) ? CarbonHotKey.CommandKey : 0)
		| (modifiers.HasFlag(KeyModifiers.Shift) ? CarbonHotKey.ShiftKey : 0)
		| (modifiers.HasFlag(KeyModifiers.Alt) ? CarbonHotKey.OptionKey : 0)
		| (modifiers.HasFlag(KeyModifiers.Control) ? CarbonHotKey.ControlKey : 0);

	/// <summary>
	/// The virtual key codes of a US keyboard, which name the position of a key rather than its
	/// letter, as Carbon takes them.
	/// </summary>
	public static uint? MacKeyCode(Key key) => key switch
	{
		Key.A => 0x00, Key.S => 0x01, Key.D => 0x02, Key.F => 0x03, Key.H => 0x04, Key.G => 0x05,
		Key.Z => 0x06, Key.X => 0x07, Key.C => 0x08, Key.V => 0x09, Key.B => 0x0B, Key.Q => 0x0C,
		Key.W => 0x0D, Key.E => 0x0E, Key.R => 0x0F, Key.Y => 0x10, Key.T => 0x11, Key.O => 0x1F,
		Key.U => 0x20, Key.I => 0x22, Key.P => 0x23, Key.L => 0x25, Key.J => 0x26, Key.K => 0x28,
		Key.N => 0x2D, Key.M => 0x2E,
		Key.D1 => 0x12, Key.D2 => 0x13, Key.D3 => 0x14, Key.D4 => 0x15, Key.D6 => 0x16, Key.D5 => 0x17,
		Key.D9 => 0x19, Key.D7 => 0x1A, Key.D8 => 0x1C, Key.D0 => 0x1D,
		Key.F1 => 0x7A, Key.F2 => 0x78, Key.F3 => 0x63, Key.F4 => 0x76, Key.F5 => 0x60, Key.F6 => 0x61,
		Key.F7 => 0x62, Key.F8 => 0x64, Key.F9 => 0x65, Key.F10 => 0x6D, Key.F11 => 0x67, Key.F12 => 0x6F,
		_ => null
	};
}
