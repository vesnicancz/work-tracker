using System.Globalization;
using Avalonia.Data.Converters;

namespace WorkTracker.Avalonia.Converters;

/// <summary>
/// DatePicker holds a <see cref="DateTimeOffset"/>, the view models a local <see cref="DateTime"/>.
/// Only the date takes part, so the offset is the one of the local zone on that day.
/// </summary>
public class DateTimeToOffsetConverter : IValueConverter
{
	public static readonly DateTimeToOffsetConverter Instance = new();

	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		return value is DateTime date
			? new DateTimeOffset(DateTime.SpecifyKind(date.Date, DateTimeKind.Local))
			: null;
	}

	public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (value is DateTimeOffset offset)
		{
			return offset.Date;
		}

		// A cleared picker: nothing for a date that can be empty, no change for one that cannot
		return Nullable.GetUnderlyingType(targetType) != null ? null : global::Avalonia.Data.BindingOperations.DoNothing;
	}
}
