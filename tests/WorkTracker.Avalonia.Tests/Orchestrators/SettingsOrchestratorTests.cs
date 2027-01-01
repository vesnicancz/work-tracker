using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using WorkTracker.Application.Plugins;
using WorkTracker.Application.Services;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Tests.Common.Helpers;

namespace WorkTracker.Avalonia.Tests.Orchestrators;

public class SettingsOrchestratorTests
{
	private readonly Mock<ISettingsService> _mockSettingsService;
	private readonly Mock<IPluginManager> _mockPluginManager;
	private readonly Mock<ISecureStorage> _mockSecureStorage;
	private readonly Mock<IPluginConfigurationSource> _mockConfigurationSource = new();
	private readonly Mock<IAutostartManager> _mockAutostartManager;
	private readonly Mock<ITrayIconService> _mockTrayIconService;
	private readonly Mock<IRemoteControlCoordinator> _mockRemoteControlCoordinator = new();
	private readonly Mock<IWorkSuggestionCache> _mockSuggestionCache = new();
	private readonly Mock<IActionFeedbackService> _mockActionFeedback = new();
	private readonly Mock<ILocalizationService> _mockLocalization = new();
	private readonly SettingsOrchestrator _orchestrator;

	public SettingsOrchestratorTests()
	{
		_mockSettingsService = new Mock<ISettingsService>();
		_mockPluginManager = new Mock<IPluginManager>();
		_mockSecureStorage = new Mock<ISecureStorage>();
		_mockAutostartManager = new Mock<IAutostartManager>();
		_mockTrayIconService = new Mock<ITrayIconService>();

		_mockSettingsService.Setup(s => s.Settings).Returns(new ApplicationSettings());

		// Like the real service, an update runs the change and hands back the result; the tests that
		// replace Settings are served too, because the change is made on whatever Settings is then.
		_mockSettingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.Returns((Action<ApplicationSettings> change, CancellationToken _) =>
			{
				var current = _mockSettingsService.Object.Settings;
				change(current);
				return Task.FromResult(current);
			});
		_mockConfigurationSource
			.Setup(s => s.Resolve(It.IsAny<IReadOnlyDictionary<string, Dictionary<string, string>>>()))
			.Returns((IReadOnlyDictionary<string, Dictionary<string, string>> user) => user.ToDictionary());
		_mockSecureStorage.Setup(s => s.Protect(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).Returns((string v, string _, string _) => v);
		_mockSecureStorage.Setup(s => s.Unprotect(It.IsAny<string>())).Returns((string v) => v);
		_mockPluginManager.Setup(m => m.CreateDetachedInstance(It.IsAny<IPlugin>())).Returns((IPlugin p) => p);
		_mockPluginManager
			.Setup(m => m.InitializePluginsAsync(It.IsAny<Dictionary<string, Dictionary<string, string>>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([]);
		_mockLocalization
			.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
			.Returns((string key, object[] args) => $"{key}: {string.Join(", ", args)}");

		_orchestrator = new SettingsOrchestrator(
			_mockSettingsService.Object,
			_mockPluginManager.Object,
			_mockSecureStorage.Object,
			_mockConfigurationSource.Object,
			_mockAutostartManager.Object,
			_mockTrayIconService.Object,
			_mockRemoteControlCoordinator.Object,
			_mockSuggestionCache.Object,
			_mockActionFeedback.Object,
			_mockLocalization.Object,
			new Mock<ILogger<SettingsOrchestrator>>().Object);
	}

	private static PluginSettingsEntry Entry(IPluginDescriptor plugin, bool isEnabled = false, params (string Key, string Value)[] configuration)
	{
		return new PluginSettingsEntry(plugin, isEnabled, configuration.ToDictionary(c => c.Key, c => c.Value));
	}

	#region LoadPlugins

	[Fact]
	public void LoadPlugins_NoPlugins_ReturnsEmptyList()
	{
		_mockPluginManager.Setup(p => p.LoadedPlugins).Returns(new Dictionary<string, IPluginDescriptor>());

		var result = _orchestrator.LoadPlugins();

		result.Should().BeEmpty();
	}

	[Fact]
	public void LoadPlugins_WithPlugin_ReturnsIt()
	{
		var plugin = MockPluginFactory.CreatePlugin("test-plugin", "Test Plugin");
		_mockPluginManager.Setup(p => p.LoadedPlugins)
			.Returns(new Dictionary<string, IPluginDescriptor> { ["test-plugin"] = plugin.Object });

		var result = _orchestrator.LoadPlugins();

		result.Should().HaveCount(1);
		result[0].Plugin.Metadata.Name.Should().Be("Test Plugin");
	}

	[Fact]
	public void LoadPlugins_LoadsEnabledState()
	{
		var plugin = MockPluginFactory.CreatePlugin("test-plugin", "Test");
		_mockPluginManager.Setup(p => p.LoadedPlugins)
			.Returns(new Dictionary<string, IPluginDescriptor> { ["test-plugin"] = plugin.Object });

		var settings = new ApplicationSettings
		{
			EnabledPlugins = new Dictionary<string, bool> { ["test-plugin"] = false }
		};
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);

		var result = _orchestrator.LoadPlugins();

		result[0].IsEnabled.Should().BeFalse();
	}

	[Fact]
	public void LoadPlugins_LoadsSavedConfiguration()
	{
		var worklogPlugin = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo",
			new PluginConfigurationField { Key = "ApiUrl", Label = "API URL", IsRequired = true });
		_mockPluginManager.Setup(p => p.LoadedPlugins)
			.Returns(new Dictionary<string, IPluginDescriptor> { ["tempo"] = worklogPlugin.Object });

		var settings = new ApplicationSettings
		{
			PluginConfigurations = new Dictionary<string, Dictionary<string, string>>
			{
				["tempo"] = new() { ["ApiUrl"] = "https://api.tempo.io" }
			}
		};
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);

		var result = _orchestrator.LoadPlugins();

		result[0].Configuration.Should().ContainKey("ApiUrl");
		result[0].Configuration["ApiUrl"].Should().Be("https://api.tempo.io");
	}

