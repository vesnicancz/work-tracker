using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using WorkTracker.Application.Common;
using WorkTracker.Application.DTOs;
using WorkTracker.Application.Services;
using WorkTracker.Domain.Entities;
using WorkTracker.Infrastructure.Data;
using WorkTracker.Infrastructure.Repositories;
using WorkTracker.Infrastructure.Tests.Helpers;

namespace WorkTracker.Infrastructure.Tests.Services;

/// <summary>
/// Integration tests for <see cref="WorkEntryService"/> using real SQLite in-memory DB + real UnitOfWork.
/// These catch bugs that unit tests with mocked repositories miss — e.g. the auto-stop path bug
/// where tracked-but-unflushed changes are invisible to LINQ queries, causing false-positive overlaps.
/// SQLite is required here because EF InMemory provider doesn't support explicit transactions.
/// </summary>
public sealed class WorkEntryServiceIntegrationTests : IAsyncLifetime
{
	private SqliteInMemoryFixture _fixture = null!;
	private WorkEntryService _service = null!;

	public ValueTask InitializeAsync()
	{
		_fixture = new SqliteInMemoryFixture();

		var reader = new WorkEntryReader(_fixture.ContextFactory);
		var uowFactory = new UnitOfWorkFactory(_fixture.ContextFactory, NullLogger<UnitOfWork>.Instance);
		_service = new WorkEntryService(
			reader,
			uowFactory,
			TimeProvider.System,
			NullLogger<WorkEntryService>.Instance);

		return ValueTask.CompletedTask;
	}

	public async ValueTask DisposeAsync()
	{
		await _fixture.DisposeAsync();
	}

	[Fact]
	public async Task StartWorkAsync_WithActiveEntry_AutoStopsAndStartsNewAtomically()
	{
		// Arrange — seed an active work entry directly in the DB
		var startedAt = DateTime.Now.AddHours(-2);
		var activeEntry = WorkEntry.Create("PROJ-OLD", startedAt, null, "Old work", startedAt);
		using (var seed = _fixture.CreateVerificationContext())
		{
			await seed.WorkEntries.AddAsync(activeEntry, TestContext.Current.CancellationToken);
			await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
		}
		var activeId = activeEntry.Id;

		// Act — start new work; auto-stop path must succeed
		var result = await _service.StartWorkAsync("PROJ-NEW", null, "New work", cancellationToken: TestContext.Current.CancellationToken);

		// Assert — new entry created, old entry stopped, both persisted atomically
		result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : "auto-stop should succeed");

		using var verify = _fixture.CreateVerificationContext();
		var all = await verify.WorkEntries.AsNoTracking().OrderBy(e => e.StartTime).ToListAsync(TestContext.Current.CancellationToken);
		all.Should().HaveCount(2);

		var oldEntry = all.Single(e => e.Id == activeId);
		oldEntry.IsActive.Should().BeFalse("auto-stop must have been committed");
		oldEntry.EndTime.Should().NotBeNull();

