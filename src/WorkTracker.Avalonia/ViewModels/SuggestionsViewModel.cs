using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// The work suggestions of a day, one tab per plugin, with the row the keyboard and the pointer
/// have selected in the open tab.
/// </summary>
public class SuggestionsViewModel : ObservableObject, IDisposable
{
	private readonly IWorkSuggestionOrchestrator _orchestrator;
	private readonly IWorkSuggestionCache _cache;
	private readonly ISuggestionsViewState _viewState;
	private readonly ILocalizationService _localization;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger<SuggestionsViewModel> _logger;
	private readonly CancellationTokenSource _cts = new();
	private bool _isLoading;
	private bool _hasLoaded;
	private string? _loadError;
	private DateTime _selectedDate;
	private IReadOnlyList<DayOverviewCategory> _projects = [];
	private SuggestionGroupViewModel? _selectedGroup;

	public SuggestionsViewModel(
		IWorkSuggestionOrchestrator orchestrator,
		IWorkSuggestionCache cache,
		ISuggestionsViewState viewState,
		ILocalizationService localization,
		TimeProvider timeProvider,
		ILogger<SuggestionsViewModel> logger)
	{
		_orchestrator = orchestrator;
		_cache = cache;
		_viewState = viewState;
		_localization = localization;
		_timeProvider = timeProvider;
		_logger = logger;
		// One load at a time: the older result could otherwise overwrite the newer one
		RefreshCommand = new AsyncRelayCommand(RefreshAsync, () => !IsLoading);
		SelectCommand = new RelayCommand<WorkSuggestionViewModel>(Select);
	}

	public ObservableCollection<SuggestionGroupViewModel> Groups { get; } = new();

	/// <summary>
	/// The open tab. A tab the user picks is remembered for the next time; the one a load falls back
	/// to, while the remembered source is missing, is not.
	/// </summary>
	public SuggestionGroupViewModel? SelectedGroup
	{
		get => _selectedGroup;
		set
		{
			if (SetProperty(ref _selectedGroup, value) && value != null)
			{
				_viewState.LastSelectedPluginId = value.PluginId;
			}
		}
	}

	/// <summary>
	/// With a single source there is nothing to switch between.
	/// </summary>
	public bool HasSeveralGroups => Groups.Count > 1;

	public bool IsLoading
	{
		get => _isLoading;
		private set
		{
			if (SetProperty(ref _isLoading, value))
			{
				OnPropertyChanged(nameof(IsFirstLoad));
				OnPropertyChanged(nameof(HasNoSources));
				RefreshCommand.NotifyCanExecuteChanged();
			}
		}
	}

	/// <summary>
	/// Loading with nothing to show yet; a reload keeps the loaded suggestions in sight.
	/// </summary>
	public bool IsFirstLoad => IsLoading && Groups.Count == 0;

	/// <summary>
	/// Loading the suggestions failed as a whole, not in one plugin.
	/// </summary>
	public string? LoadError
	{
		get => _loadError;
		private set
		{
			if (SetProperty(ref _loadError, value))
			{
				OnPropertyChanged(nameof(HasLoadError));
				OnPropertyChanged(nameof(HasNoSources));
			}
		}
	}

	public bool HasLoadError => LoadError != null;

	/// <summary>
	/// Loaded, and no plugin had anything to say.
	/// </summary>
	public bool HasNoSources => _hasLoaded && !IsLoading && !HasLoadError && Groups.Count == 0;

	/// <summary>
	/// The selected day, short, as the platform writes it.
	/// </summary>
	public string DateDisplay
	{
		get
		{
			var culture = _localization.CurrentCulture;
			return DisplayText.Capitalize(_localization.GetFormattedString("SuggestionsDate", _selectedDate), culture);
		}
	}

	public IAsyncRelayCommand RefreshCommand { get; }

	/// <summary>
	/// Picks a suggestion: the clicked one, or the selected one when the parameter is null (Enter).
	/// </summary>
	public IRelayCommand<WorkSuggestionViewModel> SelectCommand { get; }

	/// <summary>
	/// Raised when a suggestion is picked by the user
	/// </summary>
	public event Action<WorkSuggestionViewModel>? SuggestionSelected;

	/// <param name="projects">The projects of the selected day, which color the tickets as the entries list does.</param>
	public async Task InitializeAsync(DateTime selectedDate, IReadOnlyList<DayOverviewCategory> projects)
	{
		_selectedDate = selectedDate;
		_projects = projects;
		OnPropertyChanged(nameof(DateDisplay));
		await LoadAsync();
	}

	/// <summary>
	/// Moves the selection in the open tab.
	/// </summary>
	public void MoveSelection(int delta) => SelectedGroup?.MoveSelection(delta);

	/// <summary>
	/// Opens the next (positive <paramref name="delta"/>) or previous tab. It stops at the first and
	/// the last tab, as the rows do.
	/// </summary>
	public void SelectAdjacentGroup(int delta)
	{
		if (SelectedGroup == null || Groups.Count == 0)
		{
			return;
		}

		var index = Math.Clamp(Groups.IndexOf(SelectedGroup) + delta, 0, Groups.Count - 1);
		SelectedGroup = Groups[index];
	}

	private async Task RefreshAsync()
	{
		if (IsLoading)
		{
			return;
		}

		_cache.Invalidate();
		await LoadAsync();
	}

	private async Task LoadAsync()
	{
		var token = _cts.Token;
		IReadOnlyList<SuggestionGroup> groups;
		try
		{
			IsLoading = true;
			LoadError = null;
			groups = await _orchestrator.GetGroupedSuggestionsAsync(_selectedDate, token);
		}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
		{
			return;
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Loading the work suggestions failed");
			groups = [];
			LoadError = _localization.GetString("FailedToLoadSuggestions");
		}

		if (token.IsCancellationRequested)
		{
			return;
		}

		var previous = SelectedGroup?.PluginId;
		SetProperty(ref _selectedGroup, null, nameof(SelectedGroup));
		foreach (var old in Groups)
		{
			old.Dispose();
		}
		Groups.Clear();
		foreach (var group in groups)
		{
			Groups.Add(new SuggestionGroupViewModel(_orchestrator, group, _selectedDate, _projects, _timeProvider));
		}
		OnPropertyChanged(nameof(HasSeveralGroups));

		// Not through the setter: falling back to another source is not the user's choice
		var wanted = previous ?? _viewState.LastSelectedPluginId;
		SetProperty(ref _selectedGroup, Groups.FirstOrDefault(g => g.PluginId == wanted) ?? Groups.FirstOrDefault(), nameof(SelectedGroup));
		_hasLoaded = true;
		IsLoading = false;
		OnPropertyChanged(nameof(HasNoSources));
	}

	private void Select(WorkSuggestionViewModel? suggestion)
	{
		// Enter during a search would pick from the results of the previous query
		if (suggestion == null && SelectedGroup is { IsSearching: true })
		{
			return;
		}

		if ((suggestion ?? SelectedGroup?.SelectedItem) is { } picked)
		{
			SuggestionSelected?.Invoke(picked);
		}
	}

	public void Dispose()
	{
		_cts.Cancel();
		foreach (var group in Groups)
		{
			group.Dispose();
		}
	}
}
