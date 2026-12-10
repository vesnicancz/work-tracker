using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using WorkTracker.Application.DTOs;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// A row of the submission preview: a worklog to send, or the heading of a day in a week.
/// </summary>
public class WorklogPreviewItem : ObservableObject
{
	private readonly ILocalizationService _localization;
	private string? _ticketId;
	private string? _description;
	private int _duration;
	private DateTime _startTime;
	private DateTime _endTime;

	// Cached display strings for performance
	private string _startTimeDisplay = string.Empty;

	private string _endTimeDisplay = string.Empty;
	private string _durationDisplay = string.Empty;
	private int _projectRank = -1;
	private string _selectedTotalDisplay = string.Empty;

	// Selection state
	private bool _isSelected = true;

	// Error state
	private string? _failure;

	private string? _missingFieldsError;

	// Whether the row was selected when it began to lack a field
	private bool _selectedBeforeMissingField;

	// Original values for reset
	private string? _originalTicketId;

	private string? _originalDescription;
	private int _originalDuration;
	private DateTime _originalStartTime;
	private DateTime _originalEndTime;

	/// <param name="localization">The texts and the language the row is shown in.</param>
	public WorklogPreviewItem(ILocalizationService localization)
	{
		_localization = localization;
	}

	/// <summary>
	/// A row for a worklog from the preview, remembering its values for a reset.
	/// </summary>
	public static WorklogPreviewItem FromWorklog(WorklogDto worklog, DateTime date, bool isAggregated, ILocalizationService localization)
	{
		var item = new WorklogPreviewItem(localization)
		{
			Date = date,
			IsAggregated = isAggregated,
			TicketId = worklog.TicketId,
			Description = worklog.Description ?? string.Empty,
			Duration = worklog.DurationMinutes * 60,
			StartTime = worklog.StartTime,
			EndTime = worklog.EndTime,
			EntryCount = worklog.EntryCount
		};
		item.SaveOriginalValues();
		return item;
	}

	/// <summary>
	/// The heading of <paramref name="date"/> above its rows, such as "Úterý 8. prosince".
	/// </summary>
	public static WorklogPreviewItem DateHeader(DateTime date, ILocalizationService localization)
	{
		var culture = localization.CurrentCulture;
		return new WorklogPreviewItem(localization)
		{
			Date = date,
			IsDateHeader = true,
			DateDisplay = DisplayText.Capitalize(string.Format(culture, localization["SubmitDayHeader"], date), culture)
		};
	}

	public WorklogDto ToWorklog() => new()
	{
		TicketId = TicketId,
		Description = Description,
		StartTime = StartTime,
		EndTime = EndTime,
		DurationMinutes = Duration / 60,
		EntryCount = EntryCount
	};

	public DateTime Date { get; set; }

	public bool IsDateHeader { get; set; }

	/// <summary>
	/// Every other row of a day, counted from its first: the rows a striped table shades.
	/// </summary>
	public bool IsAlternate { get; set; }

	public string? DateDisplay { get; set; }

	/// <summary>
	/// On a day heading: how long the selected rows of the day are, with their edits.
	/// </summary>
	public string SelectedTotalDisplay
	{
		get => _selectedTotalDisplay;
		set => SetProperty(ref _selectedTotalDisplay, value);
	}

	/// <summary>
	/// Whether this row represents an aggregated submission entry (grouped by code+description
	/// per day). In aggregated mode <see cref="StartTime"/> is representative only,
	/// <see cref="EndTime"/> is not meaningful, and <see cref="Duration"/> is directly editable.
	/// </summary>
	public bool IsAggregated { get; set; }

	/// <summary>
	/// How many work entries the row stands for; more than one only in aggregated mode.
	/// </summary>
	public int EntryCount { get; private init; } = 1;

	public string EntryCountDisplay => $"{EntryCount}×";

	/// <summary>
	/// Whether the row stands for more work entries than one, which the count of entries points out.
	/// </summary>
	public bool HasSeveralEntries => EntryCount > 1;

	/// <summary>
	/// Where the project of the ticket ranks by its time in the preview (0 is the longest), -1 without a project.
	/// </summary>
	public int ProjectRank
	{
		get => _projectRank;
		set
		{
			if (SetProperty(ref _projectRank, value))
			{
				OnPropertyChanged(nameof(IsPrimaryProject));
				OnPropertyChanged(nameof(IsSecondaryProject));
			}
		}
	}

