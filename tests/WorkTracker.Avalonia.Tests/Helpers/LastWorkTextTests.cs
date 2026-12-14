using System.Globalization;
using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;
using WorkTracker.Tests.Common.Builders;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class LastWorkTextTests
{
	private static readonly DateTime Now = new(2026, 12, 9, 17, 12, 0);

	private readonly Mock<ILocalizationService> _localization = new();

	public LastWorkTextTests()
	{
		_localization.SetupGet(l => l.CurrentCulture).Returns(new CultureInfo("cs-CZ"));
		_localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
		_localization.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
			.Returns((string key, object[] args) => $"{key}({string.Join("|", args)})");
	}

	[Fact]
	public void Format_Today_SaysTodayWithTheTimes()
	{
		var entry = new WorkEntryBuilder().WithTimes(Now.Date.AddHours(9), Now.Date.AddHours(10.5)).Build();

		LastWorkText.Format(entry, Now, _localization.Object).Should().Be("LastWorkToday(9:00–10:30)");
	}

	[Fact]
	public void Format_Yesterday_SaysYesterdayWithTheTimes()
	{
		var entry = new WorkEntryBuilder().WithTimes(Now.Date.AddDays(-1).AddHours(16.5), Now.Date.AddDays(-1).AddHours(17.75)).Build();

		LastWorkText.Format(entry, Now, _localization.Object).Should().Be("LastWorkYesterday(16:30–17:45)");
	}

	[Fact]
	public void Format_Earlier_SaysTheDate()
	{
		var entry = new WorkEntryBuilder().WithTimes(new DateTime(2026, 12, 4, 8, 5, 0), new DateTime(2026, 12, 4, 12, 0, 0)).Build();

		LastWorkText.Format(entry, Now, _localization.Object).Should().Be("LastWorkOn(4. prosince|8:05–12:00)");
	}

	/// <summary>
	/// The day is the day the work started, so work over midnight is yesterday's.
	/// </summary>
	[Fact]
	public void Format_OverMidnight_GoesByTheStart()
	{
		var entry = new WorkEntryBuilder().WithTimes(Now.Date.AddHours(-1), Now.Date.AddHours(1)).Build();

		LastWorkText.Format(entry, Now, _localization.Object).Should().Be("LastWorkYesterday(23:00–1:00)");
	}
}
