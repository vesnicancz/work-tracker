using Avalonia.Media;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The brushes one accent color turns into.
/// </summary>
/// <param name="Fill">Background of accent buttons and other filled accent surfaces.</param>
/// <param name="Foreground">Text and icons on <paramref name="Fill"/>.</param>
/// <param name="Text">Accent-colored text on the content background, and on <paramref name="Tint"/> over it.</param>
/// <param name="Tint">A soft accent background, translucent <paramref name="Fill"/>.</param>
public readonly record struct AccentColors(Color Fill, Color Foreground, Color Text, Color Tint);

/// <summary>
/// Derives the accent brushes from a single accent color, so any color the user or the operating
/// system picks stays readable in both the light and the dark variant.
/// </summary>
public static class AccentPalette
{
	private const double MinimumTextContrast = 4.5;

	// Below this contrast white text on the fill is no longer legible and black takes over.
	private const double MinimumWhiteOnFillContrast = 2.2;

	/// <param name="accent">The color picked by the user or the operating system.</param>
	/// <param name="isDark">Whether the dark variant is active.</param>
	/// <param name="platform">Windows shifts the fill per variant, the way WinUI does; macOS uses the color as is.</param>
	/// <param name="surfaces">The opaque backgrounds accent text has to be readable on, by itself and under the tint.</param>
	public static AccentColors Derive(Color accent, bool isDark, DesignPlatform platform, IReadOnlyList<Color> surfaces)
	{
		var fill = platform == DesignPlatform.MacOS
			? accent
			: ShiftLightness(accent, isDark ? 0.27 : -0.055);

		var foreground = Contrast(Colors.White, fill) >= MinimumWhiteOnFillContrast ? Colors.White : Colors.Black;

		var tintOpacity = (platform, isDark) switch
		{
			(DesignPlatform.MacOS, false) => 0.12,
			(DesignPlatform.MacOS, true) => 0.22,
			(_, false) => 0.10,
			_ => 0.16
		};
		var tint = Color.FromArgb((byte)Math.Round(tintOpacity * 255), fill.R, fill.G, fill.B);

		var text = ReadableText(fill, isDark, TextBackgrounds(surfaces, tint));

		return new AccentColors(fill, foreground, text, tint);
	}

	/// <summary>
	/// The backgrounds colored text sits on: the <paramref name="surfaces"/> and, under a selected
	/// row, the accent <paramref name="tint"/> over them.
	/// </summary>
	public static IReadOnlyList<Color> TextBackgrounds(IReadOnlyList<Color> surfaces, Color tint) =>
		surfaces.Concat(surfaces.Select(surface => Composite(tint, surface))).ToList();

	/// <summary>
	/// <paramref name="color"/> lightened in the dark variant, darkened in the light one, until text
	/// in it is readable on every one of <paramref name="backgrounds"/>.
	/// </summary>
	public static Color ReadableText(Color color, bool isDark, IReadOnlyList<Color> backgrounds)
	{
		var text = color;
		var step = isDark ? 0.02 : -0.02;
		for (var i = 0; i < 50 && backgrounds.Any(background => Contrast(text, background) < MinimumTextContrast); i++)
		{
			text = ShiftLightness(text, step);
		}

		return text;
	}

	/// <summary>
	/// The color of small text and icons on <paramref name="fill"/>: white while it is readable there,
	/// otherwise black.
	/// </summary>
	public static Color LabelOn(Color fill) =>
		Contrast(Colors.White, fill) >= MinimumTextContrast ? Colors.White : Colors.Black;

	/// <summary>
	/// <paramref name="top"/> painted over the opaque <paramref name="bottom"/>.
	/// </summary>
	public static Color Composite(Color top, Color bottom)
	{
		var alpha = top.A / 255.0;
		return Color.FromRgb(Mix(top.R, bottom.R), Mix(top.G, bottom.G), Mix(top.B, bottom.B));

		byte Mix(byte over, byte under) => (byte)Math.Round(over * alpha + under * (1 - alpha));
	}

	public static Color ShiftLightness(Color color, double delta)
	{
		var hsl = color.ToHsl();
		return new HslColor(1, hsl.H, hsl.S, Math.Clamp(hsl.L + delta, 0, 1)).ToRgb();
	}

	/// <summary>
	/// WCAG contrast ratio of two opaque colors, from 1 to 21.
	/// </summary>
	public static double Contrast(Color a, Color b)
	{
		var la = RelativeLuminance(a);
		var lb = RelativeLuminance(b);
		return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
	}

	private static double RelativeLuminance(Color color)
	{
		return (0.2126 * Channel(color.R)) + (0.7152 * Channel(color.G)) + (0.0722 * Channel(color.B));

		static double Channel(byte value)
		{
			var c = value / 255.0;
			return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
		}
	}
}
