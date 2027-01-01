using Microsoft.Extensions.Logging;
using WorkTracker.Application.Plugins;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Orchestrators;

/// <summary>
/// Orchestrator for fetching and presenting work suggestions from external sources. A suggestion
/// that comes without a ticket, such as a calendar event, gets the one the user's ticket rules give
/// to its title.
/// </summary>
public class WorkSuggestionOrchestrator : IWorkSuggestionOrchestrator
{
	private readonly IPluginManager _pluginManager;
	private readonly ISettingsService _settingsService;
	private readonly ILogger<WorkSuggestionOrchestrator> _logger;

	public WorkSuggestionOrchestrator(IPluginManager pluginManager, ISettingsService settingsService, ILogger<WorkSuggestionOrchestrator> logger)
	{
		_pluginManager = pluginManager;
		_settingsService = settingsService;
		_logger = logger;
	}

	public bool HasSuggestionPlugins => _pluginManager.WorkSuggestionPlugins.Any();

	public async Task<IReadOnlyList<SuggestionGroup>> GetGroupedSuggestionsAsync(DateTime date, CancellationToken cancellationToken)
	{
		var plugins = _pluginManager.WorkSuggestionPlugins.ToList();
		if (plugins.Count == 0)
		{
			return [];
		}

		var tasks = plugins.Select(async plugin =>
		{
			try
			{
				var result = await plugin.GetSuggestionsAsync(date, cancellationToken);
				if (result.IsFailure)
				{
					_logger.LogWarning("Plugin {Name} failed: {Error}", plugin.Metadata.Name, result.Error);
					return new SuggestionGroup
					{
						PluginId = plugin.Metadata.Id,
						PluginName = plugin.Metadata.Name,
						SupportsSearch = plugin.SupportsSearch,
						Items = [],
						Error = result.Error,
						IconHint = plugin.Metadata.IconName ?? "lightbulb"
					};
				}

				return new SuggestionGroup
				{
					PluginId = plugin.Metadata.Id,
					PluginName = plugin.Metadata.Name,
					SupportsSearch = plugin.SupportsSearch,
					Items = Sort(result.Value),
					IconHint = plugin.Metadata.IconName ?? "lightbulb"
				};
			}
			// Only the caller's cancellation ends the whole call. A plugin's own timeout is that plugin's failure.
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
			catch (Exception ex)
			{
				_logger.LogError(ex, "Plugin {Name} threw an exception: {Message}", plugin.Metadata.Name, ex.Message);
				return new SuggestionGroup
				{
					PluginId = plugin.Metadata.Id,
					PluginName = plugin.Metadata.Name,
					SupportsSearch = plugin.SupportsSearch,
					Items = [],
					Error = "Failed to load suggestions",
					IconHint = plugin.Metadata.IconName ?? "lightbulb"
				};
			}
		});

		var groups = await Task.WhenAll(tasks);
		return groups;
	}

	public async Task<IReadOnlyList<WorkSuggestion>> SearchPluginAsync(
		string pluginId, string query, DateTime date, CancellationToken cancellationToken)
	{
		var plugin = _pluginManager.GetPlugin<IWorkSuggestionPlugin>(pluginId);
		if (plugin == null)
		{
			return [];
		}

		try
		{
			var result = string.IsNullOrWhiteSpace(query) || !plugin.SupportsSearch
				? await plugin.GetSuggestionsAsync(date, cancellationToken)
				: await plugin.SearchAsync(query, cancellationToken);

			if (result.IsFailure)
			{
				_logger.LogWarning("Search in plugin {Name} failed: {Error}", plugin.Metadata.Name, result.Error);
				return [];
			}

			return Sort(result.Value);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Search in plugin {Name} threw an exception", plugin.Metadata.Name);
			return [];
		}
	}

	private List<WorkSuggestion> Sort(IEnumerable<WorkSuggestion>? suggestions)
	{
		var rules = _settingsService.Settings.TicketRules;

		return (suggestions ?? [])
			.Select(suggestion => WithTicketFromRules(suggestion, rules))
			.OrderBy(s => s.StartTime ?? DateTime.MaxValue)
			.ThenBy(s => s.Title)
			.ToList();
	}

	private static WorkSuggestion WithTicketFromRules(WorkSuggestion suggestion, IReadOnlyList<TicketRule> rules)
	{
		if (!string.IsNullOrWhiteSpace(suggestion.TicketId) || TicketRuleMatcher.FindTicket(rules, suggestion.Title) is not { } ticketId)
		{
			return suggestion;
		}

		return new WorkSuggestion
		{
			Title = suggestion.Title,
			TicketId = ticketId,
			Description = suggestion.Description,
			StartTime = suggestion.StartTime,
			EndTime = suggestion.EndTime,
			Source = suggestion.Source,
			SourceId = suggestion.SourceId,
			SourceUrl = suggestion.SourceUrl
		};
	}
}