	public bool IsPrimaryProject => ProjectRank == 0;

	public bool IsSecondaryProject => ProjectRank == 1;

	/// <summary>
	/// Whether the row is to be sent. A row that can't be selected stays unselected.
	/// </summary>
	public bool IsSelected
	{
		get => _isSelected;
		set
		{
			if (value && !CanBeSelected)
			{
				// Notify so a checkbox that moved on its own snaps back
				OnPropertyChanged();
				return;
			}

			SetProperty(ref _isSelected, value);
		}
	}

	/// <summary>
	/// False while the row lacks a field the provider requires: the provider would reject it.
	/// </summary>
	public bool CanBeSelected => _missingFieldsError == null;

	/// <summary>
	/// The row is shown as wrong: it lacks a field the provider requires, or its last submission failed.
	/// </summary>
	public bool HasError => ErrorMessage != null;

	/// <summary>
	/// What is wrong with the row. A missing field comes first, because it has to be fixed before the
	/// row can be sent again.
	/// </summary>
	public string? ErrorMessage => _missingFieldsError ?? _failure;

	/// <summary>
	/// Whether the last submission of this row failed.
	/// </summary>
	public bool HasFailed => _failure != null;

	public void MarkFailed(string message)
	{
		_failure = message;
		OnErrorChanged();
	}

	/// <summary>
	/// Forgets the failure of the last submission. A missing field stays.
	/// </summary>
	public void ClearFailure()
	{
		_failure = null;
		OnErrorChanged();
	}

	/// <summary>
	/// Shows that the row lacks a field the provider requires, or with null that it lacks none. A row
	/// that lacks one is unselected; once it lacks none again, it gets back the selection it had
	/// before, so a row the user left out stays out.
	/// </summary>
	public void SetMissingFieldsError(string? message)
	{
		var wasMissing = _missingFieldsError != null;
		if (message != null && !wasMissing)
		{
			_selectedBeforeMissingField = _isSelected;
		}

		_missingFieldsError = message;
		OnPropertyChanged(nameof(CanBeSelected));
		OnPropertyChanged(nameof(TicketIdDisplay));
		OnErrorChanged();

		if (message != null)
		{
			IsSelected = false;
		}
		else if (wasMissing)
		{
			IsSelected = _selectedBeforeMissingField;
		}
	}

	private void OnErrorChanged()
	{
		OnPropertyChanged(nameof(HasError));
		OnPropertyChanged(nameof(ErrorMessage));
		OnPropertyChanged(nameof(HasFailed));
	}

	public string? TicketId
	{
		get => _ticketId;
		set
		{
			if (SetProperty(ref _ticketId, value))
			{
				OnPropertyChanged(nameof(HasTicket));
				OnPropertyChanged(nameof(TicketIdDisplay));
			}
		}
	}

	public bool HasTicket => !string.IsNullOrWhiteSpace(TicketId);

	/// <summary>
	/// The ticket as shown: without one, a dash, or a word that says it is missing when the provider requires it.
	/// </summary>
	public string TicketIdDisplay => HasTicket ? TicketId! : CanBeSelected ? "—" : _localization["NoTicket"];

	public string? Description
	{
		get => _description;
		set => SetProperty(ref _description, value);
	}

	public int Duration
	{
		get => _duration;
		set
		{
			if (SetProperty(ref _duration, value))
			{
				UpdateDurationDisplayCache();
			}
		}
	}

	public DateTime StartTime
	{
		get => _startTime;
		set
		{
			if (SetProperty(ref _startTime, value))
			{
				UpdateStartTimeDisplayCache();
				UpdateDurationFromTimes();
			}
		}
	}

	public DateTime EndTime
	{
		get => _endTime;
		set
		{
			if (SetProperty(ref _endTime, value))
			{
				UpdateEndTimeDisplayCache();
				UpdateDurationFromTimes();
			}
		}
	}

	private static readonly string[] TimeFormats = ["h\\:mm", "hh\\:mm", "h\\:m", "hh\\:m"];

	public string StartTimeDisplay
	{
		get => _startTimeDisplay;
		set
		{
			if (TimeSpan.TryParseExact(value, TimeFormats, CultureInfo.InvariantCulture, out var time))
			{
				StartTime = Date.Date.Add(time);
			}
		}
	}

