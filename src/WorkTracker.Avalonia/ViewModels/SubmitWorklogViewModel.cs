using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using WorkTracker.Application.Common;
using WorkTracker.Application.DTOs;
using WorkTracker.Application.Services;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// ViewModel for submitting worklogs to upload providers: the preview of one day or a week, its
/// edits and selection, and what the dialog says about them.
/// </summary>
public class SubmitWorklogViewModel : ViewModelBase, IDisposable
{
	private readonly IWorklogSubmissionOrchestrator _orchestrator;
	private readonly TimeProvider _timeProvider;
	private readonly ILocalizationService _localization;
	private readonly ISettingsService _settingsService;
	private readonly IDateRangeService _dateRangeService;
	private readonly ILogger<SubmitWorklogViewModel> _logger;
	private readonly List<ProviderInfo> _allProviders;
	private bool _suppressRecalculation;

	// Whether the preview as it stands went out whole; sending it again would only repeat it
	private bool _everythingSent;
	private DateTime _selectedDate;
	private bool _isWeekly;
	private bool _isLoading;
	private bool _isSending;
	private string _statusMessage = string.Empty;
	private ObservableCollection<WorklogPreviewItem> _previewItems = new();
	private string _totalTimeDisplay = string.Empty;
	private ObservableCollection<ProviderInfo> _availableProviders = new();
	private ProviderInfo? _selectedProvider;
	private bool _hasFailedItems;
	private int _selectedCount;
	private string? _loadError;
	private int _missingFieldsCount;
	private WorklogSubmissionMode _selectedMode;
	private bool _suppressSelectionSync;
	private CancellationTokenSource? _loadPreviewCts;

	public SubmitWorklogViewModel(
		IWorklogSubmissionOrchestrator orchestrator,
		ILocalizationService localization,
		ISettingsService settingsService,
		IDateRangeService dateRangeService,
		TimeProvider timeProvider,
		ILogger<SubmitWorklogViewModel> logger)
	{
		_orchestrator = orchestrator;
		_localization = localization;
		_settingsService = settingsService;
		_dateRangeService = dateRangeService;
		_timeProvider = timeProvider;
		_logger = logger;
		_selectedDate = _timeProvider.GetLocalNow().Date;

		SendCommand = new AsyncRelayCommand(SendAsync, CanSend);
		RetryFailedCommand = new AsyncRelayCommand(RetryFailedAsync, CanRetryFailed);
		// A running submission keeps the dialog open: closing it would dispose this under the upload
		CancelCommand = new RelayCommand(Cancel, () => !IsSending);
		ResetCommand = new RelayCommand(ResetToOriginal);
		InvertSelectionCommand = new RelayCommand(InvertSelection);
		SelectAllCommand = new RelayCommand(SelectAll);
		PreviousPeriodCommand = new RelayCommand(() => ShiftPeriod(-1));
		NextPeriodCommand = new RelayCommand(() => ShiftPeriod(1));

		_allProviders = _orchestrator.LoadAvailableProviders();

		// Every provider is listed, whatever the mode: the provider is the primary choice and the
		// mode follows it (modes a provider cannot do are disabled in the dialog). Filtering the
		// list by mode would hide the very provider the user is trying to switch to.
		AvailableProviders = new ObservableCollection<ProviderInfo>(_allProviders);
		RestorePersistedSelection();
	}

	/// <summary>
	/// Reopens the dialog on the provider that was used last, in the mode that was last used with
	/// <i>that</i> provider. Settings written before per-provider modes existed have no remembered
	/// provider, so they fall back to the old behavior: the global mode decides, and the first
	/// provider that supports it is selected.
	/// </summary>
	private void RestorePersistedSelection()
	{
		var settings = _settingsService.Settings;
		var globalMode = GlobalMode(settings);

		var provider = _allProviders.FirstOrDefault(p => p.Id == settings.LastSubmissionProviderId)
			?? _allProviders.FirstOrDefault(p => p.SupportedModes.HasFlag(globalMode))
			?? _allProviders.FirstOrDefault();

		_selectedMode = provider != null ? ResolveModeFor(provider) : globalMode;

		// Nothing to persist while restoring, and the provider's own mode is already applied.
		WithSuppressedSelectionSync(() => SelectedProvider = provider);
	}

