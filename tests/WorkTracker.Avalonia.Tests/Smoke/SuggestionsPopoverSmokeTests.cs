using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.Tests.ViewModels;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The work suggestions drop down from the light-bulb button of the main window's toolbar, take the
/// focus where typing is expected, follow the arrow keys and close when one is picked.
/// </summary>
public class SuggestionsPopoverSmokeTests
{
	private sealed record Opened(MainWindow Window, MainViewModelHarness Harness, Task Command, Popup Popup, SuggestionsPopover Popover, Button Button,
		Mock<IWorkSuggestionOrchestrator> Orchestrator, DialogService Dialogs);

	private static readonly SuggestionGroup Jira = new()
	{
		PluginId = "jira",
		PluginName = "Jira",
		IconHint = "ticket",
		SupportsSearch = true,
		Items =
		[
			new WorkSuggestion { Title = "Validation", TicketId = "DEMO-142", Source = "jira", SourceId = "1" },
			new WorkSuggestion { Title = "Error states", TicketId = "DEMO-152", Source = "jira", SourceId = "2" },
		],
	};

	private static readonly SuggestionGroup Calendar = new()
	{
		PluginId = "calendar",
		PluginName = "Calendar",
		IconHint = "calendar",
		Items =
		[
			new WorkSuggestion { Title = "Standup", StartTime = new DateTime(2026, 1, 15, 8, 30, 0), EndTime = new DateTime(2026, 1, 15, 9, 0, 0), Source = "calendar", SourceId = "1" },
			new WorkSuggestion { Title = "Review", StartTime = new DateTime(2026, 1, 15, 17, 30, 0), EndTime = new DateTime(2026, 1, 15, 18, 0, 0), Source = "calendar", SourceId = "2" },
		],
	};

	private static readonly SuggestionGroup ManyTickets = new()
	{
		PluginId = "jira",
		PluginName = "Jira",
		SupportsSearch = true,
		Items = Enumerable.Range(1, 12)
			.Select(i => new WorkSuggestion { Title = $"Ticket {i}", TicketId = $"DEMO-{i}", Source = "jira", SourceId = $"{i}" })
			.ToList(),
	};

	private static Opened Open(params SuggestionGroup[] groups) =>
		Open(() => Task.FromResult<IReadOnlyList<SuggestionGroup>>(groups));

	/// <param name="load">Each load of the suggestions.</param>
	/// <param name="size">The size of the window, its default when null.</param>
	private static Opened Open(Func<Task<IReadOnlyList<SuggestionGroup>>> load, Size? size = null)
	{
		var orchestrator = new Mock<IWorkSuggestionOrchestrator>();
		orchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(true);
		orchestrator.Setup(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).Returns(load);

		var harness = new MainViewModelHarness();
		harness.SuggestionOrchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(true);

		var services = new ServiceCollection();
		services.AddSingleton(orchestrator.Object);
		services.AddSingleton(Mock.Of<IWorkSuggestionCache>());
		services.AddSingleton(Mock.Of<ISuggestionsViewState>());
		services.AddSingleton(harness.Localization.Object);
		services.AddSingleton(TimeProvider.System);
		services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
		services.AddTransient<SuggestionsViewModel>();
		// The new entry form, which a dialog from outside opens over the popover
		services.AddSingleton(Mock.Of<IWorkEntryEditOrchestrator>());
		services.AddSingleton(orchestrator.Object);
		services.AddSingleton(Mock.Of<IDialogService>());
		services.AddTransient<WorkEntryEditViewModel>();
		var provider = services.BuildServiceProvider();

		var window = new MainWindow();
		if (size is { } wanted)
		{
			window.Width = wanted.Width;
			window.Height = wanted.Height;
		}
		var accessor = new Mock<IMainWindowAccessor>();
		accessor.SetupGet(a => a.MainWindow).Returns(window);
		var dialogService = new DialogService(provider.GetRequiredService<IServiceScopeFactory>(), accessor.Object, NullLogger<DialogService>.Instance);
		harness.Dialogs
			.Setup(d => d.ShowSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<IReadOnlyList<DayOverviewCategory>>()))
			.Returns((DateTime date, IReadOnlyList<DayOverviewCategory> projects) => dialogService.ShowSuggestionsAsync(date, projects));

		var viewModel = harness.CreateViewModel();
		window.Initialize(viewModel, Mock.Of<ITrayIconService>(), harness.Settings.Object);
		window.Show();
		Dispatcher.UIThread.RunJobs();

