using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace WorkTracker.Avalonia.Converters;

/// <summary>
/// Fills the first value, a format string (usually a localized text, so it follows the language),
/// with the values after it.
/// </summary>
public sealed class StringFormatConverter : IMultiValueConverter
{
	public static readonly StringFormatConverter Instance = new();

	public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
	{
		if (values.Count == 0 || values[0] is not string format || values.Any(value => value == AvaloniaProperty.UnsetValue))
		{
			return string.Empty;
		}

		return string.Format(culture, format, values.Skip(1).ToArray());
	}
}
