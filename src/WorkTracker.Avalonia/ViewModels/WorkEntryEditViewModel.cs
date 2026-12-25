using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using WorkTracker.Application.Common;
using WorkTracker.Domain.Entities;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

public class WorkEntryEditViewModel : ViewModelBase
{
	private readonly IWorkEntryEditOrchestrator _orchestrator;
	private readonly TimeProvider _timeProvider;
	private readonly ILocalizationService _localization;
	private readonly ILogger<WorkEntryEditViewModel> _logger;
	private bool _isNewEntry = true;
	private int _entryId;
	private string? _ticketId;
	private string? _description;
	private DateTime _startDate;
	private TimeSpan _startTime;
	private DateTime? _endDate;
	private TimeSpan? _endTime;
	private bool _hasEndTime;
	private string? _validationError;
	private bool _isInputValid = true;

	public WorkEntryEditViewModel(
		IWorkEntryEditOrchestrator orchestrator,
		ILocalizationService localization,
		TimeProvider timeProvider,
		ILogger<WorkEntryEditViewModel> logger)
	{
		_orchestrator = orchestrator;
		_localization = localization;
		_timeProvider = timeProvider;
		_logger = logger;
		SaveCommand = new AsyncRelayCommand(SaveAsync, CanSave);
		CancelCommand = new RelayCommand(Cancel);
	}

	public bool IsNewEntry => _isNewEntry;
	public string DialogTitle => IsNewEntry ? _localization["NewWorkEntry"] : _localization["EditWorkEntry"];

	public int EntryId { get => _entryId; set => SetProperty(ref _entryId, value); }

	public string? TicketId
	{
		get => _ticketId;
		set
		{
			if (SetProperty(ref _ticketId, value))
			{
				ValidateInput();
			}
		}
	}

	public string? Description
	{
		get => _description;
		set
		{
			if (SetProperty(ref _description, value))
			{
				ValidateInput();
			}
		}
	}

	public DateTime StartDate
	{
		get => _startDate;
		set
		{
			if (SetProperty(ref _startDate, value))
			{
				ValidateInput();
			}
		}
	}

	public TimeSpan StartTime
	{
		get => _startTime;
		set
		{
			if (SetProperty(ref _startTime, value))
			{
				ValidateInput();
			}
		}
	}

	public DateTime? EndDate
	{
		get => _endDate;
		set
		{
			if (SetProperty(ref _endDate, value))
			{
				ValidateInput();
			}
		}
	}

	public TimeSpan? EndTime
	{
		get => _endTime;
		set
		{
			if (SetProperty(ref _endTime, value))
			{
				ValidateInput();
			}
		}
	}

	public bool HasEndTime
	{
		get => _hasEndTime;
		set
		{
			if (SetProperty(ref _hasEndTime, value))
			{
				if (!value) { EndDate = null; EndTime = null; }
				else if (EndDate == null)
				{
					var now = DateTimeHelper.RoundToMinute(_timeProvider.GetLocalNow().DateTime);
					var candidateEndDateTime = StartDate.Date + new TimeSpan(now.Hour, now.Minute, 0);
					if (candidateEndDateTime <= StartDateTime)
					{
						candidateEndDateTime = StartDateTime.AddHours(1);
					}

					EndDate = candidateEndDateTime.Date;
					EndTime = candidateEndDateTime.TimeOfDay;
				}
				ValidateInput();
			}
		}
	}

	public string? ValidationError { get => _validationError; set => SetProperty(ref _validationError, value); }
	public DateTime StartDateTime => StartDate.Date + StartTime;
	public DateTime? EndDateTime => EndDate.HasValue && EndTime.HasValue ? EndDate.Value.Date + EndTime.Value : null;

	/// <summary>Length of the block between start and end; null while there is no end or it lies before the start.</summary>
	public string? DurationDisplay => EndDateTime is { } end && end >= StartDateTime
		? DurationFormatter.FormatLong(end - StartDateTime, _localization)
		: null;
	public Action? CloseAction { get; set; }
	public bool DialogResult { get; set; }

	public IAsyncRelayCommand SaveCommand { get; }
	public ICommand CancelCommand { get; }

	public void InitializeForEdit(WorkEntry workEntry)
	{
		_isNewEntry = false;
		EntryId = workEntry.Id;
		TicketId = workEntry.TicketId;
		Description = workEntry.Description;
		StartDate = workEntry.StartTime.Date;
		StartTime = workEntry.StartTime.TimeOfDay;

		if (workEntry.EndTime.HasValue)
		{
			HasEndTime = true;
			EndDate = workEntry.EndTime.Value.Date;
			EndTime = workEntry.EndTime.Value.TimeOfDay;
		}
		else
		{
			HasEndTime = false;
		}

		ValidateInput();
	}

	public void InitializeForNew(string? ticketId = null, string? description = null, DateTime? date = null, DateTime? startTime = null, DateTime? endTime = null)
	{
		_isNewEntry = true;
		var now = DateTimeHelper.RoundToMinute(_timeProvider.GetLocalNow().DateTime);
		StartDate = date ?? startTime?.Date ?? now.Date;
		StartTime = startTime?.TimeOfDay ?? new TimeSpan(now.Hour, now.Minute, 0);
		TicketId = ticketId;
		Description = description;

		if (endTime.HasValue)
		{
			HasEndTime = true;
			EndDate = endTime.Value.Date;
			EndTime = endTime.Value.TimeOfDay;
		}
		else
		{
			HasEndTime = false;
		}

		ValidateInput();
	}

	private void ValidateInput()
	{
		ValidationError = _orchestrator.Validate(TicketId, Description, HasEndTime, StartDateTime, EndDateTime);
		_isInputValid = string.IsNullOrEmpty(ValidationError);
		OnPropertyChanged(nameof(DurationDisplay));
		SaveCommand.NotifyCanExecuteChanged();
	}

	/// <summary>
	/// Only wrong input keeps the button disabled. A save that failed shows its error in the same place,
	/// and the user can try it again.
	/// </summary>
	private bool CanSave() => _isInputValid;

	private async Task SaveAsync()
	{
		ValidationError = null;

		try
		{
			var result = _isNewEntry
				? await _orchestrator.SaveNewAsync(TicketId, StartDateTime, EndDateTime, Description, CancellationToken.None)
				: await _orchestrator.SaveExistingAsync(EntryId, TicketId, StartDateTime, EndDateTime, Description, CancellationToken.None);

			if (result.IsFailure)
			{
				ValidationError = _localization.LocalizeError(result);
				return;
			}

			if (!result.Value)
			{
				return;
			}

			DialogResult = true;
			CloseAction?.Invoke();
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Unexpected error saving work entry");
			ValidationError = _localization.GetFormattedString("FailedToSave", ex.Message);
		}
	}

	private void Cancel()
	{
		DialogResult = false;
		CloseAction?.Invoke();
	}
}