	private static WorklogSubmissionMode GlobalMode(ApplicationSettings settings) =>
		settings.LastSubmissionMode.IsSingleMode() ? settings.LastSubmissionMode : WorklogSubmissionMode.Timed;

	/// <summary>
	/// The mode to show for <paramref name="provider"/>: its own remembered mode when it is still
	/// one the provider supports, otherwise the last global mode, otherwise any mode the provider
	/// does support.
	/// </summary>
	private WorklogSubmissionMode ResolveModeFor(ProviderInfo provider)
	{
		var settings = _settingsService.Settings;

		if (settings.SubmissionModeByProvider.TryGetValue(provider.Id, out var remembered) &&
			remembered.IsSingleMode() &&
			provider.SupportedModes.HasFlag(remembered))
		{
			return remembered;
		}

		var globalMode = GlobalMode(settings);
		if (provider.SupportedModes.HasFlag(globalMode))
		{
			return globalMode;
		}

		if (provider.SupportedModes.HasFlag(WorklogSubmissionMode.Timed))
		{
			return WorklogSubmissionMode.Timed;
		}

		return provider.SupportedModes.HasFlag(WorklogSubmissionMode.Aggregated)
			? WorklogSubmissionMode.Aggregated
			: globalMode;
	}

	private void WithSuppressedSelectionSync(Action action)
	{
		_suppressSelectionSync = true;
		try
		{
			action();
		}
		finally
		{
			_suppressSelectionSync = false;
		}
	}

	#region Properties

	public DateTime SelectedDate
	{
		get => _selectedDate;
		set
		{
			if (SetProperty(ref _selectedDate, value))
			{
				OnPropertyChanged(nameof(DateCaption));
				_ = LoadPreviewAsync();
			}
		}
	}

	public bool IsWeekly
	{
		get => _isWeekly;
		set
		{
			if (SetProperty(ref _isWeekly, value))
			{
				OnPropertyChanged(nameof(DateCaption));
				OnPropertyChanged(nameof(EmptyMessage));
				OnPropertyChanged(nameof(PreviousPeriodTip));
				OnPropertyChanged(nameof(NextPeriodTip));
				_ = LoadPreviewAsync();
			}
		}
	}

	public bool IsLoading
	{
		get => _isLoading;
		set
		{
			if (SetProperty(ref _isLoading, value))
			{
				OnPropertyChanged(nameof(IsEmpty));
				SendCommand.NotifyCanExecuteChanged();
				RetryFailedCommand.NotifyCanExecuteChanged();
			}
		}
	}

	public bool IsSending
	{
		get => _isSending;
		set
		{
			if (SetProperty(ref _isSending, value))
			{
				CancelCommand.NotifyCanExecuteChanged();
				SendCommand.NotifyCanExecuteChanged();
				RetryFailedCommand.NotifyCanExecuteChanged();
			}
		}
	}

	public string StatusMessage
	{
		get => _statusMessage;
		set => SetProperty(ref _statusMessage, value);
	}

	public ObservableCollection<WorklogPreviewItem> PreviewItems
	{
		get => _previewItems;
		set
		{
			if (SetProperty(ref _previewItems, value))
			{
				OnPropertyChanged(nameof(IsEmpty));
			}
		}
	}

	/// <summary>
	/// Nothing to send: the day or the week has no finished work entries.
	/// </summary>
	public bool IsEmpty => !IsLoading && LoadError == null && !WorklogRows.Any();

	/// <summary>
	/// Why the preview could not be loaded, shown in place of the rows; null when it loaded.
	/// </summary>
	public string? LoadError
	{
		get => _loadError;
		private set
		{
			if (SetProperty(ref _loadError, value))
			{
				OnPropertyChanged(nameof(HasLoadError));
				OnPropertyChanged(nameof(IsEmpty));
			}
		}
	}

	public bool HasLoadError => LoadError != null;

	public string EmptyMessage => IsWeekly ? _localization["NoEntriesForWeek"] : _localization["NoEntriesForDay"];

	public string PreviousPeriodTip => IsWeekly ? _localization["PreviousWeek"] : _localization["PreviousDay"];

	public string NextPeriodTip => IsWeekly ? _localization["NextWeek"] : _localization["NextDay"];