		var button = new[] { "SuggestionsButton", "MacSuggestionsButton" }
			.Select(name => window.FindControl<Button>(name)!)
			.Single(b => b.IsEffectivelyVisible);
		var command = ((IAsyncRelayCommand)button.Command!).ExecuteAsync(null);
		Dispatcher.UIThread.RunJobs();

		return new Opened(window, harness, command, window.FindControl<Popup>("SuggestionsPopup")!,
			window.FindControl<SuggestionsPopover>("SuggestionsPopover")!, button, orchestrator, dialogService);
	}

	private static T Find<T>(Opened opened, string name) where T : Control => opened.Popover.FindControl<T>(name)!;

	private static Rect BoundsInWindow(Opened opened, Control control) =>
		new(control.TranslatePoint(default, opened.Window)!.Value, control.Bounds.Size);

	private static IInputElement? Focused(Opened opened) => opened.Window.FocusManager?.GetFocusedElement();

	private static void Press(Opened opened, Key key, PhysicalKey physicalKey)
	{
		opened.Window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
		Dispatcher.UIThread.RunJobs();
	}

	[Fact]
	public Task Button_OpensThePopover_PressedAndWithTheFocusInTheSearch_AndEnterPicksTheSelectedRow() => UiThread.Dispatch(async () =>
	{
		var opened = Open(Jira, Calendar);

		try
		{
			opened.Popup.IsOpen.Should().BeTrue();
			opened.Button.Classes.Should().Contain("open", "the button looks pressed while the suggestions are open");
			opened.Button.IsEnabled.Should().BeTrue();
			opened.Popover.FindControl<ListBox>("SourceTabs")!.IsEffectivelyVisible.Should().BeTrue();
			Focused(opened).Should().BeSameAs(opened.Popover.FindControl<TextBox>("SearchBox"));

			Press(opened, Key.Down, PhysicalKey.ArrowDown);
			Press(opened, Key.Enter, PhysicalKey.Enter);
			await opened.Command;

			opened.Popup.IsOpen.Should().BeFalse();
			opened.Button.Classes.Should().NotContain("open");
			opened.Harness.Dialogs.Verify(d => d.ShowNewWorkEntryDialogAsync("DEMO-152", "Error states", It.IsAny<DateTime?>(), null, null));
		}
		finally
		{
			opened.Window.Close();
		}
	});

	[Fact]
	public Task SourceWithoutSearch_TakesTheFocusInTheRows_AndTheArrowsSwitchTheSource() => UiThread.Dispatch(async () =>
	{
		var opened = Open(Calendar, Jira);
		var viewModel = (SuggestionsViewModel)opened.Popover.DataContext!;

		try
		{
			Focused(opened).Should().BeSameAs(opened.Popover.FindControl<ScrollViewer>("SuggestionList"));
			viewModel.SelectedGroup!.PluginId.Should().Be("calendar");

			Press(opened, Key.Right, PhysicalKey.ArrowRight);

			viewModel.SelectedGroup!.PluginId.Should().Be("jira");
			Focused(opened).Should().BeSameAs(opened.Popover.FindControl<TextBox>("SearchBox"), "a source with a search field takes the focus there");

			Press(opened, Key.Left, PhysicalKey.ArrowLeft);
			Focused(opened).Should().BeSameAs(opened.Popover.FindControl<ScrollViewer>("SuggestionList"), "back on a source without one");

			Press(opened, Key.Escape, PhysicalKey.Escape);
			await opened.Command;

			opened.Popup.IsOpen.Should().BeFalse();
			Focused(opened).Should().BeSameAs(opened.Button, "Esc hands the focus back to the button");
			opened.Harness.Dialogs.Verify(d => d.ShowNewWorkEntryDialogAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>()), Times.Never);
		}
		finally
		{
			opened.Window.Close();
		}
	});

	[Fact]
	public Task ArrowsInTheSearch_MoveTheSelection_AndSwitchTheSourceOnlyWithoutText() => UiThread.Dispatch(async () =>
	{
		var opened = Open(Jira, Calendar);
		var viewModel = (SuggestionsViewModel)opened.Popover.DataContext!;
		var search = Find<TextBox>(opened, "SearchBox");

		try
		{
			Press(opened, Key.Down, PhysicalKey.ArrowDown);
			viewModel.SelectedGroup!.SelectedItem!.TicketId.Should().Be("DEMO-152");

			search.Text = "va";
			Press(opened, Key.Right, PhysicalKey.ArrowRight);
			viewModel.SelectedGroup!.PluginId.Should().Be("jira", "with text in the field the arrows move the caret");

			search.Text = string.Empty;
			Press(opened, Key.Right, PhysicalKey.ArrowRight);
			viewModel.SelectedGroup!.PluginId.Should().Be("calendar");
			Focused(opened).Should().BeSameAs(Find<ScrollViewer>(opened, "SuggestionList"), "the calendar has no search field");
		}
		finally
		{
			opened.Window.Close();
			await opened.Command;
		}
	});

	[Fact]
	public Task TypingOutsideTheSearchField_GoesIntoIt() => UiThread.Dispatch(async () =>
	{
		var opened = Open(Jira);
		var search = Find<TextBox>(opened, "SearchBox");

		try
		{
			Find<ScrollViewer>(opened, "SuggestionList").Focus();
			opened.Window.KeyTextInput(" ");
			Dispatcher.UIThread.RunJobs();
			search.Text.Should().BeNullOrEmpty("a leading space is not a search");

			opened.Window.KeyTextInput("v");
			Dispatcher.UIThread.RunJobs();
			opened.Window.KeyTextInput("a");
			Dispatcher.UIThread.RunJobs();

			search.Text.Should().Be("va");
			search.CaretIndex.Should().Be(2);
			Focused(opened).Should().BeSameAs(search);
		}
		finally
		{
			opened.Window.Close();
			await opened.Command;
		}
	});

	[Fact]
	public Task TypingInASourceWithoutSearch_ChangesNothing() => UiThread.Dispatch(async () =>
	{
		var opened = Open(Calendar, Jira);

		try
		{
			opened.Window.KeyTextInput("v");
			Dispatcher.UIThread.RunJobs();

			Find<TextBox>(opened, "SearchBox").Text.Should().BeNullOrEmpty();
			Focused(opened).Should().BeSameAs(Find<ScrollViewer>(opened, "SuggestionList"));
		}
		finally
		{
			opened.Window.Close();
			await opened.Command;
		}
	});

	[Fact]
	public Task SingleSource_ShowsNoTabs() => UiThread.Dispatch(async () =>
	{
		var opened = Open(Calendar);

		try
		{
			opened.Popover.FindControl<ListBox>("SourceTabs")!.IsVisible.Should().BeFalse();
			opened.Popover.FindControl<ScrollViewer>("SuggestionList")!.IsEffectivelyVisible.Should().BeTrue();
		}
		finally
		{
			opened.Window.Close();
			await opened.Command;
		}
	});

	[Fact]
	public Task ClosingTheWindow_EndsTheOpenSuggestions() => UiThread.Dispatch(async () =>
	{
		var opened = Open(Jira);

		opened.Window.Close();
		Dispatcher.UIThread.RunJobs();

		await opened.Command;
		opened.Popup.IsOpen.Should().BeFalse();
	});

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public Task LoadFinishingAfterTheOpen_PutsTheFocusWhereTypingIsExpected(bool searchable) => UiThread.Dispatch(async () =>
	{
		var pending = new TaskCompletionSource<IReadOnlyList<SuggestionGroup>>();
		var opened = Open(() => pending.Task);

		try
		{
			Focused(opened).Should().BeSameAs(opened.Popover, "nothing has loaded yet");

			pending.SetResult([searchable ? Jira : Calendar]);
			Dispatcher.UIThread.RunJobs();

			Focused(opened).Should().BeSameAs(searchable ? Find<TextBox>(opened, "SearchBox") : Find<ScrollViewer>(opened, "SuggestionList"));
		}
		finally
		{
			opened.Window.Close();
			await opened.Command;
		}
	});

	[Fact]
	public Task LowWindow_KeepsThePopoverBelowTheButton_AndTheRowsInsideTheCard() => UiThread.Dispatch(async () =>
	{
		var opened = Open(() => Task.FromResult<IReadOnlyList<SuggestionGroup>>([ManyTickets, Calendar]), new Size(750, 520));

		try
		{
			Dispatcher.UIThread.RunJobs();
			var button = BoundsInWindow(opened, opened.Button);
			var card = BoundsInWindow(opened, Find<Border>(opened, "Chrome"));
			var rows = BoundsInWindow(opened, Find<ScrollViewer>(opened, "SuggestionList"));

			card.Top.Should().BeGreaterThanOrEqualTo(button.Bottom, "the popover never covers the button");
			card.Bottom.Should().BeLessThanOrEqualTo(opened.Window.Bounds.Height);
			rows.Bottom.Should().BeLessThanOrEqualTo(card.Bottom, "the rows scroll inside the card");
			rows.Height.Should().BeGreaterThan(0);
		}
		finally
		{
			opened.Window.Close();
			await opened.Command;
		}
	});

	/// <summary>
	/// The macOS focus ring lies 3 px around the search field, which is as wide as the card.
	/// </summary>
	[Fact]
	public Task SearchField_LeavesRoomForItsFocusRingInsideEveryClip() => UiThread.Dispatch(async () =>
	{
		var opened = Open(Jira);

		try
		{
			Dispatcher.UIThread.RunJobs();
			var field = Find<TextBox>(opened, "SearchBox").GetVisualParent<Panel>()!;
			var ring = BoundsInWindow(opened, field).Inflate(3);

			field.GetVisualAncestors().OfType<Control>().Where(control => control.ClipToBounds)
				.Should().NotBeEmpty()
				.And.OnlyContain(clip => BoundsInWindow(opened, clip).Contains(ring));
		}
		finally
		{
			opened.Window.Close();
			await opened.Command;
		}
	});

	[Fact]
	public Task DialogOpeningFromOutside_ClosesThePopover_AndThePopoverDoesNotOpenOverIt() => UiThread.Dispatch(async () =>
	{
		var opened = Open(Jira);

		try
		{
			// The global hotkey, the tray or a remote control asks for a new entry
			var dialog = opened.Dialogs.ShowNewWorkEntryDialogAsync();
			Dispatcher.UIThread.RunJobs();
			await opened.Command;

			opened.Popup.IsOpen.Should().BeFalse();
			opened.Window.DialogHost.IsOpen.Should().BeTrue();

			var again = await opened.Dialogs.ShowSuggestionsAsync(DateTime.Today, []);

			again.Should().BeNull();
			opened.Popup.IsOpen.Should().BeFalse();
			opened.Window.DialogHost.Close();
			await dialog;
		}
		finally
		{
			opened.Window.Close();
		}
	});

	[Fact]
	public Task SecondOpen_WhileOpen_LoadsNothing() => UiThread.Dispatch(async () =>
	{
		var opened = Open(Jira);

		try
		{
			var again = await opened.Dialogs.ShowSuggestionsAsync(DateTime.Today, []);

			again.Should().BeNull();
			opened.Popup.IsOpen.Should().BeTrue();
			opened.Orchestrator.Verify(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
		}
		finally
		{
			opened.Window.Close();
			await opened.Command;
		}
	});

	[Fact]
	public Task EnterOnAButton_PressesTheButton_InsteadOfPickingARow() => UiThread.Dispatch(async () =>
	{
		var opened = Open(Jira);

		try
		{
			Find<Button>(opened, "RefreshButton").Focus();
			Press(opened, Key.Enter, PhysicalKey.Enter);

			opened.Popup.IsOpen.Should().BeTrue("Enter refreshed rather than picked");
			opened.Orchestrator.Verify(o => o.GetGroupedSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
		}
		finally
		{
			opened.Window.Close();
			await opened.Command;
		}
	});

	[Fact]
	public Task NothingToPick_HidesTheHint() => UiThread.Dispatch(async () =>
	{
		var empty = new SuggestionGroup { PluginId = "calendar", PluginName = "Calendar", Items = [] };
		var opened = Open(empty);

		try
		{
			opened.Popover.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("popoverFooter"))
				.IsVisible.Should().BeFalse();
		}
		finally
		{
			opened.Window.Close();
			await opened.Command;
		}
	});

	[Fact]
	public Task LongSourceNames_ShareTheWidthOfThePopover_AndTrimTheirNames() => UiThread.Dispatch(async () =>
	{
		SuggestionGroup Source(string id, string name) => new() { PluginId = id, PluginName = name, Items = Calendar.Items };
		var opened = Open(Source("jira", "Jira Suggestions"), Source("calendar", "Office 365 Calendar"), Source("goran", "Goran G3 Worklog Suggestions"));

		try
		{
			Dispatcher.UIThread.RunJobs();
			var bar = BoundsInWindow(opened, Find<ListBox>(opened, "SourceTabs"));
			var tabs = Find<ListBox>(opened, "SourceTabs").GetVisualDescendants().OfType<ListBoxItem>().ToList();

			tabs.Should().HaveCount(3);
			tabs.Should().OnlyContain(tab => BoundsInWindow(opened, tab).Right <= bar.Right + 0.5, "no tab runs past the edge");
			var counts = tabs.Select(tab => tab.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("sourceCount"))).ToList();
			counts.Should().OnlyContain(count => count.Bounds.Width > 0 && BoundsInWindow(opened, count).Right <= bar.Right + 0.5, "the counts stay in sight");
			var longest = tabs[2].GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("sourceName"));
			longest.TextLayout.TextLines.Should().Contain(line => line.HasCollapsed, "the long name is trimmed");
			ToolTip.GetTip(tabs[2]).Should().Be("Goran G3 Worklog Suggestions");
		}
		finally
		{
			opened.Window.Close();
			await opened.Command;
		}
	});
}
