using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;
using WorkTracker.Domain.Entities;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// One row of the list of work entries: the entry with its texts ready to show.
/// </summary>
public sealed class WorkEntryRowViewModel : ObservableObject
{
	private readonly ILocalizationService _localization;
	private int _projectRank;
	private string _durationText = string.Empty;

	/// <param name="projectRank">The rank by duration of the entry's project that day, see <see cref="DayOverviewCategory.Index"/>.</param>
	public WorkEntryRowViewModel(WorkEntry entry, int projectRank, ILocalizationService localization, DateTime now)
	{
		Entry = entry;
		_projectRank = projectRank;
		_localization = localization;
		Refresh(now);
	}

	public WorkEntry Entry { get; }

	public string? TicketId => Entry.TicketId;

	public bool HasTicket => !string.IsNullOrEmpty(Entry.TicketId);

	public bool IsPrimaryProject => _projectRank == 0;

	public bool IsSecondaryProject => _projectRank == 1;

	public string? Description => Entry.Description;

	public string StartText => FormatTime(Entry.StartTime);

	public string? EndText => Entry.EndTime is { } end ? FormatTime(end) : null;

	public bool IsActive => Entry.IsActive;

	public string DurationText
	{
		get => _durationText;
		private set => SetProperty(ref _durationText, value);
	}

	/// <summary>
	/// Recomputes <see cref="DurationText"/>: the running clock of an active entry, or the localized length of a finished one.
	/// </summary>
	public void Refresh(DateTime now)
	{
		DurationText = Entry.IsActive
			? DurationFormatter.FormatClock(now > Entry.StartTime ? now - Entry.StartTime : TimeSpan.Zero)
			: DurationFormatter.FormatLong(Entry.Duration ?? TimeSpan.Zero, _localization);
	}

	public void UpdateProjectRank(int projectRank)
	{
		if (_projectRank == projectRank)
		{
			return;
		}

		_projectRank = projectRank;
		OnPropertyChanged(nameof(IsPrimaryProject));
		OnPropertyChanged(nameof(IsSecondaryProject));
	}

	private static string FormatTime(DateTime time) => time.ToString("H:mm", CultureInfo.InvariantCulture);
}