	/// <summary>
	/// The day or the week the preview is of, such as "9. 12. 2026" or "7.–13. 12. 2026".
	/// </summary>
	public string DateCaption
	{
		get
		{
			var culture = _localization.CurrentCulture;
			string caption;
			if (IsWeekly)
			{
				var (start, end) = _dateRangeService.GetWeekRange(SelectedDate);
				var key = start.Month == end.Month ? "SubmitWeekCaption" : "SubmitWeekCaptionAcrossMonths";
				caption = string.Format(culture, _localization[key], start, end);
			}
			else
			{
				caption = string.Format(culture, _localization["SubmitDayCaption"], SelectedDate);
			}

			return DisplayText.Capitalize(caption, culture);
		}
	}

	/// <summary>
	/// What happens to the worklogs of the selected mode, and that the edits stay out of the application.
	/// </summary>
	public string DialogNote => IsAggregatedMode ? _localization["SubmitNoteAggregated"] : _localization["SubmitNoteTimed"];

	/// <summary>
	/// How many rows lack a field the selected provider requires, and so can't be selected.
	/// </summary>
	public int MissingFieldsCount
	{
		get => _missingFieldsCount;
		private set
		{
			if (SetProperty(ref _missingFieldsCount, value))
			{
				OnPropertyChanged(nameof(HasMissingFields));
				OnMissingFieldsTextChanged();
			}
		}
	}

	public bool HasMissingFields => MissingFieldsCount > 0;

	/// <summary>
	/// The count of the rows without a ticket for a status line: "2 bez ticketu".
	/// </summary>
	public string MissingFieldsStatus => _localization.GetFormattedString("WithoutTicketCount", MissingFieldsCount);

	/// <summary>
	/// The count of the rows without a ticket, as a sentence: "2 záznamy nemají ticket."
	/// </summary>
	public string MissingFieldsTitle => DisplayText.FormatCount(_localization, "MissingTicketCount", MissingFieldsCount);

	/// <summary>
	/// Why those rows are not selected, then what to do about it in the timed mode, or how the rows
	/// add up in the aggregated one.
	/// </summary>
	public string MissingFieldsHint
	{
		get
		{
			var reason = DisplayText.FormatCount(_localization, "MissingTicketReason", MissingFieldsCount, SelectedProvider?.Name ?? string.Empty);
			return $"{reason} {_localization[IsAggregatedMode ? "SubmitAggregationNote" : "AddTicketInTable"]}";
		}
	}

	private void OnMissingFieldsTextChanged()
	{
		OnPropertyChanged(nameof(MissingFieldsStatus));
		OnPropertyChanged(nameof(MissingFieldsTitle));
		OnPropertyChanged(nameof(MissingFieldsHint));
	}

	private IEnumerable<WorklogPreviewItem> WorklogRows => PreviewItems.Where(i => !i.IsDateHeader);

	public string TotalTimeDisplay
	{
		get => _totalTimeDisplay;
		set => SetProperty(ref _totalTimeDisplay, value);
	}

	public ObservableCollection<ProviderInfo> AvailableProviders
	{
		get => _availableProviders;
		set => SetProperty(ref _availableProviders, value);
	}

	public ProviderInfo? SelectedProvider
	{
		get => _selectedProvider;
		set
		{
			if (!SetProperty(ref _selectedProvider, value))
			{
				return;
			}

			OnPropertyChanged(nameof(CanUseTimedMode));
			OnPropertyChanged(nameof(CanUseAggregatedMode));
			OnMissingFieldsTextChanged();
			SetEverythingSent(false);

			WithSuppressedRecalculation(() =>
			{
				foreach (var row in WorklogRows)
				{
					ApplyRequiredFields(row);
				}
			});

			// The rows without a required field count, also when no selection changed
			RecalculateTotals();

			// The selection made while restoring must not rewrite settings; its mode is already set.
			if (_suppressSelectionSync || value == null)
			{
				return;
			}

			var mode = ResolveModeFor(value);
			if (mode != _selectedMode)
			{
				ApplyMode(mode);
			}

			PersistSelection(value.Id, _selectedMode);
		}
	}

