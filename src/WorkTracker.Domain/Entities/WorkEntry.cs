namespace WorkTracker.Domain.Entities;

public sealed class WorkEntry
{
	public int Id { get; init; }

	public string? TicketId { get; private set; }

	public DateTime StartTime { get; private set; }

	public DateTime? EndTime { get; private set; }

	public string? Description { get; private set; }

	public bool IsActive { get; private set; }

	public DateTime CreatedAt { get; init; }

	public DateTime? UpdatedAt { get; private set; }

	public TimeSpan? Duration => EndTime.HasValue ? EndTime.Value - StartTime : null;

	private WorkEntry()
	{
	}

	public bool IsValid() => IsIdentifiable(TicketId, Description) && AreValidTimes(StartTime, EndTime);

	/// <summary>
	/// An entry needs a ticket or a description for anyone to tell what the time went to.
	/// </summary>
	public static bool IsIdentifiable(string? ticketId, string? description) =>
		!string.IsNullOrWhiteSpace(ticketId) || !string.IsNullOrWhiteSpace(description);

	/// <summary>
	/// Writes the project code before the first dash in upper case, the way trackers write it
	/// ("ito-55" becomes "ITO-55"). A ticket without a dash stays as it is.
	/// </summary>
	public static string? NormalizeTicketId(string? ticketId)
	{
		if (ticketId is null)
		{
			return null;
		}

		var dash = ticketId.IndexOf('-');
		return dash > 0 ? ticketId[..dash].ToUpperInvariant() + ticketId[dash..] : ticketId;
	}

	/// <summary>
	/// The ticket and the description as an entry saves them, so that a text from elsewhere, such as
	/// a favorite, can be compared with the entry started from it.
	/// </summary>
	public static (string? TicketId, string? Description) NormalizeTexts(string? ticketId, string? description) =>
		(NormalizeTicketId(TrimToNull(ticketId)), TrimToNull(description));

	/// <summary>
	/// Spaces around a text would make the same work look like two, such as in aggregated worklogs.
	/// Not a part of <see cref="NormalizeTicketId"/>, which also runs while the ticket is being typed.
	/// </summary>
	private static string? TrimToNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

	/// <summary>
	/// The end can be the same as the start: times are rounded to minutes, so that is what work started
	/// and stopped within one minute looks like.
	/// </summary>
	public static bool AreValidTimes(DateTime startTime, DateTime? endTime) =>
		endTime == null || endTime.Value >= startTime;

	/// <summary>
	/// Stops this work entry by setting end time and marking as inactive.
	/// Times should be pre-rounded by the caller.
	/// </summary>
	public void Stop(DateTime endTime, DateTime now) => AdjustEndTime(endTime, now);

	/// <summary>
	/// Updates mutable fields of this work entry.
	/// StartTime is only updated when provided (non-null). Times should be pre-rounded by the caller.
	/// </summary>
	public void UpdateFields(string? ticketId, DateTime? startTime, DateTime? endTime, string? description, DateTime now)
	{
		(TicketId, Description) = NormalizeTexts(ticketId, description);
		if (startTime.HasValue)
		{
			StartTime = startTime.Value;
		}

		EndTime = endTime;
		IsActive = !endTime.HasValue;
		UpdatedAt = now;
	}

	/// <summary>
	/// Adjusts only the start time, preserving all other fields.
	/// Times should be pre-rounded by the caller.
	/// </summary>
	public void AdjustStartTime(DateTime newStart, DateTime now)
	{
		StartTime = newStart;
		UpdatedAt = now;
	}

	/// <summary>
	/// Adjusts only the end time and marks the entry as inactive.
	/// Times should be pre-rounded by the caller.
	/// </summary>
	public void AdjustEndTime(DateTime newEnd, DateTime now)
	{
		EndTime = newEnd;
		IsActive = false;
		UpdatedAt = now;
	}

	/// <summary>
	/// Creates a new work entry. Times should be pre-rounded by the caller.
	/// </summary>
	public static WorkEntry Create(string? ticketId, DateTime startTime, DateTime? endTime, string? description, DateTime now)
	{
		var texts = NormalizeTexts(ticketId, description);

		return new WorkEntry
		{
			TicketId = texts.TicketId,
			StartTime = startTime,
			EndTime = endTime,
			Description = texts.Description,
			IsActive = !endTime.HasValue,
			CreatedAt = now
		};
	}

	/// <summary>
	/// Reconstitutes a work entry from persistence. Use this to rebuild an entity with all fields including Id.
	/// </summary>
	internal static WorkEntry Reconstitute(int id, string? ticketId, DateTime startTime, DateTime? endTime, string? description, bool isActive, DateTime createdAt, DateTime? updatedAt = null)
	{
		return new WorkEntry
		{
			Id = id,
			TicketId = ticketId,
			StartTime = startTime,
			EndTime = endTime,
			Description = description,
			IsActive = isActive,
			CreatedAt = createdAt,
			UpdatedAt = updatedAt
		};
	}
}