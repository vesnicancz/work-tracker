using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace WorkTracker.Avalonia.Converters;

/// <summary>
/// Shows a number of hours in the culture of the application, and reads it back with either a decimal
/// comma or a decimal point, so "7,5" and "7.5" both work whatever the language. Text that is not a
/// number changes nothing.
/// </summary>
public sealed class HoursConverter : IValueConverter
{
	public static HoursConverter Instance { get; } = new();

	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
		value is double hours ? hours.ToString(culture) : value;

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (value is string text
			&& double.TryParse(text.Trim().Replace(",", "."), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var hours))
		{
			return hours;
		}

		return BindingOperations.DoNothing;
	}
}
