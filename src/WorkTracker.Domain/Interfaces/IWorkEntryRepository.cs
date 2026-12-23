using WorkTracker.Domain.Entities;

namespace WorkTracker.Domain.Interfaces;

/// <summary>
/// Work entries inside a unit of work. Changes reach the database when the unit of work saves them.
/// </summary>
public interface IWorkEntryRepository : IWorkEntryReader
{
	Task<WorkEntry> AddAsync(WorkEntry workEntry, CancellationToken cancellationToken);

	Task UpdateAsync(WorkEntry workEntry, CancellationToken cancellationToken);

	Task DeleteAsync(int id, CancellationToken cancellationToken);

	Task<bool> HasOverlappingEntriesAsync(WorkEntry workEntry, CancellationToken cancellationToken);
}