	public string EndTimeDisplay
	{
		get => _endTimeDisplay;
		set
		{
			if (TimeSpan.TryParseExact(value, TimeFormats, CultureInfo.InvariantCulture, out var time))
			{
				EndTime = Date.Date.Add(time);
			}
		}
	}

	public string DurationDisplay
	{
		get => _durationDisplay;
		set
		{
			if (TryParseDuration(value, out var seconds))
			{
				Duration = seconds;
			}
			else
			{
				// Notify so the bound TextBox snaps back to the last valid display value
				OnPropertyChanged(nameof(DurationDisplay));
			}
		}
	}

	// Anchored whole-string match: optional "Xh", optional whitespace, optional "Ym" or "Y min".
	// Must consume the entire input — rejects garbage like "1h -5m", "2h foo", "blah 3m".
	private static readonly System.Text.RegularExpressions.Regex HoursMinutesRegex = new(
		@"^(?:(\d+)\s*h)?\s*(?:(\d+)\s*m(?:in)?)?$",
		System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

	private static bool TryParseDuration(string? text, out int seconds)
	{
		seconds = 0;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}

		var trimmed = text.Trim();

		// Reject explicit negative input — downstream parsers only capture digit groups.
		if (trimmed.StartsWith('-'))
		{
			return false;
		}

		// H:MM or HH:MM form
		if (TimeSpan.TryParseExact(trimmed, TimeFormats, CultureInfo.InvariantCulture, out var ts) && ts >= TimeSpan.Zero)
		{
			seconds = (int)ts.TotalSeconds;
			return true;
		}

		// "Xh Ym", "Xh", "Ym" form, and "X h Y min" as the row shows it
		var match = HoursMinutesRegex.Match(trimmed);
		if (match.Success && (match.Groups[1].Success || match.Groups[2].Success))
		{
			long totalMinutes = 0;
			if (match.Groups[1].Success)
			{
				if (!long.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hours) ||
					hours > int.MaxValue / 60)
				{
					return false;
				}
				totalMinutes += hours * 60;
			}
			if (match.Groups[2].Success)
			{
				if (!long.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes) ||
					minutes > int.MaxValue)
				{
					return false;
				}
				totalMinutes += minutes;
			}

			return TryConvertMinutesToSeconds(totalMinutes, out seconds);
		}

		// Bare integer = minutes
		if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutesOnly) && minutesOnly >= 0)
		{
			return TryConvertMinutesToSeconds(minutesOnly, out seconds);
		}

		return false;
	}

	private static bool TryConvertMinutesToSeconds(long totalMinutes, out int seconds)
	{
		seconds = 0;
		if (totalMinutes < 0 || totalMinutes > int.MaxValue / 60)
		{
			return false;
		}
		seconds = (int)(totalMinutes * 60);
		return true;
	}

	private void UpdateStartTimeDisplayCache()
	{
		_startTimeDisplay = StartTime.ToString("H:mm", CultureInfo.InvariantCulture);
		OnPropertyChanged(nameof(StartTimeDisplay));
	}

	private void UpdateEndTimeDisplayCache()
	{
		_endTimeDisplay = EndTime.ToString("H:mm", CultureInfo.InvariantCulture);
		OnPropertyChanged(nameof(EndTimeDisplay));
	}

	private void UpdateDurationDisplayCache()
	{
		_durationDisplay = DurationFormatter.FormatLong(TimeSpan.FromSeconds(Duration), _localization);
		OnPropertyChanged(nameof(DurationDisplay));
	}

	public void SaveOriginalValues()
	{
		_originalTicketId = TicketId;
		_originalDescription = Description;
		_originalDuration = Duration;
		_originalStartTime = StartTime;
		_originalEndTime = EndTime;
	}

	public void RestoreOriginalValues()
	{
		TicketId = _originalTicketId;
		Description = _originalDescription;
		Duration = _originalDuration;
		StartTime = _originalStartTime;
		EndTime = _originalEndTime;
		IsSelected = true;
	}

	private void UpdateDurationFromTimes()
	{
		// In aggregated mode Start/End are not a real interval — Duration is driven by the user directly.
		if (IsAggregated)
		{
			return;
		}

		if (EndTime > StartTime)
		{
			Duration = (int)(EndTime - StartTime).TotalSeconds;
		}
		else
		{
			Duration = 0;
		}
	}
}
