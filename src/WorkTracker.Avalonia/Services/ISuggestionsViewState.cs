using Microsoft.Extensions.Logging;

namespace WorkTracker.Avalonia.Services;

/// <summary>
/// Remembers which source (plugin) of suggestions the user last had open, so the suggestions open
/// on it the next time — within the session and across restarts.
/// </summary>
public interface ISuggestionsViewState
{
	string? LastSelectedPluginId { get; set; }
}

/// <summary>
/// Backs the open source by the settings file, so the choice survives a restart.
/// <para>
/// Reads go straight to the in-memory settings; a write is only persisted when the value actually
/// changes, and is fired off asynchronously because it happens on the UI thread while the user is
/// clicking through the sources. A failed write costs nothing but the restored state.
/// </para>
/// </summary>
internal sealed class SuggestionsViewState : ISuggestionsViewState
{
	private readonly ISettingsService _settingsService;
	private readonly ILogger<SuggestionsViewState> _logger;

	public SuggestionsViewState(ISettingsService settingsService, ILogger<SuggestionsViewState> logger)
	{
		_settingsService = settingsService;
		_logger = logger;
	}

	public string? LastSelectedPluginId
	{
		get => _settingsService.Settings.LastExpandedSuggestionPluginId;
		set
		{
			if (_settingsService.Settings.LastExpandedSuggestionPluginId == value)
			{
				return;
			}

			_ = PersistAsync(value);
		}
	}

	private async Task PersistAsync(string? pluginId)
	{
		try
		{
			await _settingsService.UpdateSettingsAsync(settings => settings.LastExpandedSuggestionPluginId = pluginId, CancellationToken.None);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Failed to persist the open suggestions source");
		}
	}
}
