using System.Globalization;
using Avalonia.Data.Converters;
using WorkTracker.Avalonia.Helpers;

namespace WorkTracker.Avalonia.Converters;

/// <summary>
/// Starts a text with a capital letter, as macOS writes the month and the days of the calendar
/// ("Prosinec 2026", "Po") where the culture gives them in lower case.
/// </summary>
public sealed class CapitalizeConverter : IValueConverter
{
	public static CapitalizeConverter Instance { get; } = new();

	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
		value is string text ? DisplayText.Capitalize(text, culture) : value;

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException();
	}
}