		var newEntry = all.Single(e => e.Id != activeId);
		newEntry.TicketId.Should().Be("PROJ-NEW");
		newEntry.IsActive.Should().BeTrue();
		newEntry.EndTime.Should().BeNull();
	}

	[Fact]
	public async Task StartWorkAsync_WithActiveEntry_InvalidNewEntry_RollsBackAutoStop()
	{
		// Arrange — active entry in DB
		var startedAt = DateTime.Now.AddHours(-2);
		var activeEntry = WorkEntry.Create("PROJ-OLD", startedAt, null, "Old work", startedAt);
		using (var seed = _fixture.CreateVerificationContext())
		{
			await seed.WorkEntries.AddAsync(activeEntry, TestContext.Current.CancellationToken);
			await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
		}
		var activeId = activeEntry.Id;

		// Act — pass null ticketId AND null description → new entry is invalid, the active one must stay running
		var result = await _service.StartWorkAsync(null, null, null, cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();

		using var verify = _fixture.CreateVerificationContext();
		var stillActive = await verify.WorkEntries.AsNoTracking().FirstAsync(e => e.Id == activeId, TestContext.Current.CancellationToken);
		stillActive.IsActive.Should().BeTrue("an invalid new entry must not stop the active one");
		stillActive.EndTime.Should().BeNull();
	}

	private async Task<(WorkEntry Active, WorkEntry Meeting)> SeedWorkRunningPastAMeetingAsync()
	{
		var now = DateTimeHelper.RoundToMinute(DateTime.Now);
		var active = WorkEntry.Create("PROJ-OLD", now.AddHours(-3), null, "Old work", now);
		var meeting = WorkEntry.Create(null, now.AddHours(-2), now.AddHours(-1), "Standup", now);
		using var seed = _fixture.CreateVerificationContext();
		await seed.WorkEntries.AddRangeAsync([active, meeting], TestContext.Current.CancellationToken);
		await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
		return (active, meeting);
	}

	private async Task<WorkEntry> ReadAsync(int id)
	{
		using var verify = _fixture.CreateVerificationContext();
		return await verify.WorkEntries.AsNoTracking().SingleAsync(e => e.Id == id, TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task StopWorkAsync_AfterAMeetingBegan_EndsTheWorkWhereTheMeetingBegins()
	{
		var (active, meeting) = await SeedWorkRunningPastAMeetingAsync();

		var result = await _service.StopWorkAsync(cancellationToken: TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : "the work should end at the meeting");
		(await ReadAsync(active.Id)).EndTime.Should().Be(meeting.StartTime);
	}

	[Fact]
	public async Task StartWorkAsync_AfterAMeetingBegan_EndsTheOldWorkWhereTheMeetingBegins()
	{
		var (active, meeting) = await SeedWorkRunningPastAMeetingAsync();

		var result = await _service.StartWorkAsync("PROJ-NEW", null, "New work", cancellationToken: TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : "the new work should start");
		(await ReadAsync(active.Id)).EndTime.Should().Be(meeting.StartTime);
		result.Value!.IsActive.Should().BeTrue();
	}

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_IntoWorkRunningPastAMeeting_EndsTheWorkWhereTheFirstMeetingBegins()
	{
		var (active, meeting) = await SeedWorkRunningPastAMeetingAsync();
		var start = meeting.EndTime!.Value.AddMinutes(30);
		var end = start.AddMinutes(15);
		var plan = await _service.ComputeOverlapResolutionAsync(null, start, end, TestContext.Current.CancellationToken);

		var result = await _service.CreateWithOverlapResolutionAsync(null, start, "Call", end, plan, TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : "the call should be added");
		(await ReadAsync(active.Id)).EndTime.Should().Be(meeting.StartTime);
	}

	private async Task<(WorkEntry Active, WorkEntry Meeting)> SeedWorkWithAMeetingLaterAsync()
	{
		var now = DateTimeHelper.RoundToMinute(DateTime.Now);
		var active = WorkEntry.Create("PROJ-OLD", now.AddHours(-1), null, "Old work", now);
		var meeting = WorkEntry.Create(null, now.AddHours(4), now.AddHours(5), "Review", now);
		using var seed = _fixture.CreateVerificationContext();
		await seed.WorkEntries.AddRangeAsync([active, meeting], TestContext.Current.CancellationToken);
		await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
		return (active, meeting);
	}

	[Fact]
	public async Task EditWorkEntryAsync_TicketOfWorkBeingTracked_WithAMeetingLater_IsSaved()
	{
		var (active, _) = await SeedWorkWithAMeetingLaterAsync();

		var result = await _service.EditWorkEntryAsync(active.Id, new WorkEntryChanges(TicketId: "PROJ-NEW"), TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : "a later meeting doesn't clash with running work yet");
		(await ReadAsync(active.Id)).TicketId.Should().Be("PROJ-NEW");
	}

	[Fact]
	public async Task ShiftActiveWorkStartAsync_WithAMeetingLater_IsSaved()
	{
		var (active, _) = await SeedWorkWithAMeetingLaterAsync();

		var result = await _service.ShiftActiveWorkStartAsync(TimeSpan.FromMinutes(-10), TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : "a later meeting doesn't clash with running work yet");
		(await ReadAsync(active.Id)).StartTime.Should().Be(active.StartTime.AddMinutes(-10));
	}

	[Fact]
	public async Task StartWorkAsync_MeetingsPlannedLaterDuringWork_LeaveTheWorkRunning()
	{
		var (active, meeting) = await SeedWorkWithAMeetingLaterAsync();
		var earlier = meeting.StartTime.AddHours(-2);
		var plan = await _service.ComputeOverlapResolutionAsync(null, earlier, earlier.AddHours(1), TestContext.Current.CancellationToken);

		var result = await _service.StartWorkAsync(null, earlier, "Standup", earlier.AddHours(1), TestContext.Current.CancellationToken);

		plan.HasAdjustments.Should().BeFalse();
		result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : "a meeting planned later doesn't clash with running work yet");
		(await ReadAsync(active.Id)).IsActive.Should().BeTrue();
	}

	[Fact]
	public async Task ComputeOverlapResolutionAsync_EntryThatAlreadyBegan_StillEndsTheWorkBeingTracked()
	{
		var (active, _) = await SeedWorkWithAMeetingLaterAsync();
		var start = active.StartTime.AddMinutes(30);

		var plan = await _service.ComputeOverlapResolutionAsync(null, start, start.AddMinutes(15), TestContext.Current.CancellationToken);

		plan.Adjustments.Should().ContainSingle().Which.WorkEntryId.Should().Be(active.Id);
	}

	[Fact]
	public async Task StartWorkAsync_InThePastBeforeAnEntryThatBegan_IsRefused()
	{
		var now = DateTimeHelper.RoundToMinute(DateTime.Now);
		var meeting = WorkEntry.Create(null, now.AddHours(-2), now.AddHours(-1), "Standup", now);
		using (var seed = _fixture.CreateVerificationContext())
		{
			await seed.WorkEntries.AddAsync(meeting, TestContext.Current.CancellationToken);
			await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
		}

		var result = await _service.StartWorkAsync("PROJ-NEW", now.AddHours(-3), "New work", cancellationToken: TestContext.Current.CancellationToken);

		result.IsFailure.Should().BeTrue();
		result.ErrorDetail.Should().Be(WorkEntryErrors.Overlap);
	}

	[Fact]
	public async Task StartWorkAsync_DuringMeetingWithEndTime_EndsMeetingAndStartsNewWork()
	{
		// Arrange — a meeting with its end set up front (e.g. taken over from the calendar) is running
		var start = new DateTime(2026, 1, 15, 10, 0, 0);
		var meeting = WorkEntry.Create(null, start.AddMinutes(-30), start.AddMinutes(30), "Standup", start);
		using (var seed = _fixture.CreateVerificationContext())
		{
			await seed.WorkEntries.AddAsync(meeting, TestContext.Current.CancellationToken);
			await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
		}

		// Act — regression: this used to fail with OverlapError, the open-ended new entry clashed with the meeting
		var result = await _service.StartWorkAsync("PROJ-NEW", start, "New work", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : "the running meeting should be ended");

		using var verify = _fixture.CreateVerificationContext();
		var all = await verify.WorkEntries.AsNoTracking().OrderBy(e => e.StartTime).ToListAsync(TestContext.Current.CancellationToken);
		all.Should().HaveCount(2);
		all[0].Description.Should().Be("Standup");
		all[0].EndTime.Should().Be(start);
		all[1].TicketId.Should().Be("PROJ-NEW");
		all[1].IsActive.Should().BeTrue();
	}

	[Fact]
	public async Task StartWorkAsync_WithActiveEntryAndMeetingPlannedLater_AutoStopsAndKeepsMeeting()
	{
		// Arrange — active work plus a meeting later on
		var start = DateTimeHelper.RoundToMinute(DateTime.Now);
		var active = WorkEntry.Create("PROJ-OLD", start.AddHours(-2), null, "Old work", start.AddHours(-2));
		var meeting = WorkEntry.Create(null, start.AddHours(4), start.AddHours(5), "Review", start);
		using (var seed = _fixture.CreateVerificationContext())
		{
			await seed.WorkEntries.AddRangeAsync([active, meeting], TestContext.Current.CancellationToken);
			await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
		}

		// Act — regression: the open-ended new entry used to count as running forever and hit the later meeting
		var result = await _service.StartWorkAsync("PROJ-NEW", null, "New work", cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : "a later meeting must not block starting work");

		using var verify = _fixture.CreateVerificationContext();
		var all = await verify.WorkEntries.AsNoTracking().OrderBy(e => e.StartTime).ToListAsync(TestContext.Current.CancellationToken);
		all.Should().HaveCount(3);
		all[0].EndTime.Should().Be(start);
		all[1].TicketId.Should().Be("PROJ-NEW");
		all[1].IsActive.Should().BeTrue();
		all[2].StartTime.Should().Be(start.AddHours(4));
		all[2].EndTime.Should().Be(start.AddHours(5));
	}

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_AtomicCommit_OnRealDb()
	{
		// Arrange — seed an existing entry that will be trimmed
		var existing = WorkEntry.Create("PROJ-EXISTING", new DateTime(2026, 1, 15, 8, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), "Long task", DateTime.Now);
		using (var seed = _fixture.CreateVerificationContext())
		{
			await seed.WorkEntries.AddAsync(existing, TestContext.Current.CancellationToken);
			await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
		}

		// Act — compute plan and create a new entry with overlap resolution
		var plan = await _service.ComputeOverlapResolutionAsync(null, new DateTime(2026, 1, 15, 10, 0, 0), new DateTime(2026, 1, 15, 12, 0, 0), TestContext.Current.CancellationToken);
		plan.HasAdjustments.Should().BeTrue();
		var result = await _service.CreateWithOverlapResolutionAsync("PROJ-NEW", new DateTime(2026, 1, 15, 10, 0, 0), "New task", new DateTime(2026, 1, 15, 12, 0, 0), plan, TestContext.Current.CancellationToken);

		// Assert — both changes committed
		result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : "resolution should succeed");

		using var verify = _fixture.CreateVerificationContext();
		var all = await verify.WorkEntries.AsNoTracking().OrderBy(e => e.StartTime).ToListAsync(TestContext.Current.CancellationToken);
		all.Should().HaveCount(2);
		all.Single(e => e.TicketId == "PROJ-EXISTING").EndTime.Should().Be(new DateTime(2026, 1, 15, 10, 0, 0));
		all.Should().Contain(e => e.TicketId == "PROJ-NEW");
	}

	[Fact]
	public async Task CreateWithOverlapResolutionAsync_EntryChangedAfterThePlan_LeavesTheDatabaseAlone_OnRealDb()
	{
		// Arrange — the plan trims this entry, then something else moves its end while the question is open
		var start = new DateTime(2026, 1, 15, 10, 0, 0);
		var end = new DateTime(2026, 1, 15, 12, 0, 0);
		var existing = WorkEntry.Create("PROJ-EXISTING", new DateTime(2026, 1, 15, 8, 0, 0), new DateTime(2026, 1, 15, 11, 0, 0), "Long task", DateTime.Now);
		using (var seed = _fixture.CreateVerificationContext())
		{
			await seed.WorkEntries.AddAsync(existing, TestContext.Current.CancellationToken);
			await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
		}

		var plan = await _service.ComputeOverlapResolutionAsync(null, start, end, TestContext.Current.CancellationToken);
		var movedEnd = new DateTime(2026, 1, 15, 11, 30, 0);
		using (var other = _fixture.CreateVerificationContext())
		{
			var entry = await other.WorkEntries.SingleAsync(TestContext.Current.CancellationToken);
			entry.AdjustEndTime(movedEnd, DateTime.Now);
			await other.SaveChangesAsync(TestContext.Current.CancellationToken);
		}

		// Act
		var result = await _service.CreateWithOverlapResolutionAsync("PROJ-NEW", start, "New task", end, plan, TestContext.Current.CancellationToken);

		// Assert
		result.IsFailure.Should().BeTrue();
		using var verify = _fixture.CreateVerificationContext();
		var all = await verify.WorkEntries.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
		all.Should().ContainSingle().Which.EndTime.Should().Be(movedEnd);
	}
}
