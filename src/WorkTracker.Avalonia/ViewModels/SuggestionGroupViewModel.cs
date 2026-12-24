using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.ViewModels;

/// <summary>
/// One source of suggestions (one plugin's results), shown as a tab, with its search and the row
/// the keyboard and the pointer have selected.
/// </summary>
public class SuggestionGroupViewModel : ObservableObject, IDisposable
{
	private const int MinSearchLength = 3;

	private readonly IWorkSuggestionOrchestrator _orchestrator;
	private readonly TimeProvider _timeProvider;
	private readonly DateTime _date;
	private readonly IReadOnlyList<DayOverviewCategory> _projects;
	private string _searchText = string.Empty;
	private string _shownQuery = string.Empty;
	private bool _isSearching;
	private WorkSuggestionViewModel? _selectedItem;
	private CancellationTokenSource? _searchCts;

	/// <param name="projects">The projects of the selected day, which color the tickets as the entries list does.</param>
	public SuggestionGroupViewModel(
		IWorkSuggestionOrchestrator orchestrator,
		SuggestionGroup group,
		DateTime date,
		IReadOnlyList<DayOverviewCategory> projects,
		TimeProvider timeProvider)
	{
		_orchestrator = orchestrator;
		_timeProvider = timeProvider;
		_projects = projects;
		PluginId = group.PluginId;
		_date = date;
		Name = group.PluginName;
		IconHint = group.IconHint;
		SupportsSearch = group.SupportsSearch;
		Error = group.Error;
		Count = group.Items.Count;
		Items = new ObservableCollection<WorkSuggestionViewModel>(ToViewModels(group.Items));
		SelectedItem = Items.FirstOrDefault();
	}

	public string PluginId { get; }
	public string Name { get; }
	public string? IconHint { get; }
	public bool SupportsSearch { get; }

	/// <summary>
	/// A source that failed to load has nothing to search in.
	/// </summary>
	public bool CanSearch => SupportsSearch && !HasError;

	/// <summary>
	/// How many suggestions the source has; a search shows its own rows, not a new count.
	/// </summary>
	public int Count { get; }

	public bool HasItems => Items.Count > 0;
	public string? Error { get; private set; }
	public bool HasError => Error != null;

	/// <summary>
	/// The source has nothing to suggest.
	/// </summary>
	public bool IsEmpty => !HasError && !HasItems && _shownQuery.Length == 0;

	/// <summary>
	/// A search found nothing.
	/// </summary>
	public bool HasNoSearchResult => !HasError && !HasItems && _shownQuery.Length > 0;

	public ObservableCollection<WorkSuggestionViewModel> Items { get; }

	public bool IsSearching
	{
		get => _isSearching;
		set => SetProperty(ref _isSearching, value);
	}

	public string SearchText
	{
		get => _searchText;
		set
		{
			if (SetProperty(ref _searchText, value))
			{
				_ = OnSearchTextChanged(value);
			}
		}
	}

	/// <summary>
	/// The row Enter picks; the first one after each load or search.
	/// </summary>
	public WorkSuggestionViewModel? SelectedItem
	{
		get => _selectedItem;
		set
		{
			var previous = _selectedItem;
			if (!SetProperty(ref _selectedItem, value))
			{
				return;
			}

			if (previous != null)
			{
				previous.IsSelected = false;
			}

			if (value != null)
			{
				value.IsSelected = true;
			}
		}
	}

	/// <summary>
	/// Moves the selection by <paramref name="delta"/> rows. It stops at the first and the last row
	/// rather than wrapping, so holding an arrow key never jumps across the list.
	/// </summary>
	public void MoveSelection(int delta)
	{
		if (Items.Count == 0)
		{
			return;
		}

		var index = SelectedItem is { } selected ? Items.IndexOf(selected) : -1;
		var target = index < 0
			? (delta > 0 ? 0 : Items.Count - 1)
			: Math.Clamp(index + delta, 0, Items.Count - 1);
		SelectedItem = Items[target];
	}

	private async Task OnSearchTextChanged(string query)
	{
		_searchCts?.Cancel();
		_searchCts?.Dispose();
		_searchCts = new CancellationTokenSource();
		var token = _searchCts.Token;

		var trimmed = query.Trim();

		// Don't search for 1-2 characters, but do search for empty (= reset to default filter)
		if (trimmed.Length > 0 && trimmed.Length < MinSearchLength)
		{
			IsSearching = false;
			return;
		}

		// Searching from the first keystroke on: the rows in sight belong to the previous query
		IsSearching = true;
		try
		{
			// Debounce — wait before sending API request (skip for empty = reset)
			if (trimmed.Length > 0)
			{
				await Task.Delay(300, token);
			}

			var results = await _orchestrator.SearchPluginAsync(PluginId, trimmed, _date, token);
			token.ThrowIfCancellationRequested();
			ReplaceItems(results, trimmed);
			IsSearching = false;
		}
		catch (OperationCanceledException)
		{
			// A newer query took over, or the popover closed; whoever runs now owns IsSearching
		}
		catch (Exception)
		{
			// Search failed — orchestrator already logs details, keep UI consistent
			IsSearching = false;
		}
	}

	private void ReplaceItems(IReadOnlyList<WorkSuggestion> suggestions, string query)
	{
		SelectedItem = null;
		Items.Clear();
		foreach (var item in ToViewModels(suggestions))
		{
			Items.Add(item);
		}
		_shownQuery = query;
		Error = null;
		SelectedItem = Items.FirstOrDefault();
		OnPropertyChanged(nameof(HasItems));
		OnPropertyChanged(nameof(Error));
		OnPropertyChanged(nameof(HasError));
		OnPropertyChanged(nameof(CanSearch));
		OnPropertyChanged(nameof(IsEmpty));
		OnPropertyChanged(nameof(HasNoSearchResult));
	}

	private List<WorkSuggestionViewModel> ToViewModels(IEnumerable<WorkSuggestion> suggestions)
	{
		// Only dim past events when viewing today — for past/future days the
		// notion of "already happened" is either universal or meaningless.
		var now = _timeProvider.GetLocalNow().DateTime;
		var viewingToday = _date.Date == now.Date;

		return suggestions.Select(s => new WorkSuggestionViewModel
		{
			Title = s.Title,
			TicketId = s.TicketId,
			Description = s.Description,
			StartTime = s.StartTime,
			EndTime = s.EndTime,
			Source = s.Source,
			SourceId = s.SourceId,
			SourceUrl = s.SourceUrl,
			IsPast = viewingToday && s.StartTime.HasValue && (s.EndTime ?? s.StartTime.Value) <= now,
			ProjectRank = ProjectRank(s.TicketId)
		}).ToList();
	}

	private int ProjectRank(string? ticketId)
	{
		var project = DayOverview.ProjectOf(ticketId);
		return project is null
			? -1
			: _projects.FirstOrDefault(category => category.Project == project)?.Index ?? -1;
	}

	public void Dispose()
	{
		_searchCts?.Cancel();
		_searchCts?.Dispose();
		_searchCts = null;
	}
}