	public bool HasFailedItems
	{
		get => _hasFailedItems;
		private set
		{
			if (SetProperty(ref _hasFailedItems, value))
			{
				RetryFailedCommand.NotifyCanExecuteChanged();
				OnPropertyChanged(nameof(SubmitLabel));
				OnPropertyChanged(nameof(SubmitToolTip));
			}
		}
	}

	/// <summary>
	/// Submit always sends every selected row, and says how many: entries in the timed mode, worklogs
	/// in the aggregated one. Once some rows have failed the others are already in the target system,
	/// so the label has to say that sending them again is what this button does.
	/// </summary>
	public string SubmitLabel => HasFailedItems
		? _localization["ResubmitAll"]
		: DisplayText.FormatCount(_localization, IsAggregatedMode ? "SubmitWorklogCount" : "SubmitEntryCount", _selectedCount);

	public string? SubmitToolTip => HasFailedItems ? _localization["ResubmitAllToolTip"] : null;

	public WorklogSubmissionMode SelectedMode
	{
		get => _selectedMode;
		set
		{
			if (_selectedMode == value)
			{
				return;
			}

			// The dialog disables a mode the selected provider cannot do, so this only guards
			// against a programmatic set. Re-notify so a radio button that moved on its own snaps
			// back to the mode that is actually in effect.
			if (SelectedProvider != null && !SelectedProvider.SupportedModes.HasFlag(value))
			{
				OnPropertyChanged(nameof(IsTimedMode));
				OnPropertyChanged(nameof(IsAggregatedMode));
				return;
			}

			ApplyMode(value);
			PersistSelection(SelectedProvider?.Id, value);
		}
	}

	private void ApplyMode(WorklogSubmissionMode mode)
	{
		_selectedMode = mode;
		OnPropertyChanged(nameof(SelectedMode));
		OnPropertyChanged(nameof(IsTimedMode));
		OnPropertyChanged(nameof(IsAggregatedMode));
		OnPropertyChanged(nameof(DialogNote));
		OnPropertyChanged(nameof(SubmitLabel));
		OnMissingFieldsTextChanged();

		_ = LoadPreviewAsync();
	}

	/// <summary>
	/// Whether the selected provider can submit in <paramref name="mode"/>. With no provider
	/// selected nothing is ruled out yet, so both modes stay available.
	/// </summary>
	private bool SupportsMode(WorklogSubmissionMode mode) =>
		SelectedProvider?.SupportedModes.HasFlag(mode) ?? true;

	/// <summary>
	/// Stores the dialog's current choice: the provider to reopen on, the mode it was last used
	/// with, and that same mode as the global fallback for providers not seen before.
	/// </summary>
	private void PersistSelection(string? providerId, WorklogSubmissionMode mode)
	{
		_ = PersistSettingsAsync(settings =>
		{
			settings.LastSubmissionMode = mode;

			if (!string.IsNullOrEmpty(providerId))
			{
				settings.LastSubmissionProviderId = providerId;
				settings.SubmissionModeByProvider[providerId] = mode;
			}
		});
	}

	private async Task PersistSettingsAsync(Action<ApplicationSettings> change)
	{
		try
		{
			await _settingsService.UpdateSettingsAsync(change, CancellationToken.None);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to persist the submit dialog selection");
		}
	}

	/// <summary>
	/// Whether the Timed radio button is available for the selected provider.
	/// </summary>
	public bool CanUseTimedMode => SupportsMode(WorklogSubmissionMode.Timed);

	/// <summary>
	/// Whether the Aggregated radio button is available for the selected provider.
	/// </summary>
	public bool CanUseAggregatedMode => SupportsMode(WorklogSubmissionMode.Aggregated);

	public bool IsTimedMode
	{
		get => _selectedMode == WorklogSubmissionMode.Timed;
		set
		{
			if (value)
			{
				SelectedMode = WorklogSubmissionMode.Timed;
			}
		}
	}

	public bool IsAggregatedMode
	{
		get => _selectedMode == WorklogSubmissionMode.Aggregated;
		set
		{
			if (value)
			{
				SelectedMode = WorklogSubmissionMode.Aggregated;
			}
		}
	}

	public Action? CloseAction { get; set; }

	#endregion Properties

	#region Commands

