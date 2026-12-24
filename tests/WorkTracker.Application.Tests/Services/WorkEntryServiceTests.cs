using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using WorkTracker.Application.DTOs;
using WorkTracker.Application.Common;
using WorkTracker.Application.Interfaces;
using WorkTracker.Domain.Services;
using WorkTracker.Application.Services;
using WorkTracker.Domain.Entities;
using WorkTracker.Domain.Interfaces;

namespace WorkTracker.Application.Tests.Services;

public class WorkEntryServiceTests
{
	private readonly Mock<IWorkEntryRepository> _mockRepository;
	private readonly Mock<IUnitOfWork> _mockUnitOfWork;
	private readonly Mock<IUnitOfWorkFactory> _mockUnitOfWorkFactory;
	private readonly Mock<ILogger<WorkEntryService>> _mockLogger;
	private readonly WorkEntryService _service;

	public WorkEntryServiceTests()
	{
		_mockRepository = new Mock<IWorkEntryRepository>();
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([]);
		// UoW mock exposes the SAME repository mock so existing setups/verifications
		// continue to work regardless of whether the service uses _repository or uow.WorkEntries.
		_mockUnitOfWork = new Mock<IUnitOfWork>();
		_mockUnitOfWork.Setup(u => u.WorkEntries).Returns(_mockRepository.Object);
		_mockUnitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
		_mockUnitOfWorkFactory = new Mock<IUnitOfWorkFactory>();
		_mockUnitOfWorkFactory.Setup(f => f.CreateAsync(It.IsAny<CancellationToken>())).ReturnsAsync(_mockUnitOfWork.Object);
		_mockLogger = new Mock<ILogger<WorkEntryService>>();
		_service = new WorkEntryService(_mockRepository.Object, _mockUnitOfWorkFactory.Object, TimeProvider.System, _mockLogger.Object);
	}

	private void SetupEntriesFromStart(params WorkEntry[] entries)
	{
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(null, It.IsAny<DateTime>(), null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(entries);
		foreach (var entry in entries)
		{
			_mockRepository
				.Setup(r => r.GetByIdAsync(entry.Id, It.IsAny<CancellationToken>()))
				.ReturnsAsync(entry);
		}

		_mockRepository
			.Setup(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry entry, CancellationToken _) => entry);
	}

