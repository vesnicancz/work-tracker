using System.Globalization;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class SuggestionsViewModelTests
{
	private static readonly DateTime Day = new(2026, 4, 17);

	private readonly Mock<IWorkSuggestionOrchestrator> _orchestrator = new();
	private readonly Mock<IWorkSuggestionCache> _cache = new();
	private readonly Mock<ILocalizationService> _localization = new();
	private readonly FakeViewState _viewState = new();

	public SuggestionsViewModelTests()
	{
		_orchestrator.Setup(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([]);
		_localization.SetupGet(l => l.CurrentCulture).Returns(CultureInfo.GetCultureInfo("cs-CZ"));
		_localization.Setup(l => l.GetFormattedString("SuggestionsDate", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => string.Format(CultureInfo.GetCultureInfo("cs-CZ"), "{0:ddd d. M.}", args));
	}

	private SuggestionsViewModel CreateViewModel()
	{
		return new SuggestionsViewModel(_orchestrator.Object, _cache.Object, _viewState, _localization.Object, TimeProvider.System, NullLogger<SuggestionsViewModel>.Instance);
	}

	private void Returns(params SuggestionGroup[] groups)
	{
		_orchestrator.Setup(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(groups);
	}

	[Fact]
	public async Task InitializeAsync_DoesNotInvalidateCache()
	{
		using var vm = CreateViewModel();

		await vm.InitializeAsync(Day, []);

		_cache.Verify(c => c.Invalidate(), Times.Never);
		_orchestrator.Verify(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task RefreshCommand_InvalidatesCacheBeforeReload()
	{
		var sequence = new List<string>();
		_cache.Setup(c => c.Invalidate()).Callback(() => sequence.Add("invalidate"));
		_orchestrator.Setup(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(() =>
			{
				sequence.Add("load");
				return [];
			});

		using var vm = CreateViewModel();
		await vm.InitializeAsync(Day, []);
		sequence.Clear();

		await vm.RefreshCommand.ExecuteAsync(null);

		sequence.Should().Equal("invalidate", "load");
	}

	[Fact]
	public async Task DateDisplay_IsTheShortDayCapitalized()
	{
		using var vm = CreateViewModel();

		await vm.InitializeAsync(new DateTime(2026, 12, 9), []);

		vm.DateDisplay.Should().Be("St 9. 12.");
	}

	#region Loading

	[Fact]
	public async Task FirstLoad_ShowsTheLoadingState_UntilTheSuggestionsArrive()
	{
		var pending = new TaskCompletionSource<IReadOnlyList<SuggestionGroup>>();
		_orchestrator.Setup(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.Returns(pending.Task);
		using var vm = CreateViewModel();

		var loading = vm.InitializeAsync(Day, []);

		vm.IsLoading.Should().BeTrue();
		vm.IsFirstLoad.Should().BeTrue();
		vm.SelectedGroup.Should().BeNull();

		pending.SetResult([CreateGroup("jira", Ticket("PROJ-1"))]);
		await loading;

		vm.IsLoading.Should().BeFalse();
		vm.IsFirstLoad.Should().BeFalse();
		vm.SelectedGroup!.PluginId.Should().Be("jira");
	}

	[Fact]
	public async Task Reload_KeepsTheLoadedSuggestionsInSight()
	{
		Returns(CreateGroup("jira", Ticket("PROJ-1")));
		using var vm = CreateViewModel();
		await vm.InitializeAsync(Day, []);
		var pending = new TaskCompletionSource<IReadOnlyList<SuggestionGroup>>();
		_orchestrator.Setup(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.Returns(pending.Task);

		var refreshing = vm.RefreshCommand.ExecuteAsync(null);

		vm.IsLoading.Should().BeTrue();
		vm.IsFirstLoad.Should().BeFalse("the suggestions loaded before stay until the new ones arrive");
		vm.SelectedGroup!.Items.Should().ContainSingle();

		pending.SetResult([CreateGroup("jira", Ticket("PROJ-2"))]);
		await refreshing;
	}

	[Fact]
	public async Task Dispose_WhileLoading_CancelsAndLeavesTheGroupsAlone()
	{
		CancellationToken token = default;
		var pending = new TaskCompletionSource<IReadOnlyList<SuggestionGroup>>();
		_orchestrator.Setup(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.Returns((DateTime _, CancellationToken t) =>
			{
				token = t;
				return pending.Task;
			});
		var vm = CreateViewModel();
		var loading = vm.InitializeAsync(Day, []);

		vm.Dispose();
		pending.SetResult([CreateGroup("jira", Ticket("PROJ-1"))]);
		var act = () => loading;

		await act.Should().NotThrowAsync();
		token.IsCancellationRequested.Should().BeTrue();
		vm.Groups.Should().BeEmpty("a load that ends after the popover closed has nowhere to show");
	}

	#endregion

	#region States of a source

	[Fact]
	public async Task PluginError_ShowsTheError_AndRetryLoadsAgain()
	{
		Returns(new SuggestionGroup { PluginId = "jira", PluginName = "Jira", Items = [], Error = "Unauthorized" });
		using var vm = CreateViewModel();
		await vm.InitializeAsync(Day, []);

		vm.SelectedGroup!.HasError.Should().BeTrue();
		vm.SelectedGroup.Error.Should().Be("Unauthorized");
		vm.SelectedGroup.IsEmpty.Should().BeFalse("an error is not an empty source");

		Returns(CreateGroup("jira", Ticket("PROJ-1")));
		await vm.RefreshCommand.ExecuteAsync(null);

		vm.SelectedGroup!.HasError.Should().BeFalse();
		vm.SelectedGroup.HasItems.Should().BeTrue();
		_cache.Verify(c => c.Invalidate(), Times.Once);
	}

	[Fact]
	public async Task SourceWithoutSuggestions_IsEmpty()
	{
		Returns(CreateGroup("jira"));
		using var vm = CreateViewModel();

		await vm.InitializeAsync(Day, []);

		vm.SelectedGroup!.IsEmpty.Should().BeTrue();
		vm.SelectedGroup.HasNoSearchResult.Should().BeFalse();
		vm.SelectedGroup.HasItems.Should().BeFalse();
	}

	#endregion

	#region Sources as tabs

	[Fact]
	public async Task SingleSource_HasNoTabsToSwitch()
	{
		Returns(CreateGroup("only", Ticket("PROJ-1")));
		using var vm = CreateViewModel();

		await vm.InitializeAsync(Day, []);

		vm.HasSeveralGroups.Should().BeFalse();
		vm.SelectedGroup!.PluginId.Should().Be("only");
	}

	[Fact]
	public async Task SeveralSources_OpenTheFirstWhenNothingIsRemembered()
	{
		Returns(CreateGroup("first"), CreateGroup("second"));
		using var vm = CreateViewModel();

		await vm.InitializeAsync(Day, []);

		vm.HasSeveralGroups.Should().BeTrue();
		vm.SelectedGroup.Should().BeSameAs(vm.Groups[0]);
		_viewState.LastSelectedPluginId.Should().BeNull("only a source the user picks is remembered");
	}

	[Fact]
	public async Task InitializeAsync_RestoresTheRememberedSource()
	{
		_viewState.LastSelectedPluginId = "second";
		Returns(CreateGroup("first"), CreateGroup("second"));
		using var vm = CreateViewModel();

		await vm.InitializeAsync(Day, []);

		vm.SelectedGroup.Should().BeSameAs(vm.Groups[1]);
	}

	[Fact]
	public async Task InitializeAsync_FallsBackToFirstSource_WhenRememberedPluginNoLongerExists_AndKeepsRememberingIt()
	{
		_viewState.LastSelectedPluginId = "jira";
		Returns(CreateGroup("first"), CreateGroup("second"));
		using var vm = CreateViewModel();

		await vm.InitializeAsync(Day, []);

		vm.SelectedGroup.Should().BeSameAs(vm.Groups[0]);
		_viewState.LastSelectedPluginId.Should().Be("jira", "the source may be back next time");
	}

	[Fact]
	public async Task SelectingASource_RemembersIt()
	{
		Returns(CreateGroup("first"), CreateGroup("second"));
		using var vm = CreateViewModel();
		await vm.InitializeAsync(Day, []);

		vm.SelectedGroup = vm.Groups[1];

		_viewState.LastSelectedPluginId.Should().Be("second");
	}

	[Fact]
	public async Task SelectAdjacentGroup_SwitchesTheSource_AndStopsAtTheEnds()
	{
		Returns(CreateGroup("first"), CreateGroup("second"), CreateGroup("third"));
		using var vm = CreateViewModel();
		await vm.InitializeAsync(Day, []);

		vm.SelectAdjacentGroup(-1);
		vm.SelectedGroup!.PluginId.Should().Be("first");

		vm.SelectAdjacentGroup(1);
		vm.SelectedGroup!.PluginId.Should().Be("second");
		vm.SelectAdjacentGroup(1);
		vm.SelectAdjacentGroup(1);
		vm.SelectedGroup!.PluginId.Should().Be("third");
		_viewState.LastSelectedPluginId.Should().Be("third");
	}

	[Fact]
	public async Task Refresh_KeepsTheOpenSource()
	{
		Returns(CreateGroup("first"), CreateGroup("second"));
		using var vm = CreateViewModel();
		await vm.InitializeAsync(Day, []);
		vm.SelectedGroup = vm.Groups[1];

		await vm.RefreshCommand.ExecuteAsync(null);

		vm.SelectedGroup!.PluginId.Should().Be("second");
	}

	#endregion

	#region Keyboard selection and picking

	[Fact]
	public async Task MoveSelection_WalksTheRowsOfTheOpenSource_AndStopsAtTheEnds()
	{
		Returns(CreateGroup("jira", Ticket("PROJ-1"), Ticket("PROJ-2"), Ticket("PROJ-3")));
		using var vm = CreateViewModel();
		await vm.InitializeAsync(Day, []);
		var items = vm.SelectedGroup!.Items;

		vm.SelectedGroup.SelectedItem.Should().BeSameAs(items[0], "the first row is selected after a load");
		items[0].IsSelected.Should().BeTrue();

		vm.MoveSelection(-1);
		vm.SelectedGroup.SelectedItem.Should().BeSameAs(items[0]);

		vm.MoveSelection(1);
		vm.MoveSelection(1);
		vm.MoveSelection(1);
		vm.SelectedGroup.SelectedItem.Should().BeSameAs(items[2]);
		items.Select(i => i.IsSelected).Should().Equal(false, false, true);
	}

	[Fact]
	public async Task SelectCommand_WithoutParameter_PicksTheSelectedRow()
	{
		Returns(CreateGroup("jira", Ticket("PROJ-1"), Ticket("PROJ-2")));
		using var vm = CreateViewModel();
		await vm.InitializeAsync(Day, []);
		WorkSuggestionViewModel? picked = null;
		vm.SuggestionSelected += s => picked = s;

		vm.MoveSelection(1);
		vm.SelectCommand.Execute(null);

		picked!.TicketId.Should().Be("PROJ-2");
	}

	[Fact]
	public async Task SelectCommand_WithARow_PicksThatRow()
	{
		Returns(CreateGroup("jira", Ticket("PROJ-1"), Ticket("PROJ-2")));
		using var vm = CreateViewModel();
		await vm.InitializeAsync(Day, []);
		WorkSuggestionViewModel? picked = null;
		vm.SuggestionSelected += s => picked = s;

		vm.SelectCommand.Execute(vm.SelectedGroup!.Items[1]);

		picked!.TicketId.Should().Be("PROJ-2");
	}

	[Fact]
	public async Task SelectCommand_WithNothingToPick_RaisesNothing()
	{
		Returns(CreateGroup("jira"));
		using var vm = CreateViewModel();
		await vm.InitializeAsync(Day, []);
		var raised = false;
		vm.SuggestionSelected += _ => raised = true;

		vm.SelectCommand.Execute(null);

		raised.Should().BeFalse();
	}

	#endregion

	[Fact]
	public async Task Tickets_TakeTheRankOfTheirProjectOnTheDay()
	{
		Returns(CreateGroup("jira", Ticket("DEMO-1"), Ticket("CORE-2"), Ticket("WEB-3"), Ticket("NOPREFIX")));
		using var vm = CreateViewModel();

		await vm.InitializeAsync(Day, [new DayOverviewCategory("DEMO", TimeSpan.FromHours(3), 0), new DayOverviewCategory("CORE", TimeSpan.FromHours(1), 1)]);

		vm.SelectedGroup!.Items.Select(i => i.ProjectRank).Should().Equal(0, 1, -1, -1);
		vm.SelectedGroup.Items[0].IsPrimaryProject.Should().BeTrue();
		vm.SelectedGroup.Items[1].IsSecondaryProject.Should().BeTrue();
	}

	[Fact]
	public async Task Refresh_WhileLoading_IsDisabled_AndStartsNoSecondLoad()
	{
		var pending = new TaskCompletionSource<IReadOnlyList<SuggestionGroup>>();
		_orchestrator.Setup(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.Returns(pending.Task);
		using var vm = CreateViewModel();

		var loading = vm.InitializeAsync(Day, []);

		vm.RefreshCommand.CanExecute(null).Should().BeFalse();
		await vm.RefreshCommand.ExecuteAsync(null);
		_orchestrator.Verify(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
		_cache.Verify(c => c.Invalidate(), Times.Never);

		pending.SetResult([CreateGroup("jira", Ticket("PROJ-1"))]);
		await loading;

		vm.IsLoading.Should().BeFalse();
		vm.RefreshCommand.CanExecute(null).Should().BeTrue();
	}

	[Fact]
	public async Task NoSource_SaysThereAreNoSuggestions()
	{
		Returns();
		using var vm = CreateViewModel();

		vm.HasNoSources.Should().BeFalse("nothing has loaded yet");
		await vm.InitializeAsync(Day, []);

		vm.HasNoSources.Should().BeTrue();
		vm.HasLoadError.Should().BeFalse();
	}

	[Fact]
	public async Task LoadFailingAsAWhole_ShowsAnError_AndRetryLoadsAgain()
	{
		_localization.Setup(l => l.GetString("FailedToLoadSuggestions")).Returns("failed");
		_orchestrator.SetupSequence(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("boom"))
			.ReturnsAsync([CreateGroup("jira", Ticket("PROJ-1"))]);
		using var vm = CreateViewModel();

		await vm.InitializeAsync(Day, []);

		vm.LoadError.Should().Be("failed");
		vm.HasNoSources.Should().BeFalse("the error says what happened");
		vm.IsLoading.Should().BeFalse();

		await vm.RefreshCommand.ExecuteAsync(null);

		vm.HasLoadError.Should().BeFalse();
		vm.SelectedGroup!.PluginId.Should().Be("jira");
	}

	[Fact]
	public async Task Enter_WhileSearching_PicksNothing()
	{
		Returns(new SuggestionGroup { PluginId = "jira", PluginName = "Jira", SupportsSearch = true, Items = [Ticket("PROJ-1")] });
		_orchestrator.Setup(o => o.SearchPluginAsync("jira", It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.Returns(new TaskCompletionSource<IReadOnlyList<WorkSuggestion>>().Task);
		using var vm = CreateViewModel();
		await vm.InitializeAsync(Day, []);
		var picked = new List<WorkSuggestionViewModel>();
		vm.SuggestionSelected += picked.Add;

		vm.SelectedGroup!.SearchText = "proj";
		vm.SelectCommand.Execute(null);

		picked.Should().BeEmpty("the rows in sight belong to the previous query");
		vm.SelectedGroup.IsSearching.Should().BeTrue();
	}

	private static SuggestionGroup CreateGroup(string id, params WorkSuggestion[] items) => new()
	{
		PluginId = id,
		PluginName = id,
		Items = items,
	};

	private static WorkSuggestion Ticket(string ticketId) => new()
	{
		Title = ticketId,
		TicketId = ticketId,
		Source = "jira",
		SourceId = ticketId,
	};

	private sealed class FakeViewState : ISuggestionsViewState
	{
		public string? LastSelectedPluginId { get; set; }
	}
}