	public IAsyncRelayCommand SendCommand { get; }
	public IAsyncRelayCommand RetryFailedCommand { get; }
	public IRelayCommand CancelCommand { get; }
	public ICommand ResetCommand { get; }
	public ICommand InvertSelectionCommand { get; }
	public ICommand SelectAllCommand { get; }

	/// <summary>
	/// Moves to the day before, or the week before when the whole week is submitted.
	/// </summary>
	public ICommand PreviousPeriodCommand { get; }

	/// <summary>
	/// Moves to the day after, or the week after when the whole week is submitted.
	/// </summary>
	public ICommand NextPeriodCommand { get; }

	#endregion Commands

	public async Task InitializeAsync(DateTime? date, bool isWeek)
	{
		_selectedDate = date ?? _timeProvider.GetLocalNow().Date;
		OnPropertyChanged(nameof(SelectedDate));
		_isWeekly = isWeek;
		OnPropertyChanged(nameof(IsWeekly));
		OnPropertyChanged(nameof(DateCaption));
		OnPropertyChanged(nameof(EmptyMessage));
		OnPropertyChanged(nameof(PreviousPeriodTip));
		OnPropertyChanged(nameof(NextPeriodTip));
		await LoadPreviewAsync();
	}

	private void ShiftPeriod(int direction)
	{
		SelectedDate = SelectedDate.AddDays(direction * (IsWeekly ? 7 : 1));
	}

	private async Task LoadPreviewAsync()
	{
		// Cancel any previous in-flight load so fast toggles of mode/week/date can't race and
		// overwrite PreviewItems with stale results. Do NOT dispose the old CTS here — the
		// previous load's token is still in use inside the orchestrator/plugin pipeline, and
		// disposing could surface ObjectDisposedException. GC will clean it up once the last
		// task using it completes.
		var previousCts = _loadPreviewCts;
		_loadPreviewCts = new CancellationTokenSource();
		previousCts?.Cancel();
		var cancellationToken = _loadPreviewCts.Token;

		try
		{
			IsLoading = true;
			HasFailedItems = false;
			LoadError = null;
			StatusMessage = _localization["LoadingPreview"];

			var days = await _orchestrator.LoadPreviewAsync(SelectedDate, IsWeekly, _selectedMode, cancellationToken);

			if (cancellationToken.IsCancellationRequested)
			{
				return;
			}

			// Unsubscribe from old items before replacing
			foreach (var item in WorklogRows)
			{
				item.PropertyChanged -= OnWorklogItemPropertyChanged;
			}

			PreviewItems = new ObservableCollection<WorklogPreviewItem>(ToRows(days));
			SetEverythingSent(false);

			foreach (var item in WorklogRows)
			{
				ApplyRequiredFields(item);
				item.PropertyChanged += OnWorklogItemPropertyChanged;
			}

			RankProjects();
			RecalculateTotals();
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// Superseded by a newer LoadPreviewAsync call — silently drop the stale result.
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to load worklog preview");
			foreach (var item in WorklogRows)
			{
				item.PropertyChanged -= OnWorklogItemPropertyChanged;
			}

			PreviewItems = [];
			RecalculateTotals();
			LoadError = _localization.GetFormattedString("ErrorLoadingPreview", ex.Message);
			StatusMessage = LoadError;
		}
		finally
		{
			if (!cancellationToken.IsCancellationRequested)
			{
				IsLoading = false;
			}
		}
	}

	private List<WorklogPreviewItem> ToRows(IReadOnlyList<WorklogSubmissionDto> days)
	{
		var rows = new List<WorklogPreviewItem>();
		var isAggregated = _selectedMode == WorklogSubmissionMode.Aggregated;

		// A day with nothing to send gets no heading either
		foreach (var day in days.Where(day => day.Worklogs.Count != 0))
		{
			if (IsWeekly)
			{
				rows.Add(WorklogPreviewItem.DateHeader(day.SubmissionDate, _localization));
			}

			rows.AddRange(day.Worklogs.Select((worklog, index) =>
			{
				var row = WorklogPreviewItem.FromWorklog(worklog, day.SubmissionDate, isAggregated, _localization);
				row.IsAlternate = index % 2 == 1;
				return row;
			}));
		}

		return rows;
	}

	private bool CanSend() => !IsSending && !IsLoading && !_everythingSent && WorklogRows.Any(i => i.IsSelected) && SelectedProvider != null;

