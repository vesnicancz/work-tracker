using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class DurationFormatterTests
{
	private static ILocalizationService CreateLocalization()
	{
		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l.GetFormattedString("DurationMinutes", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => string.Format("{0} min", args));
		localization.Setup(l => l.GetFormattedString("DurationHoursMinutes", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => string.Format("{0} h {1:00} min", args));
		localization.Setup(l => l.GetFormattedString("DurationHours", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => string.Format("{0} h", args));
		return localization.Object;
	}

	[Theory]
	[InlineData(8 * 60, "8 h")]
	[InlineData(24 * 60, "24 h")]
	[InlineData(7 * 60 + 30, "7 h 30 min")]
	[InlineData(30, "30 min")]
	public void FormatTarget_LeavesOutTheMinutesOfWholeHours(int minutes, string expected)
	{
		DurationFormatter.FormatTarget(TimeSpan.FromMinutes(minutes), CreateLocalization()).Should().Be(expected);
	}

	[Theory]
	[InlineData(0, "0 min")]
	[InlineData(30 * 60, "30 min")]
	[InlineData(59 * 60 + 59, "59 min")]
	[InlineData(60 * 60, "1 h 00 min")]
	[InlineData(105 * 60, "1 h 45 min")]
	[InlineData(2 * 3600, "2 h 00 min")]
	[InlineData(25 * 3600 + 5 * 60 + 30, "25 h 05 min")]
	public void FormatLong_UsesMinutesUnderAnHourAndTruncatesSeconds(int seconds, string expected)
	{
		DurationFormatter.FormatLong(TimeSpan.FromSeconds(seconds), CreateLocalization()).Should().Be(expected);
	}

	[Theory]
	[InlineData(0, "0:00:00")]
	[InlineData(42 * 60 + 18, "0:42:18")]
	[InlineData(12 * 3600 + 3 * 60 + 7, "12:03:07")]
	[InlineData(30 * 3600, "30:00:00")]
	public void FormatClock_HasUnpaddedHours(int seconds, string expected)
	{
		DurationFormatter.FormatClock(TimeSpan.FromSeconds(seconds)).Should().Be(expected);
	}

	[Theory]
	[InlineData(0, "0:00")]
	[InlineData(59, "0:00")]
	[InlineData(42 * 60 + 18, "0:42")]
	[InlineData(3600, "1:00")]
	[InlineData(27 * 3600 + 5 * 60, "27:05")]
	public void FormatHoursMinutes_HasUnpaddedHoursAndNoSeconds(int seconds, string expected)
	{
		DurationFormatter.FormatHoursMinutes(TimeSpan.FromSeconds(seconds)).Should().Be(expected);
	}
}
