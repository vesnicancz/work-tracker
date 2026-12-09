using Avalonia.Media;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// The brushes one accent color turns into.
/// </summary>
/// <param name="Fill">Background of accent buttons and other filled accent surfaces.</param>
/// <param name="Foreground">Text and icons on <paramref name="Fill"/>.</param>
/// <param name="Text">Accent-colored text on the content background.</param>
public readonly record struct AccentColors(Color Fill, Color Foreground, Color Text);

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
	/// <param name="surface">The content background accent text has to be readable on.</param>
	public static AccentColors Derive(Color accent, bool isDark, DesignPlatform platform, Color surface)
	{
		var fill = platform == DesignPlatform.MacOS
			? accent
			: ShiftLightness(accent, isDark ? 0.27 : -0.055);

		var foreground = Contrast(Colors.White, fill) >= MinimumWhiteOnFillContrast ? Colors.White : Colors.Black;

		var text = fill;
		var step = isDark ? 0.02 : -0.02;
		for (var i = 0; i < 50 && Contrast(text, surface) < MinimumTextContrast; i++)
		{
			text = ShiftLightness(text, step);
		}

		return new AccentColors(fill, foreground, text);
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