	private void SetEverythingSent(bool value)
	{
		if (_everythingSent != value)
		{
			_everythingSent = value;
			SendCommand.NotifyCanExecuteChanged();
		}
	}

	private async Task SendAsync()
	{
		if (SelectedProvider == null)
		{
			StatusMessage = _localization["PleaseSelectProvider"];
			return;
		}

		try
		{
			IsSending = true;
			StatusMessage = _localization.GetFormattedString("SubmittingTo", SelectedProvider.Name);

			// Covers the case where nothing in the dialog was touched: the selection restored on
			// open was never written back, and submitting confirms it is the one to remember.
			PersistSelection(SelectedProvider.Id, _selectedMode);

			await SubmitRowsAsync(SelectedProvider, WorklogRows.Where(i => i.IsSelected).ToList(), WorklogRows.ToList());
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to submit worklogs");
			StatusMessage = _localization.GetFormattedString("ErrorPrefix", ex.Message);
		}
		finally
		{
			IsSending = false;
		}
	}

	private bool CanRetryFailed() => !IsSending && !IsLoading && HasFailedItems && WorklogRows.Any(i => i.HasFailed && i.IsSelected) && SelectedProvider != null;

	private async Task RetryFailedAsync()
	{
		if (SelectedProvider == null)
		{
			StatusMessage = _localization["PleaseSelectProvider"];
			return;
		}

		try
		{
			IsSending = true;
			StatusMessage = _localization["RetryingFailed"];

			var failedRows = WorklogRows.Where(i => i.HasFailed && i.IsSelected).ToList();
			await SubmitRowsAsync(SelectedProvider, failedRows, failedRows);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to retry worklogs");
			StatusMessage = _localization.GetFormattedString("ErrorPrefix", ex.Message);
		}
		finally
		{
			IsSending = false;
		}
	}

	/// <summary>
	/// Sends <paramref name="rows"/> and shows the result on them.
	/// </summary>
	/// <param name="provider">Where to send them.</param>
	/// <param name="rows">The rows to send, in order: the errors refer to them by position.</param>
	/// <param name="rowsAnsweredFor">The rows whose previous error no longer applies once the provider answers.</param>
	private async Task SubmitRowsAsync(ProviderInfo provider, IReadOnlyList<WorklogPreviewItem> rows, IReadOnlyList<WorklogPreviewItem> rowsAnsweredFor)
	{
		var worklogs = rows.Select(row => row.ToWorklog()).ToList();
		var outcome = await _orchestrator.SubmitAsync(worklogs, provider.Id, provider.Name, _selectedMode, CancellationToken.None);

		if (outcome.Delivered)
		{
			foreach (var row in rowsAnsweredFor)
			{
				row.ClearFailure();
			}

			MarkFailedRows(rows, outcome.Errors);
		}

		HasFailedItems = WorklogRows.Any(i => i.HasFailed);
		StatusMessage = outcome.StatusMessage;
		SetEverythingSent(outcome.Delivered && outcome.Errors.Count == 0);
	}

	private void MarkFailedRows(IReadOnlyList<WorklogPreviewItem> rows, IReadOnlyList<SubmissionError> errors)
	{
		foreach (var error in errors)
		{
			// Without a position the plugin broke its contract. Guessing a row could mark one that went
			// through; the failure still counts in the status message and the service logged it.
			if (error.WorklogIndex is { } index)
			{
				rows[index].MarkFailed(_localization.LocalizeError(error));
			}
		}
	}

	/// <summary>
	/// Puts a row that lacks a field the selected provider requires into its error state, where it can't
	/// be selected, and takes a row that lacks none out of it.
	/// </summary>
	private void ApplyRequiredFields(WorklogPreviewItem row)
	{
		var required = SelectedProvider?.RequiredFields ?? WorklogFields.None;
		var missing = RequiredWorklogFields.FindMissing(row.ToWorklog(), required);
		row.SetMissingFieldsError(missing is null ? null : _localization.LocalizeError(missing));
	}

	private void Cancel()
	{
		CloseAction?.Invoke();
	}

	public void Dispose()
	{
		_loadPreviewCts?.Cancel();
		_loadPreviewCts?.Dispose();
		_loadPreviewCts = null;
	}

