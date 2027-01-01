using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class SettingsUpdaterTests
{
	private readonly Mock<ISettingsService> _settingsService = new();
	private readonly Mock<ITrayIconService> _trayIconService = new();
	private readonly Mock<IWorkSuggestionCache> _suggestionCache = new();
	private readonly SettingsUpdater _updater;

	public SettingsUpdaterTests()
	{
		_settingsService.Setup(s => s.Settings).Returns(new ApplicationSettings());

		// Like the real service, an update runs the change and hands back the result; the tests that
		// replace Settings are served too, because the change is made on whatever Settings is then.
		_settingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.Returns((Action<ApplicationSettings> change, CancellationToken _) =>
			{
				var current = _settingsService.Object.Settings;
				change(current);
				return Task.FromResult(current);
			});

		_updater = new SettingsUpdater(_settingsService.Object, _trayIconService.Object, _suggestionCache.Object);
	}

	[Fact]
	public async Task UpdateSettingsAsync_MakesTheChangeOnTheStoredSettings()
	{
		var settings = new ApplicationSettings();
		_settingsService.Setup(s => s.Settings).Returns(settings);

		await _updater.UpdateSettingsAsync(stored => stored.StartMinimized = true, TestContext.Current.CancellationToken);

		settings.StartMinimized.Should().BeTrue();
		_settingsService.Verify(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task UpdateSettingsAsync_FavoritesReplaced_RefreshesTheTrayMenu()
	{
		await _updater.UpdateSettingsAsync(
			stored => stored.FavoriteWorkItems = [new FavoriteWorkItem { Name = "Standup" }],
			TestContext.Current.CancellationToken);

		_trayIconService.Verify(t => t.RefreshFavoritesMenu(), Times.Once);
	}

	[Fact]
	public async Task UpdateSettingsAsync_TicketRulesReplaced_DropsTheCachedSuggestions()
	{
		await _updater.UpdateSettingsAsync(
			stored => stored.TicketRules = [new TicketRule { Text = "Standup", TicketId = "ARCH-42" }],
			TestContext.Current.CancellationToken);

		_suggestionCache.Verify(c => c.Invalidate(), Times.Once);
	}

	[Fact]
	public async Task UpdateSettingsAsync_OtherChange_KeepsTheCachedSuggestions()
	{
		await _updater.UpdateSettingsAsync(stored => stored.StartMinimized = true, TestContext.Current.CancellationToken);

		_suggestionCache.Verify(c => c.Invalidate(), Times.Never);
	}

	[Fact]
	public async Task UpdateSettingsAsync_OtherChange_LeavesTheTrayMenuAlone()
	{
		await _updater.UpdateSettingsAsync(stored => stored.StartMinimized = true, TestContext.Current.CancellationToken);

		_trayIconService.Verify(t => t.RefreshFavoritesMenu(), Times.Never);
	}

	[Fact]
	public async Task UpdateSettingsAsync_SavingFails_DoesNotRefreshTheTrayMenu()
	{
		_settingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new IOException("disk full"));

		var act = () => _updater.UpdateSettingsAsync(
			stored => stored.FavoriteWorkItems = [new FavoriteWorkItem { Name = "Standup" }],
			TestContext.Current.CancellationToken);

		await act.Should().ThrowAsync<IOException>();
		_trayIconService.Verify(t => t.RefreshFavoritesMenu(), Times.Never);
	}

	[Fact]
	public async Task UpdateSettingsAsync_KeepsValidAppearanceAccentColorAndLanguage()
	{
		var settings = new ApplicationSettings();
		_settingsService.Setup(s => s.Settings).Returns(settings);

		await _updater.UpdateSettingsAsync(
			stored =>
			{
				stored.Appearance = AppearanceMode.Light;
				stored.AccentColor = "Orange";
				stored.Language = "cs";
			},
			TestContext.Current.CancellationToken);

		settings.Appearance.Should().Be(AppearanceMode.Light);
		settings.AccentColor.Should().Be("Orange");
		settings.Language.Should().Be("cs");
	}

	[Fact]
	public async Task UpdateSettingsAsync_UnknownAppearanceAccentColorAndLanguage_FallBackToSystem()
	{
		var settings = new ApplicationSettings();
		_settingsService.Setup(s => s.Settings).Returns(settings);

		await _updater.UpdateSettingsAsync(
			stored =>
			{
				stored.Appearance = "Sepia";
				stored.AccentColor = "Chartreuse";
				stored.Language = "klingon";
			},
			TestContext.Current.CancellationToken);

		settings.Appearance.Should().Be(AppearanceMode.System);
		settings.AccentColor.Should().Be(AccentColorCatalog.System);
		settings.Language.Should().Be(LanguageCatalog.SystemLanguage);
	}

	[Fact]
	public async Task UpdateSettingsAsync_UnrelatedChange_KeepsTheStoredAppearanceAccentColorAndLanguage()
	{
		var settings = new ApplicationSettings { Appearance = AppearanceMode.Light, AccentColor = "Green", Language = "en" };
		_settingsService.Setup(s => s.Settings).Returns(settings);

		await _updater.UpdateSettingsAsync(stored => stored.StartMinimized = true, TestContext.Current.CancellationToken);

		settings.Appearance.Should().Be(AppearanceMode.Light);
		settings.AccentColor.Should().Be("Green");
		settings.Language.Should().Be("en");
	}

	[Fact]
	public async Task UpdateSettingsAsync_FavoriteChangedInTheStoredList_RefreshesTheTrayMenu()
	{
		_settingsService.Setup(s => s.Settings).Returns(new ApplicationSettings { FavoriteWorkItems = [new FavoriteWorkItem { Name = "Standup" }] });

		await _updater.UpdateSettingsAsync(stored => stored.FavoriteWorkItems[0].Name = "Daily", TestContext.Current.CancellationToken);

		_trayIconService.Verify(t => t.RefreshFavoritesMenu(), Times.Once);
	}

	[Fact]
	public async Task UpdateSettingsAsync_FavoritesReplacedByTheSameOnes_LeavesTheTrayMenuAlone()
	{
		_settingsService.Setup(s => s.Settings).Returns(new ApplicationSettings { FavoriteWorkItems = [new FavoriteWorkItem { Name = "Standup" }] });

		await _updater.UpdateSettingsAsync(stored => stored.FavoriteWorkItems = stored.FavoriteWorkItems.ToList(), TestContext.Current.CancellationToken);

		_trayIconService.Verify(t => t.RefreshFavoritesMenu(), Times.Never);
	}

	[Fact]
	public async Task UpdateSettingsAsync_TicketRuleAddedToTheStoredList_DropsTheCachedSuggestions()
	{
		await _updater.UpdateSettingsAsync(
			stored => stored.TicketRules.Add(new TicketRule { Text = "Standup", TicketId = "ARCH-42" }),
			TestContext.Current.CancellationToken);

		_suggestionCache.Verify(c => c.Invalidate(), Times.Once);
	}
}
