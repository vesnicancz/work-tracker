using CommunityToolkit.Mvvm.ComponentModel;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// ViewModel for a single work suggestion item
/// </summary>
public class WorkSuggestionViewModel : ObservableObject
{
	private bool _isSelected;

	public required string Title { get; init; }
	public string? TicketId { get; init; }
	public string? Description { get; init; }
	public DateTime? StartTime { get; init; }
	public DateTime? EndTime { get; init; }
	public required string Source { get; init; }
	public required string SourceId { get; init; }
	public string? SourceUrl { get; init; }

	/// <summary>
	/// Whether this suggestion represents a time-slotted event whose cutoff has
	/// already passed on the current day. The cutoff is <see cref="EndTime"/>
	/// when present, otherwise <see cref="StartTime"/> — so a point-in-time
	/// event is considered past once its start time is reached. Only set for
	/// items on today's date; always false for other days or for items without
	/// a time slot.
	/// </summary>
	public bool IsPast { get; init; }

	/// <summary>
	/// The rank by duration of the ticket's project on the selected day, as the entries list colors
	/// its tickets; -1 when the day has no time on that project or there is no ticket.
	/// </summary>
	public int ProjectRank { get; init; } = -1;

	public bool IsPrimaryProject => ProjectRank == 0;

	public bool IsSecondaryProject => ProjectRank == 1;

	/// <summary>
	/// The row Enter would pick, moved by the arrow keys and the pointer.
	/// </summary>
	public bool IsSelected
	{
		get => _isSelected;
		set => SetProperty(ref _isSelected, value);
	}

	public bool HasTimeSlot => StartTime.HasValue;

	public string TimeDisplay => HasTimeSlot
		? EndTime.HasValue ? $"{StartTime:HH:mm}–{EndTime:HH:mm}" : $"{StartTime:HH:mm}"
		: string.Empty;

	/// <summary>
	/// Left badge: time range for calendar events, ticket ID for issues.
	/// </summary>
	public string? BadgeText => HasTimeSlot ? TimeDisplay : TicketId;

	/// <summary>
	/// Whether the badge is a ticket, in the color of its project, rather than a time.
	/// </summary>
	public bool IsBadgeAccent => TicketId != null && !HasTimeSlot;
}