	private void ResetToOriginal()
	{
		WithSuppressedRecalculation(() =>
		{
			foreach (var row in WorklogRows)
			{
				row.RestoreOriginalValues();
				row.ClearFailure();
			}
		});
		HasFailedItems = false;
		RecalculateTotals();
		StatusMessage = _localization["WorklogsResetToOriginal"];
	}

	private void InvertSelection()
	{
		WithSuppressedRecalculation(() =>
		{
			foreach (var row in WorklogRows.Where(r => r.CanBeSelected))
			{
				row.IsSelected = !row.IsSelected;
			}
		});
		RecalculateTotals();
	}

	private void SelectAll()
	{
		WithSuppressedRecalculation(() =>
		{
			foreach (var row in WorklogRows.Where(r => r.CanBeSelected))
			{
				row.IsSelected = true;
			}
		});
		RecalculateTotals();
	}

	private void WithSuppressedRecalculation(Action action)
	{
		_suppressRecalculation = true;
		try
		{
			action();
		}
		finally
		{
			_suppressRecalculation = false;
		}
	}

	/// <summary>
	/// The totals of the selected rows, overall and per day, with the edits; the status line and the
	/// label of the submit button that count them.
	/// </summary>
	private void RecalculateTotals()
	{
		var rows = WorklogRows.ToList();
		var selected = rows.Where(i => i.IsSelected).ToList();
		TotalTimeDisplay = FormatDuration(selected.Sum(i => i.Duration));
		foreach (var header in PreviewItems.Where(i => i.IsDateHeader))
		{
			header.SelectedTotalDisplay = FormatDuration(selected.Where(i => i.Date == header.Date).Sum(i => i.Duration));
		}

		_selectedCount = selected.Count;
		MissingFieldsCount = rows.Count(i => !i.CanBeSelected);
		StatusMessage = SelectionSummary(selected.Count, rows.Count);
		OnPropertyChanged(nameof(SubmitLabel));
		SendCommand.NotifyCanExecuteChanged();
		RetryFailedCommand.NotifyCanExecuteChanged();
	}

	/// <summary>
	/// "5 ze 7 vybráno": Czech says "ze" before a number read with a consonant cluster.
	/// </summary>
	private string SelectionSummary(int selected, int total)
	{
		var key = DisplayText.TakesZe(total) ? "SelectedOfTotalZe" : "SelectedOfTotal";
		return _localization.GetFormattedString(key, selected, total);
	}

	private string FormatDuration(int seconds) => DurationFormatter.FormatLong(TimeSpan.FromSeconds(seconds), _localization);

	/// <summary>
	/// Colors the tickets by project as the main window does: the project with the most time in the
	/// preview first, the next one second.
	/// </summary>
	private void RankProjects()
	{
		var rows = WorklogRows.ToList();
		var projects = rows
			.Select(row => (Project: DayOverview.ProjectOf(row.TicketId), row.Duration))
			.Where(item => item.Project is not null)
			.GroupBy(item => item.Project!, StringComparer.Ordinal)
			.OrderByDescending(group => group.Sum(item => item.Duration))
			.ThenBy(group => group.Key, StringComparer.Ordinal)
			.Select(group => group.Key)
			.ToList();

		foreach (var row in rows)
		{
			row.ProjectRank = DayOverview.ProjectOf(row.TicketId) is { } project ? projects.IndexOf(project) : -1;
		}
	}

	private void OnWorklogItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(WorklogPreviewItem.TicketId) && sender is WorklogPreviewItem row)
		{
			ApplyRequiredFields(row);
			RankProjects();
		}

		// What would go out is no longer what went out
		if (e.PropertyName is nameof(WorklogPreviewItem.TicketId) or nameof(WorklogPreviewItem.Description)
			or nameof(WorklogPreviewItem.StartTime) or nameof(WorklogPreviewItem.EndTime)
			or nameof(WorklogPreviewItem.Duration) or nameof(WorklogPreviewItem.IsSelected))
		{
			SetEverythingSent(false);
		}

		if (!_suppressRecalculation &&
			e.PropertyName is nameof(WorklogPreviewItem.Duration) or nameof(WorklogPreviewItem.IsSelected) or nameof(WorklogPreviewItem.CanBeSelected))
		{
			RecalculateTotals();
		}
	}
}
