using System.Globalization;
using Avalonia.Data;
using FluentAssertions;
using WorkTracker.Avalonia.Converters;

namespace WorkTracker.Avalonia.Tests.Converters;

public class HoursConverterTests
{
	private static readonly CultureInfo Czech = CultureInfo.GetCultureInfo("cs-CZ");

	[Theory]
	[InlineData("cs-CZ", "7,5")]
	[InlineData("en-US", "7.5")]
	public void Convert_UsesTheDecimalSeparatorOfTheCulture(string culture, string expected)
	{
		HoursConverter.Instance.Convert(7.5, typeof(string), null, CultureInfo.GetCultureInfo(culture)).Should().Be(expected);
	}

	[Theory]
	[InlineData("7,5", 7.5)]
	[InlineData("7.5", 7.5)]
	[InlineData(" 8 ", 8)]
	[InlineData("-1", -1)]
	public void ConvertBack_ReadsEitherDecimalSeparator(string text, double expected)
	{
		HoursConverter.Instance.ConvertBack(text, typeof(double), null, Czech).Should().Be(expected);
	}

	[Theory]
	[InlineData("")]
	[InlineData("abc")]
	[InlineData("1,000.5")]
	public void ConvertBack_OtherText_ChangesNothing(string text)
	{
		HoursConverter.Instance.ConvertBack(text, typeof(double), null, Czech).Should().BeSameAs(BindingOperations.DoNothing);
	}
}
