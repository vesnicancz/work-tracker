using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Tests.Common.Helpers;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class PluginSettingsViewModelTests
{
	private sealed class Harness
	{
		public Mock<ISettingsOrchestrator> Orchestrator { get; } = new();
		public Mock<ILocalizationService> Localization { get; } = new();
		public Mock<IClipboardService> Clipboard { get; } = new();
		public FakeTimeProvider Time { get; } = new();

		/// <summary>
		/// Every entry the view model asked to apply, in order.
		/// </summary>
		public List<PluginSettingsEntry> Applied { get; } = new();

		public Harness(params PluginSettingsEntry[] entries)
		{
			Orchestrator.Setup(o => o.LoadPlugins()).Returns(entries.ToList());
			Orchestrator
				.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
				.Callback((PluginSettingsEntry entry, CancellationToken _) => Applied.Add(entry))
				.ReturnsAsync([]);
			Localization.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
				.Returns((string key, object[] args) => $"{key}: {string.Join(", ", args)}");
			Localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
			Clipboard.Setup(c => c.SetTextAsync(It.IsAny<string>())).Returns(Task.CompletedTask);
		}

		public PluginSettingsViewModel CreateViewModel()
		{
			return new PluginSettingsViewModel(Orchestrator.Object, Localization.Object, new ClipboardCopy(Clipboard.Object, Time, NullLogger.Instance), NullLogger.Instance);
		}

		public void ApplyReturns(params string[] errors)
		{
			Orchestrator
				.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
				.Callback((PluginSettingsEntry entry, CancellationToken _) => Applied.Add(entry))
				.ReturnsAsync(errors);
		}
	}

	private static PluginSettingsEntry Entry(string id, bool isEnabled = false, params (string Key, string Value)[] configuration)
	{
		var plugin = MockPluginFactory.CreatePlugin(id, id.ToUpperInvariant(),
			new PluginConfigurationField { Key = "Url", Label = "Url" },
			new PluginConfigurationField { Key = "Color", Label = "Color" });

		return new PluginSettingsEntry(plugin.Object, isEnabled, configuration.ToDictionary(c => c.Key, c => c.Value));
	}

	private static Mock<T> Plugin<T>(string id) where T : class, IPlugin
	{
		var plugin = new Mock<T>();
		plugin.Setup(p => p.Metadata).Returns(MockPluginFactory.CreateMetadata(id, id));
		plugin.Setup(p => p.GetConfigurationFields()).Returns([]);
		return plugin;
	}

	private static PluginSettingsEntry Entry(IPlugin plugin) => new(plugin, false, new Dictionary<string, string>());

	#region Groups and selection

	[Fact]
	public void Groups_FollowTheInterfaceOfEachPlugin_InAFixedOrder()
	{
		var vm = new Harness(
			Entry(Plugin<IStatusIndicatorPlugin>("luxafor").Object),
			Entry(MockPluginFactory.CreateSuggestionPlugin("jira", "Jira").Object),
			Entry(MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo").Object),
			Entry(Plugin<IRemoteControlPlugin>("mcp").Object),
			Entry(MockPluginFactory.CreatePlugin("unknown", "Unknown").Object)).CreateViewModel();

		vm.Groups.Select(g => (g.Kind, g.Title, Ids: string.Join(",", g.Items.Select(i => i.Plugin.Metadata.Id))))
			.Should().Equal(
				(PluginKind.WorklogUpload, "PluginKindWorklogUpload", "tempo"),
				(PluginKind.WorkSuggestion, "PluginKindWorkSuggestion", "jira"),
				(PluginKind.ControlAndIndication, "PluginKindControlAndIndication", "luxafor,mcp,unknown"));
	}

	[Fact]
	public void APluginWithTwoKinds_IsListedOnce_UnderTheFirst()
	{
		var both = Plugin<IWorklogUploadPlugin>("both");
		both.As<IWorkSuggestionPlugin>();

		var vm = new Harness(Entry(both.Object)).CreateViewModel();

		vm.Groups.Should().ContainSingle().Which.Kind.Should().Be(PluginKind.WorklogUpload);
		vm.Items.Should().ContainSingle();
	}

	[Fact]
	public void Groups_WithoutAPlugin_AreLeftOut()
	{
		var vm = new Harness(Entry(MockPluginFactory.CreateSuggestionPlugin("jira", "Jira").Object)).CreateViewModel();

		vm.Groups.Should().ContainSingle().Which.Kind.Should().Be(PluginKind.WorkSuggestion);
	}

	[Fact]
	public void Rows_AreEachHeadingFollowedByItsPlugins()
	{
		var vm = new Harness(
			Entry(Plugin<IStatusIndicatorPlugin>("luxafor").Object),
			Entry(MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo").Object)).CreateViewModel();

		vm.Rows.Should().Equal(vm.Groups[0], vm.Groups[0].Items[0], vm.Groups[1], vm.Groups[1].Items[0]);
	}

	[Fact]
	public void TheFirstPluginListed_IsSelected()
	{
		var vm = new Harness(
			Entry(Plugin<IStatusIndicatorPlugin>("luxafor").Object),
			Entry(MockPluginFactory.CreateWorklogPlugin("tempo", "Tempo").Object)).CreateViewModel();

		vm.SelectedItem!.Plugin.Metadata.Id.Should().Be("tempo");
		vm.IsDetailOpen.Should().BeFalse();
	}

	[Fact]
	public void WithoutPlugins_NothingIsListedOrSelected()
	{
		var vm = new Harness().CreateViewModel();

		vm.HasPlugins.Should().BeFalse();
		vm.Groups.Should().BeEmpty();
		vm.Rows.Should().BeEmpty();
		vm.SelectedItem.Should().BeNull();
		vm.ApplyCommand.CanExecute(null).Should().BeFalse();
		vm.TestConnectionCommand.CanExecute(null).Should().BeFalse();
	}

	[Fact]
	public void RefreshTexts_RenamesTheGroups()
	{
		var harness = new Harness(Entry("a"));
		var vm = harness.CreateViewModel();
		harness.Localization.Setup(l => l["PluginKindControlAndIndication"]).Returns("Ovládání a indikace");

		vm.RefreshTexts();

		vm.Groups.Single().Title.Should().Be("Ovládání a indikace");
	}

	[Fact]
	public void OpeningAPlugin_SelectsItAndOpensItsPage_AndClosingGoesBack()
	{
		var vm = new Harness(Entry("a"), Entry("b")).CreateViewModel();

		vm.OpenDetailCommand.Execute(vm.Items[1]);

		vm.SelectedItem.Should().Be(vm.Items[1]);
		vm.IsDetailOpen.Should().BeTrue();

		vm.CloseDetail().Should().BeTrue();
		vm.IsDetailOpen.Should().BeFalse();
		vm.SelectedItem.Should().Be(vm.Items[1], "going back keeps the plugin to put the focus on");
		vm.CloseDetail().Should().BeFalse("there was nothing to go back from");
	}

	[Fact]
	public void GoingBack_KeepsTheEditsOfThePlugin()
	{
		var vm = new Harness(Entry("a")).CreateViewModel();
		vm.OpenDetailCommand.Execute(vm.Items[0]);
		vm.Items[0].ConfigurationFields.First().Value = "edited";

		vm.CloseDetailCommand.Execute(null);
		vm.OpenDetailCommand.Execute(vm.Items[0]);

		vm.Items[0].ConfigurationFields.First().Value.Should().Be("edited");
		vm.Items[0].HasPendingChanges.Should().BeTrue();
		vm.ApplyCommand.CanExecute(null).Should().BeTrue();
	}

	#endregion

	#region Pending changes

	[Fact]
	public void AfterLoading_NothingIsPendingAndApplyIsDisabled()
	{
		var vm = new Harness(Entry("a", isEnabled: true, ("Url", "https://a"))).CreateViewModel();

		vm.Items.Single().HasPendingChanges.Should().BeFalse();
		vm.ApplyCommand.CanExecute(null).Should().BeFalse();
	}

	[Fact]
	public void EditingAField_MakesTheCardPendingAndEnablesApply()
	{
		var vm = new Harness(Entry("a", isEnabled: true, ("Url", "https://a"))).CreateViewModel();
		var canExecuteChanged = 0;
		vm.ApplyCommand.CanExecuteChanged += (_, _) => canExecuteChanged++;

		vm.Items.Single().ConfigurationFields.Single(f => f.Key == "Url").Value = "https://edited";

		vm.Items.Single().HasPendingChanges.Should().BeTrue();
		vm.ApplyCommand.CanExecute(null).Should().BeTrue();
		canExecuteChanged.Should().BePositive();
	}

	[Fact]
	public void EditingAFieldOfAnotherCard_DoesNotEnableApplyOfTheSelectedOne()
	{
		var vm = new Harness(Entry("a"), Entry("b")).CreateViewModel();
		vm.SelectedItem = vm.Items[0];

		vm.Items[1].ConfigurationFields.First().Value = "edited";

		vm.Items[1].HasPendingChanges.Should().BeTrue();
		vm.ApplyCommand.CanExecute(null).Should().BeFalse();

		vm.SelectedItem = vm.Items[1];

		vm.ApplyCommand.CanExecute(null).Should().BeTrue();
	}

	[Fact]
	public async Task Apply_SendsTheSelectedCardAsItIsAndClearsThePending()
	{
		var harness = new Harness(Entry("a"), Entry("b", isEnabled: true, ("Url", "https://b")));
		var vm = harness.CreateViewModel();
		vm.SelectedItem = vm.Items[1];
		vm.Items[1].ConfigurationFields.Single(f => f.Key == "Color").Value = "Red";

		await vm.ApplyCommand.ExecuteAsync(null);

		var sent = harness.Applied.Should().ContainSingle().Subject;
		sent.Plugin.Metadata.Id.Should().Be("b");
		sent.IsEnabled.Should().BeTrue();
		sent.Configuration.Should().Contain("Url", "https://b").And.Contain("Color", "Red");
		vm.Items[1].HasPendingChanges.Should().BeFalse();
		vm.ApplyCommand.CanExecute(null).Should().BeFalse();
	}

	[Fact]
	public async Task Apply_WithValidationErrors_ShowsThemAndLeavesTheCardPending()
	{
		var harness = new Harness(Entry("a", isEnabled: true));
		harness.ApplyReturns("Bad colour", "Bad timeout");
		var vm = harness.CreateViewModel();
		vm.Items[0].ConfigurationFields.First().Value = "edited";

		await vm.ApplyCommand.ExecuteAsync(null);

		var card = vm.Items[0];
		card.HasApplyError.Should().BeTrue();
		card.ApplyError.Should().Contain("PluginConfigurationInvalid")
			.And.Contain("Bad colour").And.Contain("Bad timeout");
		card.HasPendingChanges.Should().BeTrue();
		card.IsEnabled.Should().BeTrue("Apply does not touch the switch");
		vm.ApplyCommand.CanExecute(null).Should().BeTrue();
	}

	[Fact]
	public async Task Apply_AfterRefusal_ClearsTheErrorWhenItSucceeds()
	{
		var harness = new Harness(Entry("a", isEnabled: true));
		harness.ApplyReturns("Bad colour");
		var vm = harness.CreateViewModel();
		vm.Items[0].ConfigurationFields.First().Value = "edited";
		await vm.ApplyCommand.ExecuteAsync(null);

		harness.ApplyReturns();
		await vm.ApplyCommand.ExecuteAsync(null);

		vm.Items[0].HasApplyError.Should().BeFalse();
		vm.Items[0].HasPendingChanges.Should().BeFalse();
	}

	[Fact]
	public async Task Apply_WhenItThrows_ShowsTheMessageAndLeavesTheCardPending()
	{
		var harness = new Harness(Entry("a", isEnabled: true));
		harness.Orchestrator
			.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new IOException("disk full"));
		var vm = harness.CreateViewModel();
		vm.Items[0].ConfigurationFields.First().Value = "edited";

		await vm.ApplyCommand.ExecuteAsync(null);

		vm.Items[0].ApplyError.Should().Contain("SettingsSaveFailed").And.Contain("disk full");
		vm.Items[0].HasPendingChanges.Should().BeTrue();
		vm.Items[0].IsEnabled.Should().BeTrue("Apply does not touch the switch");
	}

	[Fact]
	public async Task EditMadeWhileApplyIsRunning_IsStillPendingAfterwards()
	{
		var harness = new Harness(Entry("a", isEnabled: true, ("Url", "https://one")));
		var finish = new TaskCompletionSource<IReadOnlyList<string>>();
		harness.Orchestrator
			.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
			.Callback((PluginSettingsEntry entry, CancellationToken _) => harness.Applied.Add(entry))
			.Returns(finish.Task);
		var vm = harness.CreateViewModel();
		var card = vm.Items.Single();
		var url = card.ConfigurationFields.Single(f => f.Key == "Url");
		url.Value = "https://two";

		var running = vm.ApplyCommand.ExecuteAsync(null);
		url.Value = "https://three";
		finish.SetResult([]);
		await running;

		harness.Applied.Single().Configuration.Should().Contain("Url", "https://two");
		card.HasPendingChanges.Should().BeTrue("what was typed during the apply was not part of it");
		card.ConfigurationFields.Single(f => f.Key == "Url").Value.Should().Be("https://three");
		vm.ApplyCommand.CanExecute(null).Should().BeTrue();
	}

	#endregion

	#region Toggling

	[Fact]
	public void TogglingTheSwitchOn_AppliesTheCardAtOnceWithItsCurrentConfiguration()
	{
		var harness = new Harness(Entry("a", isEnabled: false, ("Url", "https://a")));
		var vm = harness.CreateViewModel();
		vm.Items[0].ConfigurationFields.Single(f => f.Key == "Color").Value = "Red";

		vm.Items[0].IsEnabled = true;

		var sent = harness.Applied.Should().ContainSingle().Subject;
		sent.IsEnabled.Should().BeTrue();
		sent.Configuration.Should().Contain("Url", "https://a").And.Contain("Color", "Red");
		vm.Items[0].HasPendingChanges.Should().BeFalse("the edit went along with the toggle");
		vm.ApplyCommand.CanExecute(null).Should().BeFalse();
	}

	[Fact]
	public void TogglingTheSwitchOff_AppliesTheDisabledCard()
	{
		var harness = new Harness(Entry("a", isEnabled: true));
		var vm = harness.CreateViewModel();

		vm.Items[0].IsEnabled = false;

		harness.Applied.Should().ContainSingle().Which.IsEnabled.Should().BeFalse();
		vm.Items[0].HasPendingChanges.Should().BeFalse();
	}

	[Fact]
	public void TogglingTheSwitchOff_StoresOnlyThat_AndTheEditedFieldsWaitForApply()
	{
		var harness = new Harness(Entry("a", isEnabled: true, ("Url", "https://a")));
		var vm = harness.CreateViewModel();
		vm.Items[0].ConfigurationFields.Single(f => f.Key == "Url").Value = "https://edited";

		vm.Items[0].IsEnabled = false;

		var sent = harness.Applied.Should().ContainSingle().Subject;
		sent.IsEnabled.Should().BeFalse();
		sent.Configuration.Should().Contain("Url", "https://a");
		vm.Items[0].ConfigurationFields.Single(f => f.Key == "Url").Value.Should().Be("https://edited");
		vm.Items[0].HasPendingChanges.Should().BeTrue("the edited field is not stored yet");
		vm.ApplyCommand.CanExecute(null).Should().BeTrue();
	}

	[Fact]
	public async Task SwitchTurnedOffWhileTurningOnIsStillApplied_WaitsAndKeepsWhatTurningOnStored()
	{
		var harness = new Harness(Entry("a", isEnabled: false));
		var first = new TaskCompletionSource<IReadOnlyList<string>>();
		var calls = 0;
		harness.Orchestrator
			.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
			.Callback((PluginSettingsEntry entry, CancellationToken _) => harness.Applied.Add(entry))
			.Returns((PluginSettingsEntry _, CancellationToken _) =>
				calls++ == 0 ? first.Task : Task.FromResult<IReadOnlyList<string>>([]));
		var vm = harness.CreateViewModel();
		vm.Items[0].ConfigurationFields.Single(f => f.Key == "Url").Value = "https://typed";

		vm.Items[0].IsEnabled = true;
		vm.Items[0].IsEnabled = false;

		harness.Applied.Should().ContainSingle("the second apply waits for the first");

		first.SetResult([]);
		await vm.WhenAppliedAsync();

		harness.Applied.Should().HaveCount(2);
		harness.Applied[1].IsEnabled.Should().BeFalse();
		harness.Applied[1].Configuration.Should().Contain("Url", "https://typed");
		vm.Items[0].HasPendingChanges.Should().BeFalse();
	}

	[Fact]
	public void TogglingTheSwitchOn_WithValidationErrors_ShowsThemAndTheSwitchGoesBack()
	{
		var harness = new Harness(Entry("a", isEnabled: false));
		harness.ApplyReturns("Field 'Url' is required");
		var vm = harness.CreateViewModel();
		var changed = new List<string?>();
		vm.Items[0].PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		vm.Items[0].IsEnabled = true;

		vm.Items[0].IsEnabled.Should().BeFalse();
		changed.Should().Contain(nameof(PluginViewModel.IsEnabled));
		vm.Items[0].ApplyError.Should().Contain("PluginConfigurationInvalid").And.Contain("Field 'Url' is required");
		vm.Items[0].HasPendingChanges.Should().BeFalse("only the switch was touched and it went back");
		vm.ApplyCommand.CanExecute(null).Should().BeFalse();
		harness.Applied.Should().ContainSingle("putting the switch back is not another apply");
	}

	[Fact]
	public void TogglingTheSwitchOn_WithValidationErrors_KeepsTheEditedFieldsPending()
	{
		var harness = new Harness(Entry("a", isEnabled: false));
		harness.ApplyReturns("Field 'Url' is required");
		var vm = harness.CreateViewModel();
		vm.Items[0].ConfigurationFields.Single(f => f.Key == "Color").Value = "Red";

		vm.Items[0].IsEnabled = true;

		vm.Items[0].IsEnabled.Should().BeFalse();
		vm.Items[0].ConfigurationFields.Single(f => f.Key == "Color").Value.Should().Be("Red");
		vm.Items[0].ApplyError.Should().Contain("Field 'Url' is required");
		vm.Items[0].HasPendingChanges.Should().BeTrue("the typed field is still not applied");
		vm.ApplyCommand.CanExecute(null).Should().BeTrue("Apply can retry once the fields are filled in");
	}

	[Fact]
	public void TogglingTheSwitchOff_WithValidationErrors_TurnsTheSwitchBackOn()
	{
		var harness = new Harness(Entry("a", isEnabled: true));
		harness.ApplyReturns("Field 'Url' is required");
		var vm = harness.CreateViewModel();

		vm.Items[0].IsEnabled = false;

		vm.Items[0].IsEnabled.Should().BeTrue();
		vm.Items[0].HasApplyError.Should().BeTrue();
		harness.Applied.Should().ContainSingle();
	}

	[Fact]
	public void TogglingTheSwitch_WhenItThrows_ShowsTheMessageAndTheSwitchGoesBack()
	{
		var harness = new Harness(Entry("a", isEnabled: false));
		harness.Orchestrator
			.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
			.Callback((PluginSettingsEntry entry, CancellationToken _) => harness.Applied.Add(entry))
			.ThrowsAsync(new IOException("disk full"));
		var vm = harness.CreateViewModel();

		vm.Items[0].IsEnabled = true;

		vm.Items[0].IsEnabled.Should().BeFalse();
		vm.Items[0].ApplyError.Should().Contain("SettingsSaveFailed").And.Contain("disk full");
		vm.Items[0].HasPendingChanges.Should().BeFalse();
		harness.Applied.Should().ContainSingle();
	}

	[Fact]
	public async Task SwitchFlippedAgainWhileTheApplyIsRunning_IsNotRevertedWhenTheApplyIsRefused()
	{
		var harness = new Harness(Entry("a", isEnabled: false));
		var first = new TaskCompletionSource<IReadOnlyList<string>>();
		var calls = 0;
		harness.Orchestrator
			.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
			.Callback((PluginSettingsEntry entry, CancellationToken _) => harness.Applied.Add(entry))
			.Returns((PluginSettingsEntry _, CancellationToken _) =>
				calls++ == 0 ? first.Task : Task.FromResult<IReadOnlyList<string>>([]));
		var vm = harness.CreateViewModel();

		vm.Items[0].IsEnabled = true;
		vm.Items[0].IsEnabled = false;
		first.SetResult(["Field 'Url' is required"]);
		await vm.WhenAppliedAsync();

		vm.Items[0].IsEnabled.Should().BeFalse("the user's latest choice stands");
		harness.Applied.Should().HaveCount(2);
		harness.Applied[0].IsEnabled.Should().BeTrue();
		harness.Applied[1].IsEnabled.Should().BeFalse();
	}

	[Fact]
	public void TogglingAnUnselectedCard_AppliesThatCard()
	{
		var harness = new Harness(Entry("a"), Entry("b"));
		var vm = harness.CreateViewModel();
		vm.SelectedItem = vm.Items[0];

		vm.Items[1].IsEnabled = true;

		harness.Applied.Should().ContainSingle().Which.Plugin.Metadata.Id.Should().Be("b");
	}

	[Fact]
	public void LoadingTheCards_DoesNotApplyAnything()
	{
		var harness = new Harness(Entry("a", isEnabled: true), Entry("b"));

		harness.CreateViewModel();

		harness.Applied.Should().BeEmpty();
	}

	#endregion

	#region WhenAppliedAsync

	[Fact]
	public void WhenAppliedAsync_WhenNothingIsRunning_CompletesImmediately()
	{
		var vm = new Harness(Entry("a")).CreateViewModel();

		vm.WhenAppliedAsync().IsCompleted.Should().BeTrue();
	}

	[Fact]
	public async Task WhenAppliedAsync_WaitsForTheApplyInFlight()
	{
		var harness = new Harness(Entry("a"));
		var finish = new TaskCompletionSource<IReadOnlyList<string>>();
		harness.Orchestrator
			.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
			.Returns(finish.Task);
		var vm = harness.CreateViewModel();
		vm.Items[0].IsEnabled = true;

		var waiting = vm.WhenAppliedAsync();

		waiting.IsCompleted.Should().BeFalse();

		finish.SetResult([]);
		await waiting;

		waiting.IsCompleted.Should().BeTrue();
		vm.WhenAppliedAsync().IsCompleted.Should().BeTrue();
	}

	[Fact]
	public async Task WhenAppliedAsync_AlsoWaitsForAnApplyStartedWhileWaiting()
	{
		var harness = new Harness(Entry("a"), Entry("b"));
		var finishA = new TaskCompletionSource<IReadOnlyList<string>>();
		var finishB = new TaskCompletionSource<IReadOnlyList<string>>();
		harness.Orchestrator
			.Setup(o => o.ApplyPluginAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<CancellationToken>()))
			.Returns((PluginSettingsEntry entry, CancellationToken _) =>
				entry.Plugin.Metadata.Id == "a" ? finishA.Task : finishB.Task);
		var vm = harness.CreateViewModel();
		vm.Items[0].IsEnabled = true;
		var waiting = vm.WhenAppliedAsync();

		vm.Items[1].IsEnabled = true;
		finishA.SetResult([]);

		waiting.IsCompleted.Should().BeFalse("the second apply is still running");

		finishB.SetResult([]);
		await waiting;
	}

	#endregion

	#region Test connection

	/// <summary>
	/// Runs posted callbacks at once, so what the view model reports through <see cref="Progress{T}"/>
	/// arrives before the test goes on.
	/// </summary>
	private sealed class InlineSynchronizationContext : SynchronizationContext
	{
		public override void Post(SendOrPostCallback d, object? state) => d(state);
	}

	private static async Task InlineContext(Func<Task> body)
	{
		var original = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());
		try
		{
			await body();
		}
		finally
		{
			SynchronizationContext.SetSynchronizationContext(original);
		}
	}

	private static TaskCompletionSource<ConnectionTestResult> TestConnectionWaits(Harness harness, List<IProgress<string>?> progress)
	{
		var result = new TaskCompletionSource<ConnectionTestResult>();
		harness.Orchestrator
			.Setup(o => o.TestConnectionAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.Callback((PluginSettingsEntry _, IProgress<string>? reporter, CancellationToken _) => progress.Add(reporter))
			.Returns(result.Task);
		return result;
	}

	private static PluginSettingsEntry TestableEntry(string id) => Entry(MockPluginFactory.CreateTestablePlugin(id, id).Object);

	[Fact]
	public void TestConnection_IsOfferedOnlyForAPluginThatCanTest()
	{
		var vm = new Harness(TestableEntry("a"), Entry("b")).CreateViewModel();

		vm.SelectedItem = vm.Items[0];
		vm.TestConnectionCommand.CanExecute(null).Should().BeTrue();

		vm.SelectedItem = vm.Items[1];
		vm.TestConnectionCommand.CanExecute(null).Should().BeFalse();
	}

	[Fact]
	public Task TestConnection_ShowsProgressThenSuccess() => InlineContext(async () =>
	{
		var harness = new Harness(TestableEntry("a"));
		var progress = new List<IProgress<string>?>();
		var result = TestConnectionWaits(harness, progress);
		var vm = harness.CreateViewModel();

		var testing = vm.TestConnectionCommand.ExecuteAsync(null);

		vm.TestState.Should().Be(ConnectionTestState.Testing);
		vm.IsTestingConnection.Should().BeTrue();
		vm.HasTestMessage.Should().BeFalse();
		vm.TestConnectionCommand.CanExecute(null).Should().BeFalse("one test runs at a time");

		progress.Single()!.Report("signing in");
		vm.TestMessage.Should().Be("signing in");

		result.SetResult(ConnectionTestResult.Success);
		await testing;

		vm.TestState.Should().Be(ConnectionTestState.Succeeded);
		vm.HasTestSucceeded.Should().BeTrue();
		vm.HasTestFailed.Should().BeFalse();
		vm.IsTestingConnection.Should().BeFalse();
		vm.HasTestMessage.Should().BeFalse("the progress is gone with the test");
	});

	[Fact]
	public async Task TestConnection_Failed_ShowsWhy()
	{
		var harness = new Harness(TestableEntry("a"));
		harness.Orchestrator
			.Setup(o => o.TestConnectionAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(ConnectionTestResult.Failure("401 Unauthorized"));
		var vm = harness.CreateViewModel();

		await vm.TestConnectionCommand.ExecuteAsync(null);

		vm.TestState.Should().Be(ConnectionTestState.Failed);
		vm.HasTestFailed.Should().BeTrue();
		vm.HasTestResult.Should().BeTrue();
		vm.TestMessage.Should().Be("401 Unauthorized");
	}

	[Fact]
	public async Task TestConnection_WhenItThrows_ShowsTheMessageAsAFailure()
	{
		var harness = new Harness(TestableEntry("a"));
		harness.Orchestrator
			.Setup(o => o.TestConnectionAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new HttpRequestException("no route to host"));
		var vm = harness.CreateViewModel();

		await vm.TestConnectionCommand.ExecuteAsync(null);

		vm.HasTestFailed.Should().BeTrue();
		vm.TestMessage.Should().Be("no route to host");
	}

	[Fact]
	public async Task TestResult_IsClearedWhenAnotherPluginIsSelected()
	{
		var harness = new Harness(TestableEntry("a"), TestableEntry("b"));
		harness.Orchestrator
			.Setup(o => o.TestConnectionAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(ConnectionTestResult.Failure("nope"));
		var vm = harness.CreateViewModel();
		await vm.TestConnectionCommand.ExecuteAsync(null);

		vm.SelectedItem = vm.Items[1];

		vm.TestState.Should().Be(ConnectionTestState.None);
		vm.HasTestResult.Should().BeFalse();
		vm.TestMessage.Should().BeNull();
	}

	[Fact]
	public Task TestConnection_AfterAnotherCardIsSelected_ShowsNeitherProgressNorResult() => InlineContext(async () =>
	{
		var harness = new Harness(TestableEntry("a"), TestableEntry("b"));
		var progress = new List<IProgress<string>?>();
		var result = TestConnectionWaits(harness, progress);
		var vm = harness.CreateViewModel();

		var testing = vm.TestConnectionCommand.ExecuteAsync(null);
		vm.SelectedItem = vm.Items[1];
		progress.Single()!.Report("signing in");

		vm.TestMessage.Should().BeNull("the progress belongs to the card no longer shown");

		result.SetResult(ConnectionTestResult.Failure("connected elsewhere"));
		await testing;

		vm.TestState.Should().Be(ConnectionTestState.None, "the result belongs to the card no longer shown");
		vm.TestMessage.Should().BeNull();
	});

	[Fact]
	public Task TestConnection_StillRunning_ShowsAgainWithItsLatestMessage_WhenItsPluginIsSelectedAgain() => InlineContext(async () =>
	{
		var harness = new Harness(TestableEntry("a"), TestableEntry("b"));
		var progress = new List<IProgress<string>?>();
		var result = TestConnectionWaits(harness, progress);
		var vm = harness.CreateViewModel();
		var tested = vm.SelectedItem!;
		var other = vm.Items.Single(item => item != tested);

		var testing = vm.TestConnectionCommand.ExecuteAsync(null);
		progress.Single()!.Report("Open browser and enter code: ABCD");
		vm.SelectedItem = other;
		progress.Single()!.Report("Waiting for the sign-in");

		vm.IsTestingConnection.Should().BeFalse("the test is not of the plugin shown");
		vm.TestMessage.Should().BeNull();

		vm.SelectedItem = tested;

		vm.IsTestingConnection.Should().BeTrue();
		vm.TestMessage.Should().Be("Waiting for the sign-in");

		vm.SelectedItem = other;
		result.SetResult(ConnectionTestResult.Success);
		await testing;
		vm.HasTestResult.Should().BeFalse("the result lands only on the plugin tested");

		vm.SelectedItem = tested;
		vm.TestState.Should().Be(ConnectionTestState.None, "a finished test is not running any more");
	});

	#endregion

	#region Connection details

	private static PluginSettingsEntry EntryWithConnectionDetails(Mock<IPlugin> plugin, params PluginConnectionDetail[] details)
	{
		plugin.As<IConnectionDetailsProvider>().Setup(p => p.GetConnectionDetails(It.IsAny<IReadOnlyDictionary<string, string>>())).Returns(details);
		return Entry(plugin.Object);
	}

	[Fact]
	public async Task CopyingAConnectionDetail_CopiesTheValue_AndConfirmsItOnThatRowForTwoSeconds()
	{
		var harness = new Harness(EntryWithConnectionDetails(MockPluginFactory.CreatePlugin("mcp", "MCP"),
			new PluginConnectionDetail("URL", "http://localhost:5000"),
			new PluginConnectionDetail("Authorization", "Bearer secret", IsSecret: true)));
		var vm = harness.CreateViewModel();
		var rows = vm.Items[0].ConnectionDetailRows;

		var copying = vm.CopyConnectionDetailCommand.ExecuteAsync(rows[1]);

		harness.Clipboard.Verify(c => c.SetTextAsync("Bearer secret"), Times.Once);
		rows[1].Copy.IsCopied.Should().BeTrue();
		rows[0].Copy.IsIdle.Should().BeTrue("only the row that was copied says so");

		harness.Time.Advance(ClipboardCopy.FeedbackDuration);
		await copying;
		rows[1].Copy.IsIdle.Should().BeTrue();
	}

	[Fact]
	public async Task CopyingAConnectionDetail_WhenTheClipboardFails_SaysSo()
	{
		var harness = new Harness(EntryWithConnectionDetails(MockPluginFactory.CreatePlugin("mcp", "MCP"),
			new PluginConnectionDetail("URL", "http://localhost:5000")));
		harness.Clipboard.Setup(c => c.SetTextAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("busy"));
		var vm = harness.CreateViewModel();
		var row = vm.Items[0].ConnectionDetailRows.Single();

		var copying = vm.CopyConnectionDetailCommand.ExecuteAsync(row);

		row.Copy.IsFailed.Should().BeTrue();
		row.Copy.IsCopied.Should().BeFalse();

		harness.Time.Advance(ClipboardCopy.FeedbackDuration);
		await copying;
		row.Copy.IsIdle.Should().BeTrue();
	}

	#endregion
}
