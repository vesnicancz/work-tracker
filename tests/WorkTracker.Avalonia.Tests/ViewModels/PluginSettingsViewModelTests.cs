using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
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
		}

		public PluginSettingsViewModel CreateViewModel()
		{
			return new PluginSettingsViewModel(Orchestrator.Object, Localization.Object, NullLogger.Instance);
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
	public void SwitchFlippedAgainWhileTheApplyIsRunning_IsNotRevertedWhenTheApplyIsRefused()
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

	private static TaskCompletionSource<string> TestConnectionWaits(Harness harness, List<IProgress<string>?> progress)
	{
		var result = new TaskCompletionSource<string>();
		harness.Orchestrator
			.Setup(o => o.TestConnectionAsync(It.IsAny<PluginSettingsEntry>(), It.IsAny<IProgress<string>?>(), It.IsAny<CancellationToken>()))
			.Callback((PluginSettingsEntry _, IProgress<string>? reporter, CancellationToken _) => progress.Add(reporter))
			.Returns(result.Task);
		return result;
	}

	[Fact]
	public Task TestConnection_WhileTheSameCardIsSelected_ShowsProgressAndResult() => InlineContext(async () =>
	{
		var harness = new Harness(Entry("a"), Entry("b"));
		var progress = new List<IProgress<string>?>();
		var result = TestConnectionWaits(harness, progress);
		var vm = harness.CreateViewModel();

		var testing = vm.TestConnectionCommand.ExecuteAsync(null);
		progress.Single()!.Report("signing in");

		vm.TestConnectionResult.Should().Be("signing in");

		result.SetResult("connected");
		await testing;

		vm.TestConnectionResult.Should().Be("connected");
	});

	[Fact]
	public Task TestConnection_AfterAnotherCardIsSelected_ShowsNeitherProgressNorResult() => InlineContext(async () =>
	{
		var harness = new Harness(Entry("a"), Entry("b"));
		var progress = new List<IProgress<string>?>();
		var result = TestConnectionWaits(harness, progress);
		var vm = harness.CreateViewModel();

		var testing = vm.TestConnectionCommand.ExecuteAsync(null);
		vm.SelectedItem = vm.Items[1];
		progress.Single()!.Report("signing in");

		vm.TestConnectionResult.Should().BeNull("the progress belongs to the card no longer shown");

		result.SetResult("connected");
		await testing;

		vm.TestConnectionResult.Should().BeNull("the result belongs to the card no longer shown");
	});

	#endregion
}
