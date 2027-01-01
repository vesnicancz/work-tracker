using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using WorkTracker.Application.Plugins;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Tests.Common.Helpers;

namespace WorkTracker.Avalonia.Tests.Orchestrators;

public class WorkSuggestionOrchestratorTests
{
	private readonly Mock<IPluginManager> _mockPluginManager;
	private readonly ApplicationSettings _settings = new();
	private readonly WorkSuggestionOrchestrator _orchestrator;

	public WorkSuggestionOrchestratorTests()
	{
		_mockPluginManager = new Mock<IPluginManager>();
		_orchestrator = new WorkSuggestionOrchestrator(
			_mockPluginManager.Object,
			Mock.Of<ISettingsService>(s => s.Settings == _settings),
			new Mock<ILogger<WorkSuggestionOrchestrator>>().Object);
	}

	#region HasSuggestionPlugins

	[Fact]
	public void HasSuggestionPlugins_NoPlugins_ReturnsFalse()
	{
		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins)
			.Returns(Enumerable.Empty<IWorkSuggestionPlugin>());

		_orchestrator.HasSuggestionPlugins.Should().BeFalse();
	}

	[Fact]
	public void HasSuggestionPlugins_WithPlugins_ReturnsTrue()
	{
		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins)
			.Returns([MockPluginFactory.CreateSuggestionPlugin("test", "Test").Object]);

		_orchestrator.HasSuggestionPlugins.Should().BeTrue();
	}

	#endregion

	#region GetGroupedSuggestionsAsync

	[Fact]
	public async Task GetGroupedSuggestionsAsync_NoPlugins_ReturnsEmpty()
	{
		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins)
			.Returns(Enumerable.Empty<IWorkSuggestionPlugin>());

		var result = await _orchestrator.GetGroupedSuggestionsAsync(DateTime.Today, CancellationToken.None);

		result.Should().BeEmpty();
	}

	[Fact]
	public async Task GetGroupedSuggestionsAsync_PluginReturnsItems_GroupHasItems()
	{
		var plugin = MockPluginFactory.CreateSuggestionPlugin("jira", "Jira");
		plugin.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<IReadOnlyList<WorkSuggestion>>.Success(new List<WorkSuggestion>
			{
				new() { Title = "Fix bug", TicketId = "PROJ-1", Source = "Jira", SourceId = "PROJ-1" },
				new() { Title = "Add feature", TicketId = "PROJ-2", Source = "Jira", SourceId = "PROJ-2" }
			}));
		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins).Returns([plugin.Object]);

		var result = await _orchestrator.GetGroupedSuggestionsAsync(DateTime.Today, CancellationToken.None);

		result.Should().HaveCount(1);
		result[0].PluginId.Should().Be("jira");
		result[0].Items.Should().HaveCount(2);
		result[0].Error.Should().BeNull();
	}

	[Fact]
	public async Task GetGroupedSuggestionsAsync_PluginReturnsFailure_GroupHasError()
	{
		var plugin = MockPluginFactory.CreateSuggestionPlugin("jira", "Jira");
		plugin.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<IReadOnlyList<WorkSuggestion>>.Failure("API error 401"));
		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins).Returns([plugin.Object]);

		var result = await _orchestrator.GetGroupedSuggestionsAsync(DateTime.Today, CancellationToken.None);

		result.Should().HaveCount(1);
		result[0].Items.Should().BeEmpty();
		result[0].Error.Should().Be("API error 401");
	}

	[Fact]
	public async Task GetGroupedSuggestionsAsync_PluginThrows_GroupHasError()
	{
		var plugin = MockPluginFactory.CreateSuggestionPlugin("jira", "Jira");
		plugin.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new HttpRequestException("Network error"));
		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins).Returns([plugin.Object]);

		var result = await _orchestrator.GetGroupedSuggestionsAsync(DateTime.Today, CancellationToken.None);

		result.Should().HaveCount(1);
		result[0].Items.Should().BeEmpty();
		result[0].Error.Should().Be("Failed to load suggestions");
	}

	[Fact]
	public async Task GetGroupedSuggestionsAsync_CallerCancels_Rethrows()
	{
		using var cts = new CancellationTokenSource();
		await cts.CancelAsync();
		var plugin = MockPluginFactory.CreateSuggestionPlugin("jira", "Jira");
		plugin.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new OperationCanceledException(cts.Token));
		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins).Returns([plugin.Object]);

		var act = () => _orchestrator.GetGroupedSuggestionsAsync(DateTime.Today, cts.Token);

		await act.Should().ThrowAsync<OperationCanceledException>();
	}

	[Fact]
	public async Task GetGroupedSuggestionsAsync_OnePluginTimesOut_OthersStillReturnTheirGroups()
	{
		var good = MockPluginFactory.CreateSuggestionPlugin("calendar", "Calendar");
		good.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<IReadOnlyList<WorkSuggestion>>.Success([]));
		var timedOut = MockPluginFactory.CreateSuggestionPlugin("jira", "Jira");
		timedOut.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout"));
		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins).Returns([good.Object, timedOut.Object]);

		var result = await _orchestrator.GetGroupedSuggestionsAsync(DateTime.Today, CancellationToken.None);

		result.Should().HaveCount(2);
		result[0].Error.Should().BeNull();
		result[1].Error.Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task GetGroupedSuggestionsAsync_MultiplePlugins_OneFailsOneSucceeds_BothGroupsReturned()
	{
		var good = MockPluginFactory.CreateSuggestionPlugin("calendar", "Calendar");
		good.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<IReadOnlyList<WorkSuggestion>>.Success(new List<WorkSuggestion>
			{
				new() { Title = "Standup", Source = "Calendar", SourceId = "evt1", StartTime = DateTime.Today.AddHours(9) }
			}));

		var bad = MockPluginFactory.CreateSuggestionPlugin("jira", "Jira");
		bad.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<IReadOnlyList<WorkSuggestion>>.Failure("Auth failed"));

		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins).Returns([good.Object, bad.Object]);

		var result = await _orchestrator.GetGroupedSuggestionsAsync(DateTime.Today, CancellationToken.None);

		result.Should().HaveCount(2);
		result.Single(g => g.PluginId == "calendar").Items.Should().HaveCount(1);
		result.Single(g => g.PluginId == "jira").Error.Should().Be("Auth failed");
	}

	[Fact]
	public async Task GetGroupedSuggestionsAsync_ItemsSortedByStartTimeThenTitle()
	{
		var plugin = MockPluginFactory.CreateSuggestionPlugin("cal", "Calendar");
		plugin.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<IReadOnlyList<WorkSuggestion>>.Success(new List<WorkSuggestion>
			{
				new() { Title = "Lunch", Source = "Cal", SourceId = "3", StartTime = DateTime.Today.AddHours(12) },
				new() { Title = "Standup", Source = "Cal", SourceId = "1", StartTime = DateTime.Today.AddHours(9) },
				new() { Title = "No time B", Source = "Cal", SourceId = "5" },
				new() { Title = "No time A", Source = "Cal", SourceId = "4" },
			}));
		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins).Returns([plugin.Object]);

		var result = await _orchestrator.GetGroupedSuggestionsAsync(DateTime.Today, CancellationToken.None);

		var titles = result[0].Items.Select(i => i.Title).ToList();
		titles.Should().Equal("Standup", "Lunch", "No time A", "No time B");
	}

	#endregion

	#region SearchPluginAsync

	[Fact]
	public async Task SearchPluginAsync_PluginNotFound_ReturnsEmpty()
	{
		_mockPluginManager.Setup(m => m.GetPlugin<IWorkSuggestionPlugin>(It.IsAny<string>()))
			.Returns((IWorkSuggestionPlugin?)null);

		var result = await _orchestrator.SearchPluginAsync("unknown", "test", DateTime.Today, CancellationToken.None);

		result.Should().BeEmpty();
	}

	[Fact]
	public async Task SearchPluginAsync_EmptyQuery_CallsGetSuggestions()
	{
		var plugin = MockPluginFactory.CreateSuggestionPlugin("jira", "Jira");
		plugin.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<IReadOnlyList<WorkSuggestion>>.Success(new List<WorkSuggestion>
			{
				new() { Title = "Default item", Source = "Jira", SourceId = "1" }
			}));
		_mockPluginManager.Setup(m => m.GetPlugin<IWorkSuggestionPlugin>("jira")).Returns(plugin.Object);

		var result = await _orchestrator.SearchPluginAsync("jira", "", DateTime.Today, CancellationToken.None);

		result.Should().HaveCount(1);
		result[0].Title.Should().Be("Default item");
		plugin.Verify(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
		plugin.Verify(p => p.SearchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task SearchPluginAsync_NonEmptyQuery_CallsSearch()
	{
		var plugin = MockPluginFactory.CreateSuggestionPlugin("jira", "Jira");
		plugin.Setup(p => p.SupportsSearch).Returns(true);
		plugin.Setup(p => p.SearchAsync("fix", It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<IReadOnlyList<WorkSuggestion>>.Success(new List<WorkSuggestion>
			{
				new() { Title = "Fix bug", TicketId = "PROJ-1", Source = "Jira", SourceId = "PROJ-1" }
			}));
		_mockPluginManager.Setup(m => m.GetPlugin<IWorkSuggestionPlugin>("jira")).Returns(plugin.Object);

		var result = await _orchestrator.SearchPluginAsync("jira", "fix", DateTime.Today, CancellationToken.None);

		result.Should().HaveCount(1);
		plugin.Verify(p => p.SearchAsync("fix", It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task SearchPluginAsync_PluginThrows_ReturnsEmpty()
	{
		var plugin = MockPluginFactory.CreateSuggestionPlugin("jira", "Jira");
		plugin.Setup(p => p.SupportsSearch).Returns(true);
		plugin.Setup(p => p.SearchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new HttpRequestException("Timeout"));
		_mockPluginManager.Setup(m => m.GetPlugin<IWorkSuggestionPlugin>("jira")).Returns(plugin.Object);

		var result = await _orchestrator.SearchPluginAsync("jira", "test", DateTime.Today, CancellationToken.None);

		result.Should().BeEmpty();
	}

	#endregion

	#region Ticket rules

	[Fact]
	public async Task GetGroupedSuggestionsAsync_SuggestionWithoutTicket_GetsTheTicketOfTheMatchingRule()
	{
		_settings.TicketRules.Add(new TicketRule { Match = TicketRuleMatch.Contains, Text = "Standup", TicketId = "ARCH-42" });
		var start = new DateTime(2026, 12, 14, 9, 0, 0);
		var plugin = MockPluginFactory.CreateSuggestionPlugin("calendar", "Calendar");
		plugin.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<IReadOnlyList<WorkSuggestion>>.Success(new List<WorkSuggestion>
			{
				new()
				{
					Title = "Daily standup", Description = "Room 2", StartTime = start, EndTime = start.AddMinutes(15),
					Source = "Calendar", SourceId = "event-1", SourceUrl = "https://example.invalid/event-1"
				},
				new() { Title = "Lunch", Source = "Calendar", SourceId = "event-2" }
			}));
		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins).Returns([plugin.Object]);

		var result = await _orchestrator.GetGroupedSuggestionsAsync(start.Date, CancellationToken.None);

		result[0].Items.Should().BeEquivalentTo(new List<WorkSuggestion>
		{
			new()
			{
				Title = "Daily standup", TicketId = "ARCH-42", Description = "Room 2", StartTime = start, EndTime = start.AddMinutes(15),
				Source = "Calendar", SourceId = "event-1", SourceUrl = "https://example.invalid/event-1"
			},
			new() { Title = "Lunch", Source = "Calendar", SourceId = "event-2" }
		});
	}

	[Fact]
	public async Task GetGroupedSuggestionsAsync_SuggestionWithATicket_KeepsIt()
	{
		_settings.TicketRules.Add(new TicketRule { Match = TicketRuleMatch.Contains, Text = "Standup", TicketId = "ARCH-42" });
		var plugin = MockPluginFactory.CreateSuggestionPlugin("jira", "Jira");
		plugin.Setup(p => p.GetSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<IReadOnlyList<WorkSuggestion>>.Success(new List<WorkSuggestion>
			{
				new() { Title = "Prepare the standup", TicketId = "PROJ-1", Source = "Jira", SourceId = "PROJ-1" }
			}));
		_mockPluginManager.Setup(m => m.WorkSuggestionPlugins).Returns([plugin.Object]);

		var result = await _orchestrator.GetGroupedSuggestionsAsync(DateTime.Today, CancellationToken.None);

		result[0].Items.Single().TicketId.Should().Be("PROJ-1");
	}

	[Fact]
	public async Task SearchPluginAsync_FoundWithoutTicket_GetsTheTicketOfTheMatchingRule()
	{
		_settings.TicketRules.Add(new TicketRule { Match = TicketRuleMatch.Exact, Text = "New Core status", TicketId = "ARCH-42" });
		var plugin = MockPluginFactory.CreateSuggestionPlugin("calendar", "Calendar");
		plugin.Setup(p => p.SupportsSearch).Returns(true);
		plugin.Setup(p => p.SearchAsync("core", It.IsAny<CancellationToken>()))
			.ReturnsAsync(PluginResult<IReadOnlyList<WorkSuggestion>>.Success(new List<WorkSuggestion>
			{
				new() { Title = "New Core status", Source = "Calendar", SourceId = "event-1" }
			}));
		_mockPluginManager.Setup(m => m.GetPlugin<IWorkSuggestionPlugin>("calendar")).Returns(plugin.Object);

		var result = await _orchestrator.SearchPluginAsync("calendar", "core", DateTime.Today, CancellationToken.None);

		result.Single().TicketId.Should().Be("ARCH-42");
	}

	#endregion
}
