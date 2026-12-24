using FluentAssertions;
using Moq;
using WorkTracker.Application.Common;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;
using WorkTracker.Tests.Common.Builders;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class AlertsTests
{
	private static readonly DateTime Day = new(2025, 1, 1);

	private readonly Mock<ILocalizationService> _localization = new();

	public AlertsTests()
	{
		_localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
		_localization.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
			.Returns((string key, object[] args) => $"{key}({string.Join("|", args)})");
	}

	[Fact]
	public void Failure_SaysWhyInTheText_WithoutDetails()
	{
		var alert = Alerts.Failure("FailedToStopWork", Result.Failure("The end is before the start."), _localization.Object);

		alert.Should().Be(new Alert("FailedToStopWork", "The end is before the start.", AlertKind.Error, "ButtonOK"));
	}

	[Fact]
	public void UnexpectedFailure_KeepsTheExceptionInTheDetails()
	{
		var alert = Alerts.UnexpectedFailure("FailedToStartWork", new InvalidOperationException("Boom"), _localization.Object);

		alert.Should().Be(new Alert("FailedToStartWork", "AlertUnexpected", AlertKind.Error, "ButtonOK",
			Details: "InvalidOperationException: Boom"));
	}

	[Fact]
	public void DeleteEntry_WithTicket_NamesTheTicket_AndSaysWhatAndWhen()
	{
		var entry = new WorkEntryBuilder().WithTicketId("DEMO-151").WithDescription("Code review")
			.WithTimes(Day.AddHours(9.5), Day.AddHours(11) + TimeSpan.FromMinutes(10)).Build();

		var alert = Alerts.DeleteEntry(entry, Day.AddHours(16), _localization.Object);

		alert.Title.Should().Be("DeleteEntryTitle(DEMO-151)");
		alert.Message.Should().Be("Code review · 9:30–11:10 (DurationHoursMinutes(1|40))\nDeleteEntryNoUndo");
		alert.Kind.Should().Be(AlertKind.Destructive);
		alert.PrimaryButton.Should().Be("Delete");
		alert.CancelButton.Should().Be("Cancel");
	}

	[Fact]
	public void DeleteEntry_WithoutTicket_NamesTheDescription_AndLeavesItOutOfTheText()
	{
		var entry = new WorkEntryBuilder().WithTicketId(null).WithDescription("Standup")
			.WithTimes(Day.AddHours(9), Day.AddHours(9.25)).Build();

		var alert = Alerts.DeleteEntry(entry, Day.AddHours(16), _localization.Object);

		alert.Title.Should().Be("DeleteEntryTitleDescription(Standup)");
		alert.Message.Should().Be("9:00–9:15 (DurationMinutes(15))\nDeleteEntryNoUndo");
	}

	[Fact]
	public void DeleteEntry_StillRunning_RunsUntilNow()
	{
		var entry = new WorkEntryBuilder().WithTicketId("DEMO-1").WithDescription(null)
			.WithStartTime(Day.AddHours(15)).WithEndTime(null).Build();

		var alert = Alerts.DeleteEntry(entry, Day.AddHours(16), _localization.Object);

		alert.Message.Should().Be("15:00–TimeNow (DurationHoursMinutes(1|0))\nDeleteEntryNoUndo");
	}

	[Fact]
	public void DatabaseUnavailable_PointsAtTheFile_AndOffersToTryAgain()
	{
		var alert = Alerts.DatabaseUnavailable(@"D:\data\worktracker.db", _localization.Object);

		alert.Should().Be(new Alert("DatabaseUnavailableTitle", "DatabaseUnavailableMessage", AlertKind.Warning,
			"ButtonRetry", "ButtonQuit", new AlertNotice("DatabaseUnavailableFile", @"D:\data\worktracker.db")));
	}

	[Fact]
	public void StartupFailure_OnlyQuits()
	{
		var alert = Alerts.StartupFailure(new IOException("Disk full"), _localization.Object);

		alert.Should().Be(new Alert("StartupErrorTitle", "AlertUnexpected", AlertKind.Error, "ButtonQuit",
			Details: "IOException: Disk full"));
	}
}
