using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Converters;

/// <summary>
/// The swatch of an accent color option, from the name stored in the settings. A named color is
/// painted in that color. The system's accent is the color the system reports on Windows and Linux,
/// and a ring of all the colors on macOS, where the option means "whatever each app is told", or
/// where the system reports no accent.
/// </summary>
public sealed class AccentSwatchConverter : IValueConverter
{
	public static readonly AccentSwatchConverter Instance = new();

	private static readonly IBrush Spectrum = new ConicGradientBrush
	{
		GradientStops =
		{
			new GradientStop(Color.Parse("#FF3B30"), 0),
			new GradientStop(Color.Parse("#FF9500"), 1.0 / 7),
			new GradientStop(Color.Parse("#FFCC00"), 2.0 / 7),
			new GradientStop(Color.Parse("#34C759"), 3.0 / 7),
			new GradientStop(Color.Parse("#007AFF"), 4.0 / 7),
			new GradientStop(Color.Parse("#AF52DE"), 5.0 / 7),
			new GradientStop(Color.Parse("#FF2D55"), 6.0 / 7),
			new GradientStop(Color.Parse("#FF3B30"), 1)
		}
	};

	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (AccentColorCatalog.FindRgb(value as string) is { } rgb)
		{
			return new SolidColorBrush(Color.FromUInt32(0xFF000000 | rgb));
		}

		if (PlatformDesign.Current != DesignPlatform.MacOS
			&& global::Avalonia.Application.Current?.PlatformSettings?.GetColorValues().AccentColor1 is { A: > 0 } systemAccent)
		{
			return new SolidColorBrush(systemAccent);
		}

		return Spectrum;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException();
	}
}
