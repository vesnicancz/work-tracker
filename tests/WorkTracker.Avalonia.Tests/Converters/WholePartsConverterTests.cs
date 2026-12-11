using System.Globalization;
using FluentAssertions;
using WorkTracker.Avalonia.Converters;

namespace WorkTracker.Avalonia.Tests.Converters;

public class WholePartsConverterTests
{
	private static object? Convert(object? value) =>
		WholePartsConverter.Instance.Convert(value, typeof(string), null, CultureInfo.InvariantCulture);

	[Fact]
	public void Convert_KeepsEachPartWhole_AndLeavesABreakAfterTheSeparator()
	{
		Convert(".NET 10.0.1 · Windows 11 (build 26100)")
			.Should().Be(".NET\u00A010.0.1\u00A0· \u200BWindows\u00A011\u00A0(build\u00A026100)");
	}

	[Fact]
	public void Convert_OfOnePart_OnlyJoinsItsWords()
	{
		Convert("Version 1.6.0").Should().Be("Version\u00A01.6.0");
	}

	[Fact]
	public void Convert_JoinsAHyphenToWhatFollows()
	{
		Convert("1.20.1-alpha.3").Should().Be("1.20.1-\u2060alpha.3");
	}

	[Fact]
	public void Convert_OfNoText_GivesItBack()
	{
		Convert(null).Should().BeNull();
	}
}
