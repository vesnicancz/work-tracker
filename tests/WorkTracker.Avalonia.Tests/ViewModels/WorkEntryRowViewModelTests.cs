using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Tests.Common.Builders;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class WorkEntryRowViewModelTests
{
	private static readonly DateTime Day = new(2026, 1, 15);

	private static ILocalizationService CreateLocalization()
	{
		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l.GetFormattedString("DurationMinutes", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => string.Format("{0} min", args));
		localization.Setup(l => l.GetFormattedString("DurationHoursMinutes", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => string.Format("{0} h {1:00} min", args));
		return localization.Object;
	}

	[Fact]
	public void FinishedEntry_ShowsTimesAndLongDuration()
	{
		var entry = new WorkEntryBuilder()
			.WithTicketId("PROJ-1")
			.WithDescription("Work")
			.WithTimes(Day.AddHours(8).AddMinutes(30), Day.AddHours(10).AddMinutes(15))
			.Build();

		var row = new WorkEntryRowViewModel(entry, 0, CreateLocalization(), Day.AddHours(12));

		row.Entry.Should().BeSameAs(entry);
		row.TicketId.Should().Be("PROJ-1");
		row.HasTicket.Should().BeTrue();
		row.Description.Should().Be("Work");
		row.StartText.Should().Be("8:30");
		row.EndText.Should().Be("10:15");
		row.IsActive.Should().BeFalse();
		row.DurationText.Should().Be("1 h 45 min");
	}

	[Fact]
	public void ActiveEntry_ShowsClockAndNoEnd()
	{
		var entry = new WorkEntryBuilder().WithTicketId(null).WithStartTime(Day.AddHours(9)).Active().Build();

		var row = new WorkEntryRowViewModel(entry, -1, CreateLocalization(), Day.AddHours(9).AddMinutes(42).AddSeconds(18));

		row.IsActive.Should().BeTrue();
		row.HasTicket.Should().BeFalse();
		row.EndText.Should().BeNull();
		row.DurationText.Should().Be("0:42:18");
	}

	[Fact]
	public void Refresh_UpdatesTheClockOfAnActiveRow()
	{
		var entry = new WorkEntryBuilder().WithStartTime(Day.AddHours(9)).Active().Build();
		var row = new WorkEntryRowViewModel(entry, 0, CreateLocalization(), Day.AddHours(9));
		var raised = new List<string?>();
		row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

		row.Refresh(Day.AddHours(10).AddSeconds(5));

		row.DurationText.Should().Be("1:00:05");
		raised.Should().Contain(nameof(WorkEntryRowViewModel.DurationText));
	}

	[Theory]
	[InlineData(0, true, false)]
	[InlineData(1, false, true)]
	[InlineData(2, false, false)]
	[InlineData(-1, false, false)]
	public void ProjectRank_SelectsPrimaryAndSecondary(int rank, bool primary, bool secondary)
	{
		var entry = new WorkEntryBuilder().Build();

		var row = new WorkEntryRowViewModel(entry, rank, CreateLocalization(), Day);

		row.IsPrimaryProject.Should().Be(primary);
		row.IsSecondaryProject.Should().Be(secondary);
	}

	[Fact]
	public void UpdateProjectRank_RaisesChange()
	{
		var row = new WorkEntryRowViewModel(new WorkEntryBuilder().Build(), 1, CreateLocalization(), Day);
		var raised = new List<string?>();
		row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

		row.UpdateProjectRank(0);

		row.IsPrimaryProject.Should().BeTrue();
		raised.Should().Contain([nameof(WorkEntryRowViewModel.IsPrimaryProject), nameof(WorkEntryRowViewModel.IsSecondaryProject)]);
	}
}
