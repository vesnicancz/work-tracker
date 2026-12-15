using FluentAssertions;
using Moq;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class SuggestionGroupViewModelTests
{
	private readonly Mock<IWorkSuggestionOrchestrator> _orchestrator = new();

	[Fact]
	public void Ctor_ViewingToday_MarksFinishedEventsAsPast()
	{
		var now = new DateTime(2026, 4, 22, 14, 30, 0);
		var timeProvider = new FakeTimeProvider(now);
		var group = new SuggestionGroup
		{
			PluginId = "cal",
			PluginName = "Calendar",
			Items =
			[
				CreateEvent(new DateTime(2026, 4, 22, 9, 0, 0), new DateTime(2026, 4, 22, 10, 0, 0)),
				CreateEvent(new DateTime(2026, 4, 22, 14, 0, 0), new DateTime(2026, 4, 22, 15, 0, 0)),
				CreateEvent(new DateTime(2026, 4, 22, 16, 0, 0), new DateTime(2026, 4, 22, 17, 0, 0)),
			],
		};

		var vm = new SuggestionGroupViewModel(_orchestrator.Object, group, now.Date, [], timeProvider);

		vm.Items[0].IsPast.Should().BeTrue("event that already ended");
		vm.Items[1].IsPast.Should().BeFalse("event still in progress");
		vm.Items[2].IsPast.Should().BeFalse("event that hasn't started yet");
	}

	[Fact]
	public void Ctor_ViewingOtherDay_DoesNotMarkItemsAsPast()
	{
		var now = new DateTime(2026, 4, 22, 14, 30, 0);
		var timeProvider = new FakeTimeProvider(now);
		var yesterday = new DateTime(2026, 4, 21);
		var group = new SuggestionGroup
		{
			PluginId = "cal",
			PluginName = "Calendar",
			Items =
			[
				CreateEvent(yesterday.AddHours(9), yesterday.AddHours(10)),
				CreateEvent(yesterday.AddHours(14), yesterday.AddHours(15)),
			],
		};

		var vm = new SuggestionGroupViewModel(_orchestrator.Object, group, yesterday, [], timeProvider);

		vm.Items.Should().OnlyContain(i => !i.IsPast);
	}

	[Fact]
	public void Ctor_EventWithOnlyStartTime_UsesStartTimeAsCutoff()
	{
		var now = new DateTime(2026, 4, 22, 14, 30, 0);
		var timeProvider = new FakeTimeProvider(now);
		var group = new SuggestionGroup
		{
			PluginId = "cal",
			PluginName = "Calendar",
			Items =
			[
				CreateEvent(new DateTime(2026, 4, 22, 10, 0, 0), endTime: null),
				CreateEvent(new DateTime(2026, 4, 22, 18, 0, 0), endTime: null),
			],
		};

		var vm = new SuggestionGroupViewModel(_orchestrator.Object, group, now.Date, [], timeProvider);

		vm.Items[0].IsPast.Should().BeTrue();
		vm.Items[1].IsPast.Should().BeFalse();
	}

	[Fact]
	public void Ctor_SameCachedGroupAfterMidnight_IsNoLongerMarkedAsPast()
	{
		// The 5-min suggestions cache returns the same group across midnight. An item dimmed
		// while the date was "today" must not remain dimmed when it becomes "yesterday".
		var day = new DateTime(2026, 4, 22);
		var group = new SuggestionGroup
		{
			PluginId = "cal",
			PluginName = "Calendar",
			Items = [CreateEvent(day.AddHours(9), day.AddHours(10))],
		};

		var beforeMidnight = new SuggestionGroupViewModel(_orchestrator.Object, group, day, [], new FakeTimeProvider(day.AddHours(23)));
		var afterMidnight = new SuggestionGroupViewModel(_orchestrator.Object, group, day, [], new FakeTimeProvider(day.AddDays(1).AddMinutes(2)));

		beforeMidnight.Items[0].IsPast.Should().BeTrue();
		afterMidnight.Items[0].IsPast.Should().BeFalse();
	}

	[Fact]
	public void Ctor_ItemWithoutTimeSlot_IsNotMarkedAsPast()
	{
		var now = new DateTime(2026, 4, 22, 14, 30, 0);
		var timeProvider = new FakeTimeProvider(now);
		var group = new SuggestionGroup
		{
			PluginId = "jira",
			PluginName = "Jira",
			Items = [CreateTicket("PROJ-1")],
		};

		var vm = new SuggestionGroupViewModel(_orchestrator.Object, group, now.Date, [], timeProvider);

		vm.Items[0].IsPast.Should().BeFalse();
	}

	[Fact]
	public async Task Search_WithAShortQuery_DoesNotAsk()
	{
		var vm = CreateSearchable();

		vm.SearchText = "va";
		await Task.Delay(450, TestContext.Current.CancellationToken);

		_orchestrator.Verify(o => o.SearchPluginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
		vm.Items.Should().ContainSingle("the default suggestions stay");
	}

	[Fact]
	public async Task Search_AfterThePause_ShowsTheResults_SelectingTheFirst()
	{
		_orchestrator.Setup(o => o.SearchPluginAsync("jira", "valid", It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([CreateTicket("PROJ-2"), CreateTicket("PROJ-3")]);
		var vm = CreateSearchable();

		vm.SearchText = "valid";
		vm.Items.Should().ContainSingle("the query waits for the typing to pause");
		await WaitUntil(() => !vm.IsSearching);

		vm.Items.Should().HaveCount(2);

		vm.SelectedItem.Should().BeSameAs(vm.Items[0]);
		vm.HasNoSearchResult.Should().BeFalse();
		vm.Count.Should().Be(1, "the tab counts the suggestions of the source, not the search results");
	}

	[Fact]
	public async Task Search_WithoutAResult_SaysNothingWasFound_NotThatThereAreNoSuggestions()
	{
		_orchestrator.Setup(o => o.SearchPluginAsync("jira", "nothing", It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([]);
		var vm = CreateSearchable();

		vm.SearchText = "nothing";
		await WaitUntil(() => !vm.IsSearching);

		vm.HasNoSearchResult.Should().BeTrue();
		vm.IsEmpty.Should().BeFalse();
		vm.SelectedItem.Should().BeNull();
	}

	[Fact]
	public async Task Dispose_WhileTheSearchWaits_CancelsIt()
	{
		var vm = CreateSearchable();

		vm.SearchText = "valid";
		vm.Dispose();
		await Task.Delay(450, TestContext.Current.CancellationToken);

		_orchestrator.Verify(o => o.SearchPluginAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	private SuggestionGroupViewModel CreateSearchable()
	{
		var group = new SuggestionGroup
		{
			PluginId = "jira",
			PluginName = "Jira",
			SupportsSearch = true,
			Items = [CreateTicket("PROJ-1")],
		};
		return new SuggestionGroupViewModel(_orchestrator.Object, group, new DateTime(2026, 4, 22), [], TimeProvider.System);
	}

	/// <summary>
	/// A search finishes on another thread. Wait for <c>IsSearching</c>, which it clears last, not for
	/// the rows, which change before the rest of the state follows them.
	/// </summary>
	private static async Task WaitUntil(Func<bool> condition)
	{
		var deadline = DateTime.UtcNow.AddSeconds(5);
		while (!condition() && DateTime.UtcNow < deadline)
		{
			await Task.Delay(20, TestContext.Current.CancellationToken);
		}

		condition().Should().BeTrue();
	}

	private static WorkSuggestion CreateEvent(DateTime startTime, DateTime? endTime) => new()
	{
		Title = "Meeting",
		StartTime = startTime,
		EndTime = endTime,
		Source = "calendar",
		SourceId = startTime.ToString("O"),
	};

	private static WorkSuggestion CreateTicket(string ticketId) => new()
	{
		Title = ticketId,
		TicketId = ticketId,
		Source = "jira",
		SourceId = ticketId,
	};

	private sealed class FakeTimeProvider : TimeProvider
	{
		private readonly DateTime _localNow;

		public FakeTimeProvider(DateTime localNow)
		{
			_localNow = localNow;
		}

		public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

		public override DateTimeOffset GetUtcNow() => new(_localNow, TimeSpan.Zero);
	}
}
