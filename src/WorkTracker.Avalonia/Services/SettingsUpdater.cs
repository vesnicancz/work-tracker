using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;

namespace WorkTracker.Avalonia.Services;

public sealed class SettingsUpdater : ISettingsUpdater
{
	private readonly ISettingsService _settingsService;
	private readonly ITrayIconService _trayIconService;
	private readonly IWorkSuggestionCache _suggestionCache;

	public SettingsUpdater(ISettingsService settingsService, ITrayIconService trayIconService, IWorkSuggestionCache suggestionCache)
	{
		_settingsService = settingsService;
		_trayIconService = trayIconService;
		_suggestionCache = suggestionCache;
	}

	public async Task UpdateSettingsAsync(Action<ApplicationSettings> change, CancellationToken cancellationToken)
	{
		var favoritesChanged = false;
		var ticketRulesChanged = false;

		await _settingsService.UpdateSettingsAsync(
			stored =>
			{
				// Compared by what they hold: a change can put in a new list as well as alter the stored one
				var favorites = stored.FavoriteWorkItems.Select(FavoriteList.Copy).ToList();
				var ticketRules = stored.TicketRules.ToList();
				change(stored);
				favoritesChanged = !FavoriteList.AreSame(favorites, stored.FavoriteWorkItems);
				ticketRulesChanged = !ticketRules.SequenceEqual(stored.TicketRules);
				stored.Appearance = AppearanceMode.Normalize(stored.Appearance);
				stored.AccentColor = AccentColorCatalog.Normalize(stored.AccentColor);
				// Normalize on the way in so only a valid code is ever written back to disk.
				stored.Language = LanguageCatalog.Normalize(stored.Language);
			},
			cancellationToken);

		if (favoritesChanged)
		{
			_trayIconService.RefreshFavoritesMenu();
		}

		if (ticketRulesChanged)
		{
			// What is cached got its tickets from the rules as they were before
			_suggestionCache.Invalidate();
		}
	}
}