	[Fact]
	public void LoadPlugins_ShowsWhatTheConfigurationSourceResolved()
	{
		var worklogPlugin = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo",
			new PluginConfigurationField { Key = "ApiUrl", Label = "API URL", IsRequired = true });
		_mockPluginManager.Setup(p => p.LoadedPlugins)
			.Returns(new Dictionary<string, IPluginDescriptor> { ["tempo"] = worklogPlugin.Object });

		_mockConfigurationSource
			.Setup(s => s.Resolve(It.IsAny<IReadOnlyDictionary<string, Dictionary<string, string>>>()))
			.Returns(new Dictionary<string, Dictionary<string, string>> { ["tempo"] = new() { ["ApiUrl"] = "https://fallback.io" } });

		var result = _orchestrator.LoadPlugins();

		result[0].Configuration.Should().ContainKey("ApiUrl");
		result[0].Configuration["ApiUrl"].Should().Be("https://fallback.io");
	}

	#endregion LoadPlugins

	#region UpdateSettingsAsync

	[Fact]
	public async Task UpdateSettingsAsync_MakesTheChangeOnTheStoredSettings()
	{
		var settings = new ApplicationSettings();
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);

		await _orchestrator.UpdateSettingsAsync(stored => stored.StartMinimized = true, TestContext.Current.CancellationToken);

		settings.StartMinimized.Should().BeTrue();
		_mockSettingsService.Verify(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task UpdateSettingsAsync_FavoritesReplaced_RefreshesTheTrayMenu()
	{
		await _orchestrator.UpdateSettingsAsync(
			stored => stored.FavoriteWorkItems = [new FavoriteWorkItem { Name = "Standup" }],
			TestContext.Current.CancellationToken);

		_mockTrayIconService.Verify(t => t.RefreshFavoritesMenu(), Times.Once);
	}

	[Fact]
	public async Task UpdateSettingsAsync_TicketRulesReplaced_DropsTheCachedSuggestions()
	{
		await _orchestrator.UpdateSettingsAsync(
			stored => stored.TicketRules = [new TicketRule { Text = "Standup", TicketId = "ARCH-42" }],
			TestContext.Current.CancellationToken);

		_mockSuggestionCache.Verify(c => c.Invalidate(), Times.Once);
	}

	[Fact]
	public async Task UpdateSettingsAsync_OtherChange_KeepsTheCachedSuggestions()
	{
		await _orchestrator.UpdateSettingsAsync(stored => stored.StartMinimized = true, TestContext.Current.CancellationToken);

		_mockSuggestionCache.Verify(c => c.Invalidate(), Times.Never);
	}

	[Fact]
	public async Task UpdateSettingsAsync_OtherChange_LeavesTheTrayMenuAlone()
	{
		await _orchestrator.UpdateSettingsAsync(stored => stored.StartMinimized = true, TestContext.Current.CancellationToken);

		_mockTrayIconService.Verify(t => t.RefreshFavoritesMenu(), Times.Never);
	}

	[Fact]
	public async Task UpdateSettingsAsync_SavingFails_DoesNotRefreshTheTrayMenu()
	{
		_mockSettingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new IOException("disk full"));

		var act = () => _orchestrator.UpdateSettingsAsync(
			stored => stored.FavoriteWorkItems = [new FavoriteWorkItem { Name = "Standup" }],
			TestContext.Current.CancellationToken);

		await act.Should().ThrowAsync<IOException>();
		_mockTrayIconService.Verify(t => t.RefreshFavoritesMenu(), Times.Never);
	}

	[Fact]
	public async Task UpdateSettingsAsync_KeepsValidAppearanceAccentColorAndLanguage()
	{
		var settings = new ApplicationSettings();
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);

		await _orchestrator.UpdateSettingsAsync(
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
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);

		await _orchestrator.UpdateSettingsAsync(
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
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);

		await _orchestrator.UpdateSettingsAsync(stored => stored.StartMinimized = true, TestContext.Current.CancellationToken);

		settings.Appearance.Should().Be(AppearanceMode.Light);
		settings.AccentColor.Should().Be("Green");
		settings.Language.Should().Be("en");
	}

	#endregion UpdateSettingsAsync

	#region SetAutostartAsync

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task SetAutostartAsync_StoresTheValueAndTellsTheAutostartManager(bool enabled)
	{
		var settings = new ApplicationSettings { StartWithWindows = !enabled };
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);

		await _orchestrator.SetAutostartAsync(enabled, TestContext.Current.CancellationToken);

		settings.StartWithWindows.Should().Be(enabled);
		_mockAutostartManager.Verify(a => a.SetAutostart(enabled), Times.Once);
	}

	[Fact]
	public async Task SetAutostartAsync_SavingFails_DoesNotTouchTheSystem()
	{
		_mockSettingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new IOException("disk full"));

		var act = () => _orchestrator.SetAutostartAsync(true, TestContext.Current.CancellationToken);

		await act.Should().ThrowAsync<IOException>();
		_mockAutostartManager.Verify(a => a.SetAutostart(It.IsAny<bool>()), Times.Never);
	}

	#endregion SetAutostartAsync

	#region ApplyPluginAsync

	[Fact]
	public async Task ApplyPluginAsync_InvalidEnabledPlugin_ReturnsTheErrorsAndSavesNothing()
	{
		var plugin = MockPluginFactory.CreatePlugin("luxafor", "Luxafor");
		plugin.Setup(p => p.ValidateConfigurationAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginValidationResult.Failure("Bad colour", "Bad timeout"));

		var errors = await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true), TestContext.Current.CancellationToken);

		errors.Should().Equal("Bad colour", "Bad timeout");
		_mockSettingsService.Verify(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()), Times.Never);
		_mockSecureStorage.Verify(s => s.Protect(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
		_mockSecureStorage.Verify(s => s.Remove(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
		_mockPluginManager.Verify(p => p.SetEnabledPlugins(It.IsAny<IEnumerable<string>>()), Times.Never);
		_mockPluginManager.Verify(p => p.InitializePluginsAsync(It.IsAny<Dictionary<string, Dictionary<string, string>>?>(), It.IsAny<CancellationToken>()), Times.Never);
		_mockSuggestionCache.Verify(c => c.Invalidate(), Times.Never);
		_mockRemoteControlCoordinator.Verify(c => c.SyncAsync(It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task ApplyPluginAsync_ValidatesTheConfigurationBeingApplied()
	{
		var plugin = MockPluginFactory.CreatePlugin("luxafor", "Luxafor");

		await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true, ("Color", "Red")), TestContext.Current.CancellationToken);

		plugin.Verify(p => p.ValidateConfigurationAsync(
			It.Is<IDictionary<string, string>>(c => c["Color"] == "Red"), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task ApplyPluginAsync_DisabledPluginWithInvalidConfiguration_IsSavedWithoutValidation()
	{
		var settings = new ApplicationSettings();
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);
		var plugin = MockPluginFactory.CreatePlugin("luxafor", "Luxafor");
		plugin.Setup(p => p.ValidateConfigurationAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginValidationResult.Failure("Bad colour"));

		var errors = await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: false, ("Color", "half-filled")), TestContext.Current.CancellationToken);

		errors.Should().BeEmpty();
		plugin.Verify(p => p.ValidateConfigurationAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
		settings.EnabledPlugins["luxafor"].Should().BeFalse();
		settings.PluginConfigurations["luxafor"].Should().Contain("Color", "half-filled");
	}

	[Fact]
	public async Task ApplyPluginAsync_StoresTheEnabledStateAndTheConfiguration()
	{
		var settings = new ApplicationSettings();
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);
		var plugin = MockPluginFactory.CreatePlugin("tempo", "Tempo");

		var errors = await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true, ("ApiUrl", "https://api.tempo.io")), TestContext.Current.CancellationToken);

		errors.Should().BeEmpty();
		settings.EnabledPlugins["tempo"].Should().BeTrue();
		settings.PluginConfigurations["tempo"].Should().Equal(new Dictionary<string, string> { ["ApiUrl"] = "https://api.tempo.io" });
	}

	[Fact]
	public async Task ApplyPluginAsync_ReplacesTheStoredConfigurationOfThePlugin()
	{
		var settings = new ApplicationSettings();
		settings.PluginConfigurations["tempo"] = new() { ["ApiUrl"] = "https://old", ["Gone"] = "x" };
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);
		var plugin = MockPluginFactory.CreatePlugin("tempo", "Tempo");

		await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true, ("ApiUrl", "https://new")), TestContext.Current.CancellationToken);

		settings.PluginConfigurations["tempo"].Should().Equal(new Dictionary<string, string> { ["ApiUrl"] = "https://new" });
	}

	[Fact]
	public async Task ApplyPluginAsync_ProtectsPasswordFields()
	{
		var settings = new ApplicationSettings();
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);
		var plugin = CreateMockPluginWithPasswordField("tempo", "Tempo", "ApiToken");
		_mockSecureStorage
			.Setup(s => s.Protect("secret-value", "tempo", "ApiToken"))
			.Returns("CS:tempo:ApiToken");

		await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true, ("ApiToken", "secret-value")), TestContext.Current.CancellationToken);

		_mockSecureStorage.Verify(s => s.Protect("secret-value", "tempo", "ApiToken"), Times.Once);
		settings.PluginConfigurations["tempo"]["ApiToken"].Should().Be("CS:tempo:ApiToken");
	}

	[Fact]
	public async Task ApplyPluginAsync_ClearedPassword_RemovesTheCredential()
	{
		var settings = new ApplicationSettings();
		settings.PluginConfigurations["tempo"] = new() { ["ApiToken"] = "CS:tempo:ApiToken" };
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);
		var plugin = CreateMockPluginWithPasswordField("tempo", "Tempo", "ApiToken");

		await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true), TestContext.Current.CancellationToken);

		_mockSecureStorage.Verify(s => s.Remove("tempo", "ApiToken"), Times.Once);
		_mockSecureStorage.Verify(s => s.Protect(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
		settings.PluginConfigurations["tempo"].Should().NotContainKey("ApiToken");
	}

	[Fact]
	public async Task ApplyPluginAsync_LeavesTheOtherPluginsAlone()
	{
		var settings = new ApplicationSettings();
		settings.PluginConfigurations["other"] = new() { ["ApiToken"] = "CS:other:ApiToken", ["Url"] = "https://other" };
		settings.EnabledPlugins["other"] = true;
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);
		var other = CreateMockPluginWithPasswordField("other", "Other", "ApiToken");
		var tempo = CreateMockPluginWithPasswordField("tempo", "Tempo", "ApiToken");
		_mockPluginManager.Setup(p => p.LoadedPlugins)
			.Returns(new Dictionary<string, IPluginDescriptor> { ["other"] = other.Object, ["tempo"] = tempo.Object });

		await _orchestrator.ApplyPluginAsync(Entry(tempo.Object, isEnabled: true, ("ApiToken", "secret")), TestContext.Current.CancellationToken);

		settings.PluginConfigurations["other"].Should().Equal(new Dictionary<string, string> { ["ApiToken"] = "CS:other:ApiToken", ["Url"] = "https://other" });
		settings.EnabledPlugins["other"].Should().BeTrue();
		_mockSecureStorage.Verify(s => s.Protect(It.IsAny<string>(), "other", It.IsAny<string>()), Times.Never);
		_mockSecureStorage.Verify(s => s.Remove("other", It.IsAny<string>()), Times.Never);
	}

	[Fact]
	public async Task ApplyPluginAsync_EnablesThePluginAmongThoseAlreadyStoredAsEnabled()
	{
		var settings = new ApplicationSettings();
		settings.EnabledPlugins["running"] = true;
		settings.EnabledPlugins["off"] = false;
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);
		List<string>? enabled = null;
		_mockPluginManager
			.Setup(p => p.SetEnabledPlugins(It.IsAny<IEnumerable<string>>()))
			.Callback((IEnumerable<string> ids) => enabled = ids.ToList());
		var plugin = MockPluginFactory.CreatePlugin("tempo", "Tempo");

		await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true), TestContext.Current.CancellationToken);

		enabled.Should().BeEquivalentTo("running", "tempo");
	}

	[Fact]
	public async Task ApplyPluginAsync_DisablingThePlugin_TakesItOutOfTheEnabledSet()
	{
		var settings = new ApplicationSettings();
		settings.EnabledPlugins["running"] = true;
		settings.EnabledPlugins["tempo"] = true;
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);
		List<string>? enabled = null;
		_mockPluginManager
			.Setup(p => p.SetEnabledPlugins(It.IsAny<IEnumerable<string>>()))
			.Callback((IEnumerable<string> ids) => enabled = ids.ToList());
		var plugin = MockPluginFactory.CreatePlugin("tempo", "Tempo");

		await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: false), TestContext.Current.CancellationToken);

		enabled.Should().BeEquivalentTo("running");
	}

	[Fact]
	public async Task ApplyPluginAsync_StartsThePluginsFromTheResolvedConfiguration()
	{
		var settings = new ApplicationSettings();
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);
		var resolved = new Dictionary<string, Dictionary<string, string>> { ["tempo"] = new() { ["ApiUrl"] = "https://resolved" } };
		_mockConfigurationSource
			.Setup(s => s.Resolve(It.IsAny<IReadOnlyDictionary<string, Dictionary<string, string>>>()))
			.Returns(resolved);
		var plugin = MockPluginFactory.CreatePlugin("tempo", "Tempo");

		await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true, ("ApiUrl", "https://api.tempo.io")), TestContext.Current.CancellationToken);

		_mockConfigurationSource.Verify(s => s.Resolve(It.Is<IReadOnlyDictionary<string, Dictionary<string, string>>>(
			c => c["tempo"]["ApiUrl"] == "https://api.tempo.io")), Times.Once);
		_mockPluginManager.Verify(p => p.InitializePluginsAsync(resolved, It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task ApplyPluginAsync_InitializesOnlyAfterTheEnabledSetIsKnown()
	{
		var steps = new List<string>();
		_mockPluginManager
			.Setup(p => p.SetEnabledPlugins(It.IsAny<IEnumerable<string>>()))
			.Callback(() => steps.Add("enabled"));
		_mockPluginManager
			.Setup(p => p.InitializePluginsAsync(It.IsAny<Dictionary<string, Dictionary<string, string>>?>(), It.IsAny<CancellationToken>()))
			.Callback(() => steps.Add("initialized"))
			.ReturnsAsync([]);
		_mockSuggestionCache.Setup(c => c.Invalidate()).Callback(() => steps.Add("cache invalidated"));
		_mockRemoteControlCoordinator
			.Setup(c => c.SyncAsync(It.IsAny<CancellationToken>()))
			.Callback(() => steps.Add("remote control synced"))
			.Returns(Task.CompletedTask);
		var plugin = MockPluginFactory.CreatePlugin("tempo", "Tempo");

		await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true), TestContext.Current.CancellationToken);

		steps.Should().Equal("enabled", "initialized", "cache invalidated", "remote control synced");
	}

	[Fact]
	public async Task ApplyPluginAsync_PluginCouldNotStart_TellsTheUserAndStillFinishes()
	{
		_mockPluginManager
			.Setup(m => m.InitializePluginsAsync(It.IsAny<Dictionary<string, Dictionary<string, string>>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([new PluginMetadata { Id = "tempo", Name = "Tempo", Version = new Version(1, 0), Author = "Test" }]);
		var plugin = MockPluginFactory.CreatePlugin("tempo", "Tempo");

		var errors = await _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true), TestContext.Current.CancellationToken);

		errors.Should().BeEmpty();
		_mockActionFeedback.Verify(f => f.ReportFailureAsync(It.Is<string>(m => m.Contains("PluginInitializationFailed") && m.Contains("Tempo")), It.IsAny<CancellationToken>()), Times.Once);
		_mockSuggestionCache.Verify(c => c.Invalidate(), Times.Once);
		_mockRemoteControlCoordinator.Verify(c => c.SyncAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task ApplyPluginAsync_SavingFails_DoesNotRestartAnything()
	{
		_mockSettingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new IOException("disk full"));
		var plugin = MockPluginFactory.CreatePlugin("tempo", "Tempo");

		var act = () => _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true), TestContext.Current.CancellationToken);

		await act.Should().ThrowAsync<IOException>();
		_mockPluginManager.Verify(p => p.InitializePluginsAsync(It.IsAny<Dictionary<string, Dictionary<string, string>>?>(), It.IsAny<CancellationToken>()), Times.Never);
		_mockSuggestionCache.Verify(c => c.Invalidate(), Times.Never);
		_mockRemoteControlCoordinator.Verify(c => c.SyncAsync(It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task ApplyPluginAsync_SavingFails_PutsTheStoredSecretBackIntoTheCredentialStore()
	{
		var settings = new ApplicationSettings();
		settings.PluginConfigurations["tempo"] = new() { ["ApiToken"] = "old-secret" };
		_mockSettingsService.Setup(s => s.Settings).Returns(settings);
		SaveFailsAfterTheChange();
		var plugin = CreateMockPluginWithPasswordField("tempo", "Tempo", "ApiToken");
		var stored = new List<string>();
		_mockSecureStorage
			.Setup(s => s.Protect(It.IsAny<string>(), "tempo", "ApiToken"))
			.Returns((string value, string _, string _) =>
			{
				stored.Add(value);
				return "CS:tempo:ApiToken";
			});

		var act = () => _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true, ("ApiToken", "new-secret")), TestContext.Current.CancellationToken);

		await act.Should().ThrowAsync<IOException>();
		stored.Should().Equal("new-secret", "old-secret");
	}

	[Fact]
	public async Task ApplyPluginAsync_SavingFails_RemovesASecretThatWasNotStoredBefore()
	{
		SaveFailsAfterTheChange();
		var plugin = CreateMockPluginWithPasswordField("tempo", "Tempo", "ApiToken");

		var act = () => _orchestrator.ApplyPluginAsync(Entry(plugin.Object, isEnabled: true, ("ApiToken", "new-secret")), TestContext.Current.CancellationToken);

		await act.Should().ThrowAsync<IOException>();
		_mockSecureStorage.Verify(s => s.Remove("tempo", "ApiToken"), Times.Once);
	}

	/// <summary>
	/// Like the real service when the file can't be written: the change has run on a copy by then,
	/// and the settings in use stay as they were.
	/// </summary>
	private void SaveFailsAfterTheChange()
	{
		_mockSettingsService
			.Setup(s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()))
			.Returns((Action<ApplicationSettings> change, CancellationToken _) =>
			{
				change(_mockSettingsService.Object.Settings.Clone());
				return Task.FromException<ApplicationSettings>(new IOException("disk full"));
			});
	}

	#endregion ApplyPluginAsync

	#region TestConnectionAsync

	[Fact]
	public async Task TestConnectionAsync_NonWorklogPlugin_ReturnsNotAvailable()
	{
		var plugin = MockPluginFactory.CreatePlugin("basic", "Basic");
		var vm = Entry(plugin.Object);

		var result = await _orchestrator.TestConnectionAsync(vm, null, TestContext.Current.CancellationToken);

		result.IsSuccess.Should().BeFalse();
		result.Error.Should().Contain("not available");
	}

	[Fact]
	public async Task TestConnectionAsync_Success_ReturnsSuccess()
	{
		var worklogPlugin = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo",
			new PluginConfigurationField { Key = "ApiUrl", Label = "API URL", IsRequired = true });
		worklogPlugin.Setup(p => p.TestConnectionAsync(It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<bool>.Success(true));

		var vm = Entry(worklogPlugin.Object);

		var result = await _orchestrator.TestConnectionAsync(vm, null, TestContext.Current.CancellationToken);

		result.Should().Be(ConnectionTestResult.Success);
	}

	[Fact]
	public async Task TestConnectionAsync_Failure_ReturnsThePluginsError()
	{
		var worklogPlugin = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo",
			new PluginConfigurationField { Key = "ApiUrl", Label = "API URL", IsRequired = true });
		worklogPlugin.Setup(p => p.TestConnectionAsync(It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<bool>.Failure("Auth failed"));

		var vm = Entry(worklogPlugin.Object);

		var result = await _orchestrator.TestConnectionAsync(vm, null, TestContext.Current.CancellationToken);

		result.Should().Be(ConnectionTestResult.Failure("Auth failed"));
	}

	[Fact]
	public async Task TestConnectionAsync_InvalidConfiguration_ReportsErrorsWithoutInitializing()
	{
		var worklogPlugin = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo");
		worklogPlugin.Setup(p => p.ValidateConfigurationAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginValidationResult.Failure("Field 'API URL' must be an absolute http or https URL"));

		var vm = Entry(worklogPlugin.Object);

		var result = await _orchestrator.TestConnectionAsync(vm, null, TestContext.Current.CancellationToken);

		result.Should().Be(ConnectionTestResult.Failure("Field 'API URL' must be an absolute http or https URL"));
		worklogPlugin.Verify(p => p.InitializeAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
		worklogPlugin.Verify(p => p.TestConnectionAsync(It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task TestConnectionAsync_RunsOnASeparateInstanceAndLeavesTheRunningPluginAlone()
	{
		var running = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo");
		var detached = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo");
		detached.Setup(p => p.InitializeAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
		detached.Setup(p => p.TestConnectionAsync(It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<bool>.Success(true));
		_mockPluginManager.Setup(m => m.CreateDetachedInstance(running.Object)).Returns(detached.Object);
		var vm = Entry(running.Object, isEnabled: false, ("ApiUrl", "https://unsaved"));

		var result = await _orchestrator.TestConnectionAsync(vm, null, TestContext.Current.CancellationToken);

		result.Should().Be(ConnectionTestResult.Success);
		detached.Verify(p => p.InitializeAsync(It.Is<IDictionary<string, string>>(c => c["ApiUrl"] == "https://unsaved"), It.IsAny<CancellationToken>()), Times.Once);
		detached.Verify(p => p.ShutdownAsync(), Times.Once);
		running.Verify(p => p.InitializeAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
		running.Verify(p => p.TestConnectionAsync(It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()), Times.Never);
		running.Verify(p => p.ShutdownAsync(), Times.Never);
	}

	[Fact]
	public async Task TestConnectionAsync_TestThrows_StillShutsTheSeparateInstanceDown()
	{
		var running = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo");
		var detached = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo");
		detached.Setup(p => p.InitializeAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
		detached.Setup(p => p.TestConnectionAsync(It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new OperationCanceledException());
		_mockPluginManager.Setup(m => m.CreateDetachedInstance(running.Object)).Returns(detached.Object);

		var act = () => _orchestrator.TestConnectionAsync(Entry(running.Object), null, TestContext.Current.CancellationToken);

		await act.Should().ThrowAsync<OperationCanceledException>();
		detached.Verify(p => p.ShutdownAsync(), Times.Once);
	}

	[Fact]
	public async Task TestConnectionAsync_InstanceCannotBeCreated_ReportsIt()
	{
		var running = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo");
		_mockPluginManager.Setup(m => m.CreateDetachedInstance(running.Object)).Throws(new InvalidOperationException("no constructor"));

		var result = await _orchestrator.TestConnectionAsync(Entry(running.Object), null, TestContext.Current.CancellationToken);

		result.Should().Be(ConnectionTestResult.Failure("no constructor"));
	}

	[Fact]
	public async Task TestConnectionAsync_InstanceDoesNotStart_ReportsItWithoutTesting()
	{
		var running = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo");
		var detached = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo");
		detached.Setup(p => p.InitializeAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
		_mockPluginManager.Setup(m => m.CreateDetachedInstance(running.Object)).Returns(detached.Object);
		_mockLocalization.Setup(l => l["PluginTestInitializationFailed"]).Returns("Could not start");

		var result = await _orchestrator.TestConnectionAsync(Entry(running.Object), null, TestContext.Current.CancellationToken);

		result.Should().Be(ConnectionTestResult.Failure("Could not start"));
		detached.Verify(p => p.TestConnectionAsync(It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()), Times.Never);
		detached.Verify(p => p.ShutdownAsync(), Times.Once);
	}

	private static Mock<IStatusIndicatorPlugin> CreateStatusIndicator()
	{
		var plugin = new Mock<IStatusIndicatorPlugin>();
		plugin.Setup(p => p.Metadata).Returns(new PluginMetadata { Id = "luxafor", Name = "Luxafor", Version = new Version(1, 0), Author = "Test" });
		plugin.Setup(p => p.GetConfigurationFields()).Returns([]);
		plugin.Setup(p => p.ValidateConfigurationAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginValidationResult.Success());
		plugin.Setup(p => p.InitializeAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
		plugin.As<ITestablePlugin>()
			.Setup(p => p.TestConnectionAsync(It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<bool>.Success(true));
		return plugin;
	}

	[Fact]
	public async Task TestConnectionAsync_StatusIndicator_PutsTheRunningOneAsideForTheTest()
	{
		var descriptor = CreateStatusIndicator();
		var detached = CreateStatusIndicator();
		var steps = new List<string>();
		var suspension = new Mock<IAsyncDisposable>();
		suspension.Setup(s => s.DisposeAsync()).Callback(() => steps.Add("resumed")).Returns(ValueTask.CompletedTask);
		_mockPluginManager
			.Setup(m => m.SuspendPluginAsync("luxafor", It.IsAny<CancellationToken>()))
			.Callback(() => steps.Add("suspended"))
			.ReturnsAsync(suspension.Object);
		_mockPluginManager.Setup(m => m.CreateDetachedInstance(descriptor.Object)).Returns(detached.Object);
		detached.As<ITestablePlugin>()
			.Setup(p => p.TestConnectionAsync(It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.Callback(() => steps.Add("tested"))
			.ReturnsAsync(PluginResult<bool>.Success(true));
		detached.Setup(p => p.ShutdownAsync()).Callback(() => steps.Add("test instance shut down")).Returns(Task.CompletedTask);
		var vm = Entry(descriptor.Object, isEnabled: false, ("WorkColor", "Unsaved"));

		var result = await _orchestrator.TestConnectionAsync(vm, null, TestContext.Current.CancellationToken);

		result.Should().Be(ConnectionTestResult.Success);
		steps.Should().Equal("suspended", "tested", "test instance shut down", "resumed");
		detached.Verify(p => p.InitializeAsync(It.Is<IDictionary<string, string>>(c => c["WorkColor"] == "Unsaved"), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task TestConnectionAsync_StatusIndicatorTestThrows_StillResumesTheRunningOne()
	{
		var descriptor = CreateStatusIndicator();
		var detached = CreateStatusIndicator();
		var suspension = new Mock<IAsyncDisposable>();
		_mockPluginManager.Setup(m => m.SuspendPluginAsync("luxafor", It.IsAny<CancellationToken>())).ReturnsAsync(suspension.Object);
		_mockPluginManager.Setup(m => m.CreateDetachedInstance(descriptor.Object)).Returns(detached.Object);
		detached.As<ITestablePlugin>()
			.Setup(p => p.TestConnectionAsync(It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new OperationCanceledException());

		var act = () => _orchestrator.TestConnectionAsync(Entry(descriptor.Object), null, TestContext.Current.CancellationToken);

		await act.Should().ThrowAsync<OperationCanceledException>();
		suspension.Verify(s => s.DisposeAsync(), Times.Once);
	}

	[Fact]
	public async Task TestConnectionAsync_OtherPlugin_DoesNotPutTheRunningOneAside()
	{
		var running = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo");
		var detached = MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo");
		detached.Setup(p => p.InitializeAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
		detached.Setup(p => p.TestConnectionAsync(It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<bool>.Success(true));
		_mockPluginManager.Setup(m => m.CreateDetachedInstance(running.Object)).Returns(detached.Object);

		await _orchestrator.TestConnectionAsync(Entry(running.Object), null, TestContext.Current.CancellationToken);

		_mockPluginManager.Verify(m => m.SuspendPluginAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	#endregion TestConnectionAsync

	#region With the real SettingsService

	/// <summary>
	/// The plugins start from the plain token, the file holds only the placeholder, and applying a
	/// second plugin neither exposes the first one's token on disk nor hides it from the plugins.
	/// </summary>
	[Fact]
	public async Task ApplyPluginAsync_OnTheRealSettingsService_KeepsSecretsPlainInMemoryAndProtectedOnDisk()
	{
		var directory = Path.Combine(Path.GetTempPath(), $"WorkTracker_Test_{Guid.NewGuid():N}");
		try
		{
			var placeholders = new Dictionary<string, string>();
			var secureStorage = new Mock<ISecureStorage>();
			secureStorage
				.Setup(s => s.Protect(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
				.Returns((string value, string pluginId, string key) =>
				{
					var placeholder = $"CS:{pluginId}:{key}";
					placeholders[placeholder] = value;
					return placeholder;
				});
			secureStorage
				.Setup(s => s.Unprotect(It.IsAny<string>()))
				.Returns((string value) => placeholders.GetValueOrDefault(value, value));

			using var settingsService = new SettingsService(new Mock<ILogger<SettingsService>>().Object, secureStorage.Object, directory);

			var received = new List<Dictionary<string, Dictionary<string, string>>>();
			_mockPluginManager
				.Setup(m => m.InitializePluginsAsync(It.IsAny<Dictionary<string, Dictionary<string, string>>?>(), It.IsAny<CancellationToken>()))
				.Callback((Dictionary<string, Dictionary<string, string>>? configurations, CancellationToken _) =>
					received.Add(configurations!.ToDictionary(pair => pair.Key, pair => new Dictionary<string, string>(pair.Value))))
				.ReturnsAsync([]);

			var orchestrator = new SettingsOrchestrator(
				settingsService,
				_mockPluginManager.Object,
				secureStorage.Object,
				_mockConfigurationSource.Object,
				_mockAutostartManager.Object,
				_mockTrayIconService.Object,
				_mockRemoteControlCoordinator.Object,
				_mockSuggestionCache.Object,
				_mockActionFeedback.Object,
				_mockLocalization.Object,
				new Mock<ILogger<SettingsOrchestrator>>().Object);
			var settingsPath = Path.Combine(directory, "settings.json");
			var tempo = CreateMockPluginWithPasswordField("tempo", "Tempo", "ApiToken");
			var other = CreateMockPluginWithPasswordField("other", "Other", "ApiToken");

			await orchestrator.ApplyPluginAsync(Entry(tempo.Object, isEnabled: true, ("ApiToken", "tempo-secret")), TestContext.Current.CancellationToken);

			received.Should().ContainSingle().Which["tempo"]["ApiToken"].Should().Be("tempo-secret");
			var onDisk = await File.ReadAllTextAsync(settingsPath, TestContext.Current.CancellationToken);
			onDisk.Should().Contain("CS:tempo:ApiToken").And.NotContain("tempo-secret");
			settingsService.Settings.PluginConfigurations["tempo"]["ApiToken"].Should().Be("tempo-secret");

			await orchestrator.ApplyPluginAsync(Entry(other.Object, isEnabled: true, ("ApiToken", "other-secret")), TestContext.Current.CancellationToken);

			received.Should().HaveCount(2);
			received[1]["tempo"]["ApiToken"].Should().Be("tempo-secret");
			received[1]["other"]["ApiToken"].Should().Be("other-secret");
			onDisk = await File.ReadAllTextAsync(settingsPath, TestContext.Current.CancellationToken);
			onDisk.Should().Contain("CS:tempo:ApiToken").And.Contain("CS:other:ApiToken")
				.And.NotContain("tempo-secret").And.NotContain("other-secret");
			settingsService.Settings.PluginConfigurations["tempo"]["ApiToken"].Should().Be("tempo-secret");
		}
		finally
		{
			if (Directory.Exists(directory))
			{
				Directory.Delete(directory, recursive: true);
			}
		}
	}

	/// <summary>
	/// A plugin for another version of the application isn't loaded, and has to work again once it is updated.
	/// </summary>
	[Fact]
	public async Task ApplyPluginAsync_StoredPluginThatIsNotLoaded_KeepsItsConfigurationSecretsAndEnabledState()
	{
		var directory = Directory.CreateTempSubdirectory("WorkTracker_Test_").FullName;
		try
		{
			await File.WriteAllTextAsync(
				Path.Combine(directory, "settings.json"),
				"""{"EnabledPlugins": {"outdated": true}, "PluginConfigurations": {"outdated": {"Url": "https://example.com", "ApiToken": "CS:outdated:ApiToken"}}}""",
				TestContext.Current.CancellationToken);
			var secureStorage = new Mock<ISecureStorage>();
			secureStorage.Setup(s => s.Protect(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).Returns((string _, string pluginId, string key) => $"CS:{pluginId}:{key}");
			secureStorage.Setup(s => s.Unprotect(It.IsAny<string>())).Returns((string value) => value == "CS:outdated:ApiToken" ? "secret" : value);
			using var settingsService = new SettingsService(new Mock<ILogger<SettingsService>>().Object, secureStorage.Object, directory);
			var orchestrator = new SettingsOrchestrator(
				settingsService,
				_mockPluginManager.Object,
				secureStorage.Object,
				_mockConfigurationSource.Object,
				_mockAutostartManager.Object,
				_mockTrayIconService.Object,
				_mockRemoteControlCoordinator.Object,
				_mockSuggestionCache.Object,
				_mockActionFeedback.Object,
				_mockLocalization.Object,
				new Mock<ILogger<SettingsOrchestrator>>().Object);
			var loaded = CreateMockPluginWithPasswordField("loaded", "Loaded", "ApiToken");

			await orchestrator.ApplyPluginAsync(Entry(loaded.Object, isEnabled: true, ("ApiToken", "other-secret")), TestContext.Current.CancellationToken);

			using var reloaded = new SettingsService(new Mock<ILogger<SettingsService>>().Object, secureStorage.Object, directory);
			Assert.True(reloaded.Settings.EnabledPlugins["outdated"]);
			Assert.Equal("https://example.com", reloaded.Settings.PluginConfigurations["outdated"]["Url"]);
			Assert.Equal("secret", reloaded.Settings.PluginConfigurations["outdated"]["ApiToken"]);
			Assert.DoesNotContain("\"secret\"", await File.ReadAllTextAsync(Path.Combine(directory, "settings.json"), TestContext.Current.CancellationToken));
			secureStorage.Verify(s => s.Remove("outdated", It.IsAny<string>()), Times.Never);
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	#endregion With the real SettingsService


	private static Mock<IPlugin> CreateMockPluginWithPasswordField(string id, string name, string passwordFieldKey)
	{
		var plugin = MockPluginFactory.CreatePlugin(id, name,
			new PluginConfigurationField { Key = passwordFieldKey, Label = "API Token", IsRequired = true, Type = PluginConfigurationFieldType.Password });
		plugin.Setup(p => p.InitializeAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(true);
		return plugin;
	}
}