	private static DateTime CurrentMinute()
	{
		var now = DateTime.Now;
		return new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);
	}

	[Fact]
	public async Task StartWorkAsync_WithValidTicketId_ShouldReturnSuccess()
	{
		// Arrange
		var ticketId = "PROJ-123";
		var description = "Working on feature";
		SetupEntriesFromStart();

		// Act
		var result = await _service.StartWorkAsync(ticketId, null, description, cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value.Should().NotBeNull();
		result.Value!.TicketId.Should().Be(ticketId);
		result.Value.Description.Should().Be(description);
		result.Value.IsActive.Should().BeTrue();
		_mockRepository.Verify(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StartWorkAsync_WithoutTicketIdAndDescription_ShouldReturnFailure()
	{
		// Act
		var result = await _service.StartWorkAsync(null, null, null, cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("Both ticket ID and description cannot be empty");
		_mockRepository.Verify(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task StartWorkAsync_WithActiveEntry_ShouldAutoStopPrevious()
	{
		// Arrange
		var start = CurrentMinute();
		var existingEntry = WorkEntry.Reconstitute(1, "PROJ-100", start.AddHours(-2), null, null, true, DateTime.MinValue);
		SetupEntriesFromStart(existingEntry);

		// Act
		var result = await _service.StartWorkAsync("PROJ-123", start, "New work", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_mockRepository.Verify(r => r.UpdateAsync(It.Is<WorkEntry>(e =>
			e.Id == 1 && e.IsActive == false && e.EndTime == start), It.IsAny<CancellationToken>()), Times.Once);
		_mockRepository.Verify(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StartWorkAsync_DuringMeetingWithEndTime_ShouldEndMeetingAtStart()
	{
		// Arrange — a meeting taken over from the calendar has its end set up front, so it is not
		// the active entry, but it is still running when the new work starts
		var start = CurrentMinute();
		var meeting = WorkEntry.Reconstitute(1, null, start.AddMinutes(-30), start.AddMinutes(30), "Standup", false, DateTime.MinValue);
		SetupEntriesFromStart(meeting);

		// Act
		var result = await _service.StartWorkAsync("PROJ-123", start, "New work", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value.IsActive.Should().BeTrue();
		_mockRepository.Verify(r => r.UpdateAsync(It.Is<WorkEntry>(e => e.Id == 1 && e.EndTime == start), It.IsAny<CancellationToken>()), Times.Once);
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StartWorkAsync_WithActiveEntryAndRunningMeeting_ShouldEndBothAtStart()
	{
		// Arrange
		var start = CurrentMinute();
		var active = WorkEntry.Reconstitute(1, "PROJ-100", start.AddHours(-2), null, null, true, DateTime.MinValue);
		var meeting = WorkEntry.Reconstitute(2, null, start.AddMinutes(-30), start.AddMinutes(30), "Standup", false, DateTime.MinValue);
		SetupEntriesFromStart(active, meeting);

		// Act
		var result = await _service.StartWorkAsync("PROJ-123", start, "New work", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_mockRepository.Verify(r => r.UpdateAsync(It.Is<WorkEntry>(e => e.Id == 1 && e.EndTime == start), It.IsAny<CancellationToken>()), Times.Once);
		_mockRepository.Verify(r => r.UpdateAsync(It.Is<WorkEntry>(e => e.Id == 2 && e.EndTime == start), It.IsAny<CancellationToken>()), Times.Once);
		_mockUnitOfWorkFactory.Verify(f => f.CreateAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StartWorkAsync_WithMeetingPlannedLater_ShouldStartAndLeaveMeetingAlone()
	{
		// Arrange — an open-ended entry only claims its start; the later meeting is checked on stop
		var start = CurrentMinute();
		var meeting = WorkEntry.Reconstitute(1, null, start.AddHours(2), start.AddHours(3), "Review", false, DateTime.MinValue);
		SetupEntriesFromStart(meeting);

		// Act
		var result = await _service.StartWorkAsync("PROJ-123", start, "New work", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
		_mockRepository.Verify(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StartWorkAsync_WithEntryStartingSameMinute_ShouldReturnFailure()
	{
		// Arrange — closing it at the new start would leave it with zero length
		var start = CurrentMinute();
		var meeting = WorkEntry.Reconstitute(1, null, start, start.AddHours(1), "Standup", false, DateTime.MinValue);
		SetupEntriesFromStart(meeting);

		// Act
		var result = await _service.StartWorkAsync("PROJ-123", start, "Test", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("overlaps");
		_mockRepository.Verify(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task StartWorkAsync_BeforeActiveEntryStarted_ShouldReturnFailure()
	{
		// Arrange — the active entry can't be closed before it began
		var start = CurrentMinute().AddHours(-3);
		var active = WorkEntry.Reconstitute(1, "PROJ-100", start.AddHours(1), null, null, true, DateTime.MinValue);
		SetupEntriesFromStart(active);

		// Act
		var result = await _service.StartWorkAsync("PROJ-123", start, "Test", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("overlaps");
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
		_mockRepository.Verify(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task StartWorkAsync_WithEndTime_OverlappingEntry_ShouldReturnFailure()
	{
		// Arrange
		var start = CurrentMinute().AddHours(-2);
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(null, start, start.AddHours(1), It.IsAny<CancellationToken>()))
			.ReturnsAsync([WorkEntry.Reconstitute(2, "PROJ-9", start.AddMinutes(30), start.AddMinutes(45), "Other", false, start)]);

		// Act
		var result = await _service.StartWorkAsync("PROJ-123", start, "Test", start.AddHours(1), TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("overlaps");
		_mockRepository.Verify(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task StopWorkAsync_WithActiveEntry_ShouldReturnSuccess()
	{
		// Arrange
		var activeEntry = WorkEntry.Reconstitute(1, "PROJ-123", DateTime.Now.AddHours(-2), null, null, true, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetActiveWorkEntryAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(activeEntry);
		_mockRepository
			.Setup(r => r.HasOverlappingEntriesAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(false);

		// Act
		var result = await _service.StopWorkAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value.Should().NotBeNull();
		result.Value!.IsActive.Should().BeFalse();
		result.Value.EndTime.Should().NotBeNull();
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StopWorkAsync_WithoutActiveEntry_ShouldReturnFailure()
	{
		// Arrange
		_mockRepository
			.Setup(r => r.GetActiveWorkEntryAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry?)null);

		// Act
		var result = await _service.StopWorkAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("No active work entry found");
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task StopWorkAsync_WithEndTimeBeforeStartTime_ShouldReturnFailure()
	{
		// Arrange
		var activeEntry = WorkEntry.Reconstitute(1, "PROJ-123", DateTime.Now, null, null, true, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetActiveWorkEntryAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(activeEntry);

		// Act
		var result = await _service.StopWorkAsync(DateTime.Now.AddHours(-1), TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("Invalid end time");
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task GetActiveWorkAsync_ShouldReturnActiveEntry()
	{
		// Arrange
		var activeEntry = WorkEntry.Reconstitute(1, "PROJ-123", DateTime.Now, null, null, true, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetActiveWorkEntryAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(activeEntry);

		// Act
		var result = await _service.GetActiveWorkAsync(TestContext.Current.CancellationToken);

		// Assert
		result.Should().NotBeNull();
		result!.IsActive.Should().BeTrue();
		result.TicketId.Should().Be("PROJ-123");
	}

	[Fact]
	public async Task UpdateWorkEntryAsync_WithValidData_ShouldReturnSuccess()
	{
		// Arrange
		var existingEntry = WorkEntry.Reconstitute(1, "PROJ-123", DateTime.Now.AddHours(-2), DateTime.Now, null, false, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(existingEntry);
		_mockRepository
			.Setup(r => r.HasOverlappingEntriesAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(false);

		// Act
		var result = await _service.UpdateWorkEntryAsync(1, "PROJ-456", DateTime.Now.AddHours(-3), DateTime.Now.AddHours(-1), "Updated", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value.Should().NotBeNull();
		result.Value!.TicketId.Should().Be("PROJ-456");
		result.Value.Description.Should().Be("Updated");
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task EditWorkEntryAsync_KeepsWhatIsLeftOut()
	{
		// Arrange
		var start = new DateTime(2026, 3, 2, 9, 0, 0);
		var end = new DateTime(2026, 3, 2, 11, 0, 0);
		var existingEntry = WorkEntry.Reconstitute(1, "PROJ-123", start, end, "Original", false, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(existingEntry);

		// Act
		var result = await _service.EditWorkEntryAsync(1, new WorkEntryChanges(Description: "Updated"), TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value.TicketId.Should().Be("PROJ-123");
		result.Value.StartTime.Should().Be(start);
		result.Value.EndTime.Should().Be(end);
		result.Value.IsActive.Should().BeFalse();
		result.Value.Description.Should().Be("Updated");
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task ShiftActiveWorkStartAsync_MovesOnlyTheStartOfWhatIsRunning()
	{
		// Arrange
		var start = new DateTime(2026, 3, 2, 9, 0, 0);
		var active = WorkEntry.Reconstitute(1, "PROJ-123", start, null, "Coding", true, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetActiveWorkEntryAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(active);

		// Act
		var result = await _service.ShiftActiveWorkStartAsync(TimeSpan.FromMinutes(-5), TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value.StartTime.Should().Be(start.AddMinutes(-5));
		result.Value.EndTime.Should().BeNull();
		result.Value.IsActive.Should().BeTrue();
		result.Value.TicketId.Should().Be("PROJ-123");
		result.Value.Description.Should().Be("Coding");
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task ShiftActiveWorkStartAsync_WhenNothingRuns_FailsInsteadOfReopeningAnEntry()
	{
		// Act
		var result = await _service.ShiftActiveWorkStartAsync(TimeSpan.FromMinutes(-5), TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.ErrorDetail.Should().Be(WorkEntryErrors.NoActiveWork);
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task ShiftActiveWorkStartAsync_WhenTheNewStartOverlaps_ChangesNothing()
	{
		// Arrange
		var active = WorkEntry.Reconstitute(1, "PROJ-123", new DateTime(2026, 3, 2, 9, 0, 0), null, "Coding", true, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetActiveWorkEntryAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(active);
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(1, It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([WorkEntry.Reconstitute(2, "PROJ-9", new DateTime(2026, 3, 2, 8, 50, 0), new DateTime(2026, 3, 2, 8, 58, 0), "Other", false, DateTime.MinValue)]);

		// Act
		var result = await _service.ShiftActiveWorkStartAsync(TimeSpan.FromMinutes(-5), TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.ErrorDetail.Should().Be(WorkEntryErrors.Overlap);
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task UpdateWorkEntryAsync_WithNonExistentId_ShouldReturnFailure()
	{
		// Arrange
		_mockRepository
			.Setup(r => r.GetByIdAsync(999, It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry?)null);

		// Act
		var result = await _service.UpdateWorkEntryAsync(999, "PROJ-123", DateTime.Now, null, null, TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("not found");
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task DeleteWorkEntryAsync_WithValidId_ShouldReturnSuccess()
	{
		// Arrange
		var existingEntry = WorkEntry.Reconstitute(1, "PROJ-123", DateTime.Now, null, null, false, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(existingEntry);

		// Act
		var result = await _service.DeleteWorkEntryAsync(1, TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_mockRepository.Verify(r => r.DeleteAsync(1, It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task DeleteWorkEntryAsync_WithNonExistentId_ShouldReturnFailure()
	{
		// Arrange
		_mockRepository
			.Setup(r => r.GetByIdAsync(999, It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry?)null);

		// Act
		var result = await _service.DeleteWorkEntryAsync(999, TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("not found");
		_mockRepository.Verify(r => r.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task GetWorkEntriesByDateAsync_ShouldReturnEntries()
	{
		// Arrange
		var date = DateTime.Today;
		var entries = new List<WorkEntry>
		{
			WorkEntry.Reconstitute(1, "PROJ-123", date.AddHours(9), null, null, true, DateTime.MinValue),
			WorkEntry.Reconstitute(2, "PROJ-124", date.AddHours(13), null, null, true, DateTime.MinValue)
		};
		_mockRepository
			.Setup(r => r.GetByDateAsync(date, It.IsAny<CancellationToken>()))
			.ReturnsAsync(entries);

		// Act
		var result = await _service.GetWorkEntriesByDateAsync(date, TestContext.Current.CancellationToken);

		// Assert
		result.Should().NotBeNull();
		result.Should().HaveCount(2);
		result.First().TicketId.Should().Be("PROJ-123");
	}

	[Fact]
	public async Task GetWorkEntriesByDateRangeAsync_ShouldReturnEntries()
	{
		// Arrange
		var startDate = DateTime.Today;
		var endDate = DateTime.Today.AddDays(7);
		var entries = new List<WorkEntry>
		{
			WorkEntry.Reconstitute(1, "PROJ-123", startDate, null, null, true, DateTime.MinValue),
			WorkEntry.Reconstitute(2, "PROJ-124", startDate.AddDays(3), null, null, true, DateTime.MinValue)
		};
		_mockRepository
			.Setup(r => r.GetByDateRangeAsync(startDate, endDate, It.IsAny<CancellationToken>()))
			.ReturnsAsync(entries);

		// Act
		var result = await _service.GetWorkEntriesByDateRangeAsync(startDate, endDate, TestContext.Current.CancellationToken);

		// Assert
		result.Should().NotBeNull();
		result.Should().HaveCount(2);
	}

	[Fact]
	public async Task ComputeOverlapResolutionAsync_NoOverlaps_ReturnsEmptyPlan()
	{
		// Arrange
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new List<WorkEntry>());

		// Act
		var plan = await _service.ComputeOverlapResolutionAsync(null, new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), TestContext.Current.CancellationToken);

		// Assert
		plan.HasAdjustments.Should().BeFalse();
		plan.Adjustments.Should().BeEmpty();
	}

	[Fact]
	public async Task ComputeOverlapResolutionAsync_HeadOverlap_ReturnsTrimEnd()
	{
		// Arrange
		// Existing: 9:00-11:00, candidate: 10:00-12:00 → existing end overlaps with candidate start → TrimEnd existing to 10:00
		var existing = WorkEntry.Reconstitute(1, "PROJ-100", new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), "Existing", false, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new List<WorkEntry> { existing });

		// Act
		var plan = await _service.ComputeOverlapResolutionAsync(null, new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 12, 0, 0), TestContext.Current.CancellationToken);

		// Assert
		plan.HasAdjustments.Should().BeTrue();
		plan.Adjustments.Should().HaveCount(1);
		var adjustment = plan.Adjustments[0];
		adjustment.WorkEntryId.Should().Be(1);
		adjustment.Kind.Should().Be(OverlapAdjustmentKind.TrimEnd);
		adjustment.NewEnd.Should().Be(new DateTime(2026, 1, 15, 10, 0, 0));
		adjustment.OriginalStart.Should().Be(new DateTime(2026, 1, 15, 9, 0, 0));
		adjustment.OriginalEnd.Should().Be(new DateTime(2026, 1, 15, 11, 0, 0));
	}

	[Fact]
	public async Task ComputeOverlapResolutionAsync_TailOverlap_ReturnsTrimStart()
	{
		// Arrange
		// Existing: 10:00-12:00, candidate: 9:00-11:00 → candidate end overlaps with existing start → TrimStart existing to 11:00
		var existing = WorkEntry.Reconstitute(2, "PROJ-101", new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 12, 0, 0), "Existing", false, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new List<WorkEntry> { existing });

		// Act
		var plan = await _service.ComputeOverlapResolutionAsync(null, new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), TestContext.Current.CancellationToken);

		// Assert
		plan.HasAdjustments.Should().BeTrue();
		plan.Adjustments.Should().HaveCount(1);
		var adjustment = plan.Adjustments[0];
		adjustment.WorkEntryId.Should().Be(2);
		adjustment.Kind.Should().Be(OverlapAdjustmentKind.TrimStart);
		adjustment.NewStart.Should().Be(new DateTime(2026, 1, 15, 11, 0, 0));
		adjustment.OriginalStart.Should().Be(new DateTime(2026, 1, 15, 10, 0, 0));
		adjustment.OriginalEnd.Should().Be(new DateTime(2026, 1, 15, 12, 0, 0));
	}

	[Fact]
	public async Task ComputeOverlapResolutionAsync_CompleteCover_ReturnsDelete()
	{
		// Arrange
		// Existing: 10:00-10:30, candidate: 9:00-11:00 → candidate fully contains existing → Delete
		var existing = WorkEntry.Reconstitute(3, "PROJ-102", new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 10, 30, 0), "Short task", false, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new List<WorkEntry> { existing });

		// Act
		var plan = await _service.ComputeOverlapResolutionAsync(null, new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), TestContext.Current.CancellationToken);

		// Assert
		plan.HasAdjustments.Should().BeTrue();
		plan.Adjustments.Should().HaveCount(1);
		var adjustment = plan.Adjustments[0];
		adjustment.WorkEntryId.Should().Be(3);
		adjustment.Kind.Should().Be(OverlapAdjustmentKind.Delete);
		adjustment.NewStart.Should().BeNull();
		adjustment.NewEnd.Should().BeNull();
	}

	[Fact]
	public async Task ComputeOverlapResolutionAsync_CandidateInsideExisting_ReturnsSplit()
	{
		// Arrange
		// Existing: 9:00-15:00, candidate: 11:00-13:00 → candidate is inside existing → Split into 9:00-11:00 and 13:00-15:00
		var existing = WorkEntry.Reconstitute(4, "PROJ-103", new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 15, 0, 0), "Long task", false, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new List<WorkEntry> { existing });

		// Act
		var plan = await _service.ComputeOverlapResolutionAsync(null, new DateTime(2026, 1, 15, 11, 0, 0), new DateTime(2026, 1, 15, 13, 0, 0), TestContext.Current.CancellationToken);

		// Assert
		plan.HasAdjustments.Should().BeTrue();
		plan.Adjustments.Should().HaveCount(1);
		var adjustment = plan.Adjustments[0];
		adjustment.WorkEntryId.Should().Be(4);
		adjustment.Kind.Should().Be(OverlapAdjustmentKind.Split);
		// NewEnd = candidateStart = first half ends at 11:00
		adjustment.NewEnd.Should().Be(new DateTime(2026, 1, 15, 11, 0, 0));
		// NewStart = candidateEnd = second half starts at 13:00
		adjustment.NewStart.Should().Be(new DateTime(2026, 1, 15, 13, 0, 0));
		adjustment.OriginalStart.Should().Be(new DateTime(2026, 1, 15, 9, 0, 0));
		adjustment.OriginalEnd.Should().Be(new DateTime(2026, 1, 15, 15, 0, 0));
	}

	[Fact]
	public async Task ComputeOverlapResolutionAsync_TrimResultsTooShort_PromotesToDelete()
	{
		// Arrange
		// Existing: 10:00-10:00:30 (30 seconds long, sub-minute), candidate: 9:00-11:00
		// After rounding candidate times: 9:00-11:00. Existing is fully covered (candidateStart <= existingStart && candidateEnd >= existingEnd) → Delete
		// Use an existing entry where remaining time after trim would be < 1 minute:
		// Existing: 10:00-10:00 (same start/end — degenerate), or use existing 9:59-10:01 with candidate 10:00-11:00
		// → remaining = candidateStart(10:00) - existingStart(9:59) = 1 minute exactly, not < 1 min
		// Use existing 9:59:30-10:01 reconstituted with seconds, candidate 10:00-11:00
		// → remaining after TrimEnd = 10:00 - 9:59:30 = 30 seconds < 1 minute → Delete
		var existing = WorkEntry.Reconstitute(5, "PROJ-104", new DateTime(2026, 1, 15, 9, 59, 30), new DateTime(2026, 1, 15, 10, 1, 0), "Tiny task", false, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new List<WorkEntry> { existing });

		// Act
		var plan = await _service.ComputeOverlapResolutionAsync(null, new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), TestContext.Current.CancellationToken);

		// Assert
		plan.HasAdjustments.Should().BeTrue();
		plan.Adjustments.Should().HaveCount(1);
		var adjustment = plan.Adjustments[0];
		adjustment.WorkEntryId.Should().Be(5);
		adjustment.Kind.Should().Be(OverlapAdjustmentKind.Delete);
	}

	[Fact]
	public async Task ComputeOverlapResolutionAsync_ActiveEntry_WithCompletedCandidate_ReturnsTrimEnd()
	{
		// Arrange
		// Existing active entry from 9:00 (no EndTime → MaxValue).
		// Candidate is a completed entry 10:00-11:00 (e.g. calendar meeting).
		// Active entries are never split — they get TrimEnd instead.
		var existingActive = WorkEntry.Reconstitute(6, "PROJ-105", new DateTime(2026, 1, 15, 9, 0, 0), null, "Active task", true, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new List<WorkEntry> { existingActive });

		// Act — completed candidate (with endTime) inserted while active entry runs
		var plan = await _service.ComputeOverlapResolutionAsync(null, new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), TestContext.Current.CancellationToken);

		// Assert — active entry gets TrimEnd (stopped), not Split
		plan.HasAdjustments.Should().BeTrue();
		plan.Adjustments.Should().HaveCount(1);
		var adjustment = plan.Adjustments[0];
		adjustment.WorkEntryId.Should().Be(6);
		adjustment.Kind.Should().Be(OverlapAdjustmentKind.TrimEnd);
		adjustment.NewEnd.Should().Be(new DateTime(2026, 1, 15, 10, 0, 0));
		adjustment.OriginalEnd.Should().BeNull();
	}

	[Fact]
	public async Task ComputeOverlapResolutionAsync_MultipleOverlaps_ReturnsMultipleAdjustments()
	{
		// Arrange
		// Entry A: 8:00-10:30 → head overlap with candidate 10:00-12:00 → TrimEnd to 10:00
		// Entry B: 11:00-13:00 → tail overlap with candidate 10:00-12:00 → TrimStart to 12:00
		var entryA = WorkEntry.Reconstitute(7, "PROJ-106", new DateTime(2026, 1, 15, 8, 0, 0), new DateTime(2026, 1, 15, 10, 30, 0), "Task A", false, DateTime.MinValue);
		var entryB = WorkEntry.Reconstitute(8, "PROJ-107", new DateTime(2026, 1, 15, 11, 0, 0), new DateTime(2026, 1, 15, 13, 0, 0), "Task B", false, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new List<WorkEntry> { entryA, entryB });

		// Act
		var plan = await _service.ComputeOverlapResolutionAsync(null, new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 12, 0, 0), TestContext.Current.CancellationToken);

		// Assert
		plan.HasAdjustments.Should().BeTrue();
		plan.Adjustments.Should().HaveCount(2);

		var adjustmentA = plan.Adjustments.Single(a => a.WorkEntryId == 7);
		adjustmentA.Kind.Should().Be(OverlapAdjustmentKind.TrimEnd);
		adjustmentA.NewEnd.Should().Be(new DateTime(2026, 1, 15, 10, 0, 0));

		var adjustmentB = plan.Adjustments.Single(a => a.WorkEntryId == 8);
		adjustmentB.Kind.Should().Be(OverlapAdjustmentKind.TrimStart);
		adjustmentB.NewStart.Should().Be(new DateTime(2026, 1, 15, 12, 0, 0));
	}

	private void SetupOverlappingEntries(params WorkEntry[] entries)
	{
		_mockRepository
			.Setup(r => r.GetOverlappingEntriesAsync(It.IsAny<int?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(entries);
	}

	// --- Outdated plan tests ---

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_EntriesChangedSinceThePlan_ChangesNothing()
	{
		// Arrange — the plan was made for an entry ending at 11:00, which has since been moved to 11:30
		var start = new DateTime(2026, 1, 15, 10, 0, 0);
		var end = new DateTime(2026, 1, 15, 12, 0, 0);
		SetupOverlappingEntries(WorkEntry.Reconstitute(10, "PROJ-300", new DateTime(2026, 1, 15, 8, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), "Existing", false, DateTime.MinValue));
		var plan = await _service.ComputeOverlapResolutionAsync(null, start, end, TestContext.Current.CancellationToken);
		SetupOverlappingEntries(WorkEntry.Reconstitute(10, "PROJ-300", new DateTime(2026, 1, 15, 8, 0, 0), new DateTime(2026, 1, 15, 11, 30, 0), "Existing", false, DateTime.MinValue));

		// Act
		var result = await _service.CreateWithOverlapResolutionAsync("PROJ-400", start, "New", end, plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("changed in the meantime");
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
		_mockRepository.Verify(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_NewOverlapSinceThePlan_ChangesNothing()
	{
		// Arrange — nothing overlapped when the plan was made, then work started in that time slot
		var start = new DateTime(2026, 1, 15, 10, 0, 0);
		var end = new DateTime(2026, 1, 15, 12, 0, 0);
		SetupOverlappingEntries();
		var plan = await _service.ComputeOverlapResolutionAsync(null, start, end, TestContext.Current.CancellationToken);
		SetupOverlappingEntries(WorkEntry.Reconstitute(10, "PROJ-300", new DateTime(2026, 1, 15, 10, 30, 0), null, null, true, DateTime.MinValue));

		// Act
		var result = await _service.CreateWithOverlapResolutionAsync("PROJ-400", start, "New", end, plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task UpdateWithOverlapResolutionAsync_EntriesChangedSinceThePlan_ChangesNothing()
	{
		// Arrange — the entry the plan would have deleted is gone
		var start = new DateTime(2026, 1, 15, 9, 0, 0);
		var end = new DateTime(2026, 1, 15, 12, 0, 0);
		_mockRepository
			.Setup(r => r.GetByIdAsync(30, It.IsAny<CancellationToken>()))
			.ReturnsAsync(WorkEntry.Reconstitute(30, "PROJ-800", start, start.AddHours(1), "Original", false, DateTime.MinValue));
		SetupOverlappingEntries(WorkEntry.Reconstitute(31, "PROJ-801", start.AddHours(1), start.AddHours(2), "Overlapping", false, DateTime.MinValue));
		var plan = await _service.ComputeOverlapResolutionAsync(30, start, end, TestContext.Current.CancellationToken);
		SetupOverlappingEntries();

		// Act
		var result = await _service.UpdateWithOverlapResolutionAsync(30, "PROJ-800", start, end, "Extended", plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("changed in the meantime");
		_mockRepository.Verify(r => r.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
	}

	// --- CreateWithOverlapResolutionAsync tests ---

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_InvalidEntry_ReturnsFailureWithoutApplyingAdjustments()
	{
		// Arrange — no ticketId and no description → invalid
		var plan = new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(1, "PROJ-1", "Task", OverlapAdjustmentKind.Delete, DateTime.Now, DateTime.Now.AddHours(1), null, null)]
		};

		// Act
		var result = await _service.CreateWithOverlapResolutionAsync(null, DateTime.Now, null, DateTime.Now.AddHours(1), plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("Both ticket ID and description cannot be empty");
		_mockRepository.Verify(r => r.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_WithDeleteAdjustment_DeletesEntryAndCreatesNew()
	{
		// Arrange
		var start = new DateTime(2026, 1, 15, 10, 0, 0);
		var end = new DateTime(2026, 1, 15, 12, 0, 0);
		SetupOverlappingEntries(WorkEntry.Reconstitute(5, "OLD-1", start, end, "Old task", false, DateTime.MinValue));
		var plan = new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(5, "OLD-1", "Old task", OverlapAdjustmentKind.Delete, start, end, null, null)]
		};
		_mockRepository
			.Setup(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry entry, CancellationToken _) => entry);

		// Act
		var result = await _service.CreateWithOverlapResolutionAsync("PROJ-200", start, "New task", end, plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_mockRepository.Verify(r => r.DeleteAsync(5, It.IsAny<CancellationToken>()), Times.Once);
		_mockRepository.Verify(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_WithTrimEndAdjustment_TrimsExistingEntry()
	{
		// Arrange
		var existingEntry = WorkEntry.Reconstitute(10, "PROJ-300", new DateTime(2026, 1, 15, 8, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), "Existing", false, DateTime.MinValue);
		SetupOverlappingEntries(existingEntry);
		var plan = new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(10, "PROJ-300", "Existing", OverlapAdjustmentKind.TrimEnd,
				new DateTime(2026, 1, 15, 8, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0),
				null, new DateTime(2026, 1, 15, 10, 0, 0))]
		};
		_mockRepository
			.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
			.ReturnsAsync(existingEntry);
		_mockRepository
			.Setup(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry entry, CancellationToken _) => entry);

		// Act
		var result = await _service.CreateWithOverlapResolutionAsync("PROJ-400", new DateTime(2026, 1, 15, 10, 0, 0), "New", new DateTime(2026, 1, 15, 12, 0, 0), plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		existingEntry.EndTime.Should().Be(new DateTime(2026, 1, 15, 10, 0, 0));
		_mockRepository.Verify(r => r.UpdateAsync(existingEntry, It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_WithSplitAdjustment_SplitsEntryIntoTwo()
	{
		// Arrange — existing 8:00-14:00, candidate 10:00-12:00 → split into 8:00-10:00 and 12:00-14:00
		var existingEntry = WorkEntry.Reconstitute(11, "PROJ-500", new DateTime(2026, 1, 15, 8, 0, 0), new DateTime(2026, 1, 15, 14, 0, 0), "Long task", false, DateTime.MinValue);
		SetupOverlappingEntries(existingEntry);
		var plan = new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(11, "PROJ-500", "Long task", OverlapAdjustmentKind.Split,
				new DateTime(2026, 1, 15, 8, 0, 0), new DateTime(2026, 1, 15, 14, 0, 0),
				new DateTime(2026, 1, 15, 12, 0, 0), new DateTime(2026, 1, 15, 10, 0, 0))]
		};
		_mockRepository
			.Setup(r => r.GetByIdAsync(11, It.IsAny<CancellationToken>()))
			.ReturnsAsync(existingEntry);
		_mockRepository
			.Setup(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry entry, CancellationToken _) => entry);

		// Act
		var result = await _service.CreateWithOverlapResolutionAsync("PROJ-600", new DateTime(2026, 1, 15, 10, 0, 0), "Insert", new DateTime(2026, 1, 15, 12, 0, 0), plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		// First half: original entry trimmed to 8:00-10:00
		existingEntry.EndTime.Should().Be(new DateTime(2026, 1, 15, 10, 0, 0));
		_mockRepository.Verify(r => r.UpdateAsync(existingEntry, It.IsAny<CancellationToken>()), Times.Once);
		// Second half + new entry = 2 AddAsync calls
		_mockRepository.Verify(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
	}

	// --- UpdateWithOverlapResolutionAsync tests ---

	[Fact]
	public async Task UpdateWithOverlapResolutionAsync_InvalidEntry_ReturnsFailureWithoutApplyingAdjustments()
	{
		// Arrange — update to have no ticketId and no description → invalid
		var existingEntry = WorkEntry.Reconstitute(20, "PROJ-700", new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 10, 0, 0), "Task", false, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetByIdAsync(20, It.IsAny<CancellationToken>()))
			.ReturnsAsync(existingEntry);
		var plan = new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(21, "OTHER", "Other", OverlapAdjustmentKind.Delete, DateTime.Now, DateTime.Now.AddHours(1), null, null)]
		};

		// Act
		var result = await _service.UpdateWithOverlapResolutionAsync(20, null, new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), null, plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		_mockRepository.Verify(r => r.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task UpdateWithOverlapResolutionAsync_WithAdjustments_AppliesAndUpdates()
	{
		// Arrange
		var entryToUpdate = WorkEntry.Reconstitute(30, "PROJ-800", new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 10, 0, 0), "Original", false, DateTime.MinValue);
		var overlappingEntry = WorkEntry.Reconstitute(31, "PROJ-801", new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 13, 0, 0), "Overlapping", false, DateTime.MinValue);
		SetupOverlappingEntries(overlappingEntry);
		_mockRepository
			.Setup(r => r.GetByIdAsync(30, It.IsAny<CancellationToken>()))
			.ReturnsAsync(entryToUpdate);
		_mockRepository
			.Setup(r => r.GetByIdAsync(31, It.IsAny<CancellationToken>()))
			.ReturnsAsync(overlappingEntry);
		var plan = new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(31, "PROJ-801", "Overlapping", OverlapAdjustmentKind.TrimStart,
				new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 13, 0, 0),
				new DateTime(2026, 1, 15, 12, 0, 0), null)]
		};

		// Act
		var result = await _service.UpdateWithOverlapResolutionAsync(30, "PROJ-800", new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 12, 0, 0), "Extended", plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		result.Value!.EndTime.Should().Be(new DateTime(2026, 1, 15, 12, 0, 0));
		result.Value.Description.Should().Be("Extended");
		overlappingEntry.StartTime.Should().Be(new DateTime(2026, 1, 15, 12, 0, 0));
		_mockRepository.Verify(r => r.UpdateAsync(overlappingEntry, It.IsAny<CancellationToken>()), Times.Once);
		_mockRepository.Verify(r => r.UpdateAsync(entryToUpdate, It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task UpdateWithOverlapResolutionAsync_EntryNotFound_ReturnsFailure()
	{
		// Arrange
		_mockRepository
			.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry?)null);
		var plan = new OverlapResolutionPlan();

		// Act
		var result = await _service.UpdateWithOverlapResolutionAsync(99, "PROJ-999", DateTime.Now, DateTime.Now.AddHours(1), "Desc", plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("not found");
	}

	// --- Unit of Work transaction tests ---
	// These verify that multi-operation methods commit through a single UoW.SaveChangesAsync call,
	// ensuring atomic writes. If an adjustment fails mid-way, SaveChangesAsync must NOT be called.

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_Success_CommitsSingleTransaction()
	{
		// Arrange
		var start = new DateTime(2026, 1, 15, 10, 0, 0);
		var end = new DateTime(2026, 1, 15, 12, 0, 0);
		SetupOverlappingEntries(WorkEntry.Reconstitute(5, "OLD-1", start, end, "Old task", false, DateTime.MinValue));
		var plan = new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(5, "OLD-1", "Old task", OverlapAdjustmentKind.Delete, start, end, null, null)]
		};
		_mockRepository
			.Setup(r => r.AddAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry entry, CancellationToken _) => entry);

		// Act
		var result = await _service.CreateWithOverlapResolutionAsync("PROJ-200", start, "New task", end, plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_mockUnitOfWorkFactory.Verify(f => f.CreateAsync(It.IsAny<CancellationToken>()), Times.Once);
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_InvalidEntry_DoesNotCreateUnitOfWork()
	{
		// Arrange — invalid entry (no ticketId, no description) — must fail BEFORE opening a UoW
		var plan = new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(1, "PROJ-1", "Task", OverlapAdjustmentKind.Delete, DateTime.Now, DateTime.Now.AddHours(1), null, null)]
		};

		// Act
		var result = await _service.CreateWithOverlapResolutionAsync(null, DateTime.Now, null, DateTime.Now.AddHours(1), plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		_mockUnitOfWorkFactory.Verify(f => f.CreateAsync(It.IsAny<CancellationToken>()), Times.Never);
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_AdjustmentFailure_DoesNotCommit()
	{
		// Arrange — TrimEnd adjustment references an entry that no longer exists
		SetupOverlappingEntries(WorkEntry.Reconstitute(99, "GONE", new DateTime(2026, 1, 15, 8, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), "Gone", false, DateTime.MinValue));
		_mockRepository
			.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>()))
			.ReturnsAsync((WorkEntry?)null);
		var plan = new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(99, "GONE", "Gone", OverlapAdjustmentKind.TrimEnd,
				new DateTime(2026, 1, 15, 8, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0),
				null, new DateTime(2026, 1, 15, 10, 0, 0))]
		};

		// Act
		var result = await _service.CreateWithOverlapResolutionAsync("PROJ-200", new DateTime(2026, 1, 15, 10, 0, 0), "New", new DateTime(2026, 1, 15, 12, 0, 0), plan, TestContext.Current.CancellationToken);

		// Assert — UoW was opened but SaveChanges must NOT be called (transaction rolled back via dispose)
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("no longer exists");
		_mockUnitOfWorkFactory.Verify(f => f.CreateAsync(It.IsAny<CancellationToken>()), Times.Once);
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
		_mockUnitOfWork.Verify(u => u.DisposeAsync(), Times.Once);
	}

	[Fact]
	public async Task UpdateWithOverlapResolutionAsync_Success_CommitsSingleTransaction()
	{
		// Arrange
		var entryToUpdate = WorkEntry.Reconstitute(30, "PROJ-800", new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 10, 0, 0), "Original", false, DateTime.MinValue);
		var overlappingEntry = WorkEntry.Reconstitute(31, "PROJ-801", new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 13, 0, 0), "Overlapping", false, DateTime.MinValue);
		SetupOverlappingEntries(overlappingEntry);
		_mockRepository
			.Setup(r => r.GetByIdAsync(30, It.IsAny<CancellationToken>()))
			.ReturnsAsync(entryToUpdate);
		_mockRepository
			.Setup(r => r.GetByIdAsync(31, It.IsAny<CancellationToken>()))
			.ReturnsAsync(overlappingEntry);
		var plan = new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(31, "PROJ-801", "Overlapping", OverlapAdjustmentKind.TrimStart,
				new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 13, 0, 0),
				new DateTime(2026, 1, 15, 12, 0, 0), null)]
		};

		// Act
		var result = await _service.UpdateWithOverlapResolutionAsync(30, "PROJ-800", new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 12, 0, 0), "Extended", plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_mockUnitOfWorkFactory.Verify(f => f.CreateAsync(It.IsAny<CancellationToken>()), Times.Once);
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task UpdateWithOverlapResolutionAsync_InvalidEntryAfterUpdate_DoesNotCommit()
	{
		// Arrange — wipe ticketId + description → invalid
		var existingEntry = WorkEntry.Reconstitute(20, "PROJ-700", new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 10, 0, 0), "Task", false, DateTime.MinValue);
		_mockRepository
			.Setup(r => r.GetByIdAsync(20, It.IsAny<CancellationToken>()))
			.ReturnsAsync(existingEntry);
		var plan = new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(21, "OTHER", "Other", OverlapAdjustmentKind.Delete, DateTime.Now, DateTime.Now.AddHours(1), null, null)]
		};

		// Act
		var result = await _service.UpdateWithOverlapResolutionAsync(20, null, new DateTime(2026, 1, 15, 9, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), null, plan, TestContext.Current.CancellationToken);

		// Assert — UoW was opened but SaveChanges NOT called (validation ran inside UoW scope)
		result.IsFailure.Should().BeTrue();
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
		_mockRepository.Verify(r => r.DeleteAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task StartWorkAsync_WithActiveEntry_AutoStopUsesTransaction()
	{
		// Arrange — auto-stop + create must be atomic
		var existingEntry = WorkEntry.Reconstitute(1, "PROJ-100", CurrentMinute().AddHours(-2), null, null, true, DateTime.MinValue);
		SetupEntriesFromStart(existingEntry);

		// Act
		var result = await _service.StartWorkAsync("PROJ-123", null, "New work", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_mockUnitOfWorkFactory.Verify(f => f.CreateAsync(It.IsAny<CancellationToken>()), Times.Once);
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StartWorkAsync_WithNothingRunning_ChecksAndWritesInOneTransaction()
	{
		// Arrange — even with nothing to close, a start elsewhere could get in between the check and the write
		SetupEntriesFromStart();

		// Act
		var result = await _service.StartWorkAsync("PROJ-123", null, "Work", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue();
		_mockUnitOfWorkFactory.Verify(f => f.CreateAsync(It.IsAny<CancellationToken>()), Times.Once);
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task StartWorkAsync_WithActiveEntry_NewEntryOverlaps_DoesNotStopActiveEntry()
	{
		// Arrange — active entry exists, but another entry starts at the very same minute as the new one.
		// The conflict is found before anything is written, so the active entry stays running.
		var start = CurrentMinute();
		var active = WorkEntry.Reconstitute(1, "PROJ-100", start.AddHours(-2), null, null, true, DateTime.MinValue);
		var meeting = WorkEntry.Reconstitute(2, null, start, start.AddHours(1), "Standup", false, DateTime.MinValue);
		SetupEntriesFromStart(active, meeting);

		// Act
		var result = await _service.StartWorkAsync("PROJ-123", start, "Conflicting work", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("overlap");
		_mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task StartWorkAsync_WithActiveEntry_NewEntryInvalid_DoesNotStopActiveEntry()
	{
		// Arrange — active entry exists, but the new entry has no ticketId and no description → invalid
		var existingEntry = WorkEntry.Reconstitute(1, "PROJ-100", CurrentMinute().AddHours(-2), null, null, true, DateTime.MinValue);
		SetupEntriesFromStart(existingEntry);

		// Act — pass null ticketId AND null description → WorkEntry.IsValid() returns false
		var result = await _service.StartWorkAsync(null, null, null, cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		result.Error.Should().Contain("Both ticket ID and description cannot be empty");
		_mockUnitOfWorkFactory.Verify(f => f.CreateAsync(It.IsAny<CancellationToken>()), Times.Never);
		_mockRepository.Verify(r => r.UpdateAsync(It.IsAny<WorkEntry>(), It.IsAny<CancellationToken>()), Times.Never);
	}
}
