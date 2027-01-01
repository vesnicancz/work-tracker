using System.ComponentModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using WorkTracker.Application.Common;
using WorkTracker.Application.Services;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Domain.Entities;
using WorkTracker.Tests.Common.Builders;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class MainViewModelTests
{
	private static DateTime LocalNow => MainViewModelHarness.LocalNow;

	private static WorkEntryRowViewModel Row(MainViewModelHarness harness, WorkEntry entry) =>
		new(entry, -1, harness.Localization.Object, LocalNow);

	/// <summary>
	/// Makes the localized texts show their key and arguments, such as <c>EntryCountFew:3</c>.
	/// </summary>
	private static void UseFormattedStrings(MainViewModelHarness harness) =>
		harness.Localization
			.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
			.Returns((string key, object[] args) => $"{key}:{string.Join("|", args)}");

	[Fact]
	public Task Constructor_LoadsEntriesForTodayAndComputesTotal() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTimes(9, 10).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(2).WithTimes(10, 12).Build());
		UseFormattedStrings(harness);

		using var vm = harness.CreateViewModel();

		vm.SelectedDate.Should().Be(LocalNow.Date);
		harness.WorkEntryService.Verify(
			s => s.GetWorkEntriesByDateAsync(LocalNow.Date, It.IsAny<CancellationToken>()), Times.Once);
		vm.WorkEntries.Should().HaveCount(2);
		vm.DayTotalDisplay.Should().Be("DurationHoursMinutes:3|0");
	});

	[Fact]
	public Task WorkInput_WithTicket_DetectsTicketAndDescription() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();

		vm.WorkInput = "PROJ-123 Fix the bug";

		vm.DetectedTicketId.Should().Be("PROJ-123");
		vm.DetectedDescription.Should().Be("Fix the bug");
	});

	[Fact]
	public Task WorkInput_WithoutTicket_DetectsDescriptionOnly() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();

		vm.WorkInput = "just some work";

		vm.DetectedTicketId.Should().BeNull();
		vm.DetectedDescription.Should().Be("just some work");
	});

	[Fact]
	public Task StartWorkCommand_CanExecute_RequiresNonEmptyInput() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();

		vm.StartWorkCommand.CanExecute(null).Should().BeFalse();

		vm.WorkInput = "PROJ-1 Something";

		vm.StartWorkCommand.CanExecute(null).Should().BeTrue();
	});

	[Fact]
	public Task StartWork_Success_ClearsInputWithoutAToast() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.WorklogState
			.Setup(s => s.StartTrackingAsync("PROJ-1", "Something", It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(new WorkEntryBuilder().Active().Build()));
		using var vm = harness.CreateViewModel();
		vm.WorkInput = "PROJ-1 Something";

		await vm.StartWorkCommand.ExecuteAsync(null);

		harness.WorklogState.Verify(
			s => s.StartTrackingAsync("PROJ-1", "Something", It.IsAny<CancellationToken>()), Times.Once);
		vm.WorkInput.Should().BeEmpty();
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Never);
	});

	[Fact]
	public Task StartWork_Failure_ShowsErrorAndKeepsInput() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.WorklogState
			.Setup(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Failure<WorkEntry>("overlap detected"));
		using var vm = harness.CreateViewModel();
		vm.WorkInput = "PROJ-1 Something";

		await vm.StartWorkCommand.ExecuteAsync(null);

		harness.Dialogs.Verify(d => d.ShowAlertAsync(It.Is<Alert>(alert =>
			alert.Title == "FailedToStartWork" && alert.Message == "overlap detected" && alert.Kind == AlertKind.Error)), Times.Once);
		vm.WorkInput.Should().Be("PROJ-1 Something");
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Never);
	});

	[Fact]
	public Task StopWork_Success_ShowsNoToast() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.WorklogState.SetupGet(s => s.IsWorking).Returns(true);
		harness.WorklogState
			.Setup(s => s.StopCurrentWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success<WorkEntry?>(null));
		using var vm = harness.CreateViewModel();

		vm.StopWorkCommand.CanExecute(null).Should().BeTrue();
		await vm.StopWorkCommand.ExecuteAsync(null);

		harness.WorklogState.Verify(s => s.StopCurrentWorkAsync(It.IsAny<CancellationToken>()), Times.Once);
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Never);
	});

	[Fact]
	public Task CurrentWorkChanged_RaisesPropertyChangedAndUpdatesCanExecute() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();
		var raised = new List<string?>();
		vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

		vm.StopWorkCommand.CanExecute(null).Should().BeFalse();

		var work = new WorkEntryBuilder().WithTicketId("PROJ-1").Active().Build();
		harness.WorklogState.SetupGet(s => s.IsWorking).Returns(true);
		harness.WorklogState.SetupGet(s => s.CurrentWork).Returns(work);
		harness.WorklogState.Raise(s => s.CurrentWorkChanged += null, harness.WorklogState.Object, work);

		raised.Should().Contain([nameof(MainViewModel.IsWorking), nameof(MainViewModel.CurrentWork), nameof(MainViewModel.ActiveDescriptionDisplay)]);
		vm.StopWorkCommand.CanExecute(null).Should().BeTrue();
		vm.CurrentWork!.TicketId.Should().Be("PROJ-1");
	});

	[Fact]
	public Task ScheduledEndDisplay_DuringScheduledWork_ShowsItsEnd() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		var meeting = new WorkEntryBuilder().WithDescription("Standup").WithTimes(new DateTime(2026, 12, 8, 10, 0, 0), new DateTime(2026, 12, 8, 11, 30, 0)).Build();
		harness.WorklogState.SetupGet(s => s.ScheduledWork).Returns(meeting);
		harness.WorklogState.SetupGet(s => s.CurrentWork).Returns(meeting);
		harness.Localization
			.Setup(l => l.GetFormattedString("ScheduledWorkUntil", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => $"until {args[0]}");
		using var vm = harness.CreateViewModel();

		vm.ScheduledEndDisplay.Should().Be("until 11:30");
		vm.ActiveDescriptionDisplay.Should().Be("Standup");
	});

	[Fact]
	public Task ScheduledEndDisplay_WhileTracking_IsNull() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.WorklogState.SetupGet(s => s.CurrentWork).Returns(new WorkEntryBuilder().Active().Build());
		using var vm = harness.CreateViewModel();

		vm.ScheduledEndDisplay.Should().BeNull();
	});

	[Fact]
	public Task DeleteWorkEntry_Confirmed_DeletesWithoutAToast() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		var entry = new WorkEntryBuilder().WithId(42).WithTimes(9, 10).Build();
		harness.Dialogs
			.Setup(d => d.ShowAlertAsync(It.Is<Alert>(alert => alert.Kind == AlertKind.Destructive)))
			.ReturnsAsync(true);
		harness.WorklogState
			.Setup(s => s.DeleteWorkEntryAsync(42, It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success());
		using var vm = harness.CreateViewModel();

		await ((IAsyncRelayCommand<WorkEntryRowViewModel>)vm.DeleteWorkEntryCommand).ExecuteAsync(Row(harness, entry));

		harness.WorklogState.Verify(s => s.DeleteWorkEntryAsync(42, It.IsAny<CancellationToken>()), Times.Once);
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Never);
	});

	[Fact]
	public Task DeleteWorkEntry_Declined_DoesNothing() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		var entry = new WorkEntryBuilder().WithId(42).WithTimes(9, 10).Build();
		harness.Dialogs
			.Setup(d => d.ShowAlertAsync(It.Is<Alert>(alert => alert.Kind == AlertKind.Destructive)))
			.ReturnsAsync(false);
		using var vm = harness.CreateViewModel();

		await ((IAsyncRelayCommand<WorkEntryRowViewModel>)vm.DeleteWorkEntryCommand).ExecuteAsync(Row(harness, entry));

		harness.WorklogState.Verify(
			s => s.DeleteWorkEntryAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
	});

	[Fact]
	public Task DayNavigation_ChangesSelectedDateAndRefreshes() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();

		vm.PreviousDayCommand.Execute(null);
		vm.SelectedDate.Should().Be(LocalNow.Date.AddDays(-1));

		vm.GoToTodayCommand.Execute(null);
		vm.SelectedDate.Should().Be(LocalNow.Date);

		vm.NextDayCommand.Execute(null);
		vm.SelectedDate.Should().Be(LocalNow.Date.AddDays(1));

		harness.WorkEntryService.Verify(
			s => s.GetWorkEntriesByDateAsync(LocalNow.Date.AddDays(-1), It.IsAny<CancellationToken>()), Times.Once);
		harness.WorkEntryService.Verify(
			s => s.GetWorkEntriesByDateAsync(LocalNow.Date.AddDays(1), It.IsAny<CancellationToken>()), Times.Once);
	});

	[Fact]
	public Task Refresh_ThatFinishesAfterAnotherDayWasSelected_IsDropped() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		var yesterday = new TaskCompletionSource<IEnumerable<WorkEntry>>();
		harness.WorkEntryService
			.Setup(s => s.GetWorkEntriesByDateAsync(LocalNow.Date.AddDays(-1), It.IsAny<CancellationToken>()))
			.Returns(yesterday.Task);
		using var vm = harness.CreateViewModel();

		vm.PreviousDayCommand.Execute(null);
		vm.GoToTodayCommand.Execute(null);
		yesterday.SetResult([new WorkEntryBuilder().WithId(1).WithTicketId("OLD-1").WithTimes(9, 10).Build()]);

		vm.SelectedDate.Should().Be(LocalNow.Date);
		vm.WorkEntries.Should().BeEmpty();
		vm.Overview.Total.Should().Be(TimeSpan.Zero);
	});

	[Fact]
	public Task OpenSettings_AfterTheDialogCloses_RefreshesTheSuggestionsButton() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();
		var raised = new List<string?>();
		harness.Dialogs
			.Setup(d => d.ShowSettingsDialogAsync())
			.Callback(() => raised.Clear())
			.Returns(Task.CompletedTask)
			.Raises(d => d.SettingsClosed += null, EventArgs.Empty);
		vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

		await ((IAsyncRelayCommand)vm.OpenSettingsCommand).ExecuteAsync(null);

		raised.Should().Contain(nameof(MainViewModel.HasSuggestionPlugins));
	});

	[Fact]
	public Task OpenSettings_WhileTheyAreOpen_CanBeAskedForAgain() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();
		var closed = new TaskCompletionSource();
		harness.Dialogs.Setup(d => d.ShowSettingsDialogAsync()).Returns(closed.Task);

		var open = ((IAsyncRelayCommand)vm.OpenSettingsCommand).ExecuteAsync(null);

		Assert.True(vm.OpenSettingsCommand.CanExecute(null));

		closed.SetResult();
		await open;
	});

	[Fact]
	public Task OpenAbout_ShowsTheAboutPage_AndRefreshesTheSuggestionsButtonAfterwards() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();
		var raised = new List<string?>();
		harness.Dialogs
			.Setup(d => d.ShowAboutAsync())
			.Callback(() => raised.Clear())
			.Returns(Task.CompletedTask)
			.Raises(d => d.SettingsClosed += null, EventArgs.Empty);
		vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

		await ((IAsyncRelayCommand)vm.OpenAboutCommand).ExecuteAsync(null);

		harness.Dialogs.Verify(d => d.ShowAboutAsync(), Times.Once);
		harness.Dialogs.Verify(d => d.ShowSettingsDialogAsync(), Times.Never);
		raised.Should().Contain(nameof(MainViewModel.HasSuggestionPlugins));
	});

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public Task OpenSettings_AfterSuggestionPluginsAreTurnedOnOrOff_RefreshesTheOfferOnTheEmptyDay(bool turnedOn) => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.SuggestionOrchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(!turnedOn);
		using var vm = harness.CreateViewModel();
		harness.Dialogs
			.Setup(d => d.ShowSettingsDialogAsync())
			.Callback(() => harness.SuggestionOrchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(turnedOn))
			.Returns(Task.CompletedTask)
			.Raises(d => d.SettingsClosed += null, EventArgs.Empty);
		bool? offered = null;
		vm.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(MainViewModel.CanSuggestOnEmptyDay))
			{
				offered = vm.CanSuggestOnEmptyDay;
			}
		};

		await ((IAsyncRelayCommand)vm.OpenSettingsCommand).ExecuteAsync(null);

		Assert.Equal(turnedOn, offered);
	});

	[Fact]
	public Task OpenSuggestions_PassesTheDayAndItsProjects_AndOpensThePickedOneAsANewEntry() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTicketId("DEMO-1").WithTimes(9, 11).Build());
		using var vm = harness.CreateViewModel();
		await ((IAsyncRelayCommand)vm.RefreshCommand).ExecuteAsync(null);
		var picked = new WorkSuggestionViewModel
		{
			Title = "Review",
			TicketId = "DEMO-2",
			StartTime = LocalNow.Date.AddHours(14),
			EndTime = LocalNow.Date.AddHours(15),
			Source = "calendar",
			SourceId = "1"
		};
		harness.Dialogs
			.Setup(d => d.ShowSuggestionsAsync(vm.SelectedDate, It.Is<IReadOnlyList<DayOverviewCategory>>(projects => projects.Any(p => p.Project == "DEMO" && p.Index == 0))))
			.ReturnsAsync(picked);

		await ((IAsyncRelayCommand)vm.OpenSuggestionsCommand).ExecuteAsync(null);

		harness.Dialogs.Verify(d => d.ShowNewWorkEntryDialogAsync("DEMO-2", "Review", vm.SelectedDate, picked.StartTime, picked.EndTime));
	});

	[Fact]
	public Task OpenSuggestions_WithAnotherDaySelectedMeanwhile_KeepsTheDayOfTheSuggestions() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();
		var picked = new WorkSuggestionViewModel
		{
			Title = "Review",
			StartTime = LocalNow.Date.AddHours(14),
			EndTime = LocalNow.Date.AddHours(15),
			Source = "calendar",
			SourceId = "1"
		};
		harness.Dialogs
			.Setup(d => d.ShowSuggestionsAsync(LocalNow.Date, It.IsAny<IReadOnlyList<DayOverviewCategory>>()))
			.Callback(() => vm.NextDayCommand.Execute(null))
			.ReturnsAsync(picked);

		await ((IAsyncRelayCommand)vm.OpenSuggestionsCommand).ExecuteAsync(null);

		Assert.Equal(LocalNow.Date.AddDays(1), vm.SelectedDate);
		harness.Dialogs.Verify(d => d.ShowNewWorkEntryDialogAsync(null, "Review", LocalNow.Date, picked.StartTime, picked.EndTime), Times.Once);
	});

	[Fact]
	public Task OpenSuggestions_ClosedWithoutAPick_OpensNothing() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();
		harness.Dialogs
			.Setup(d => d.ShowSuggestionsAsync(It.IsAny<DateTime>(), It.IsAny<IReadOnlyList<DayOverviewCategory>>()))
			.ReturnsAsync((WorkSuggestionViewModel?)null);

		await ((IAsyncRelayCommand)vm.OpenSuggestionsCommand).ExecuteAsync(null);

		harness.Dialogs.Verify(d => d.ShowNewWorkEntryDialogAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>()), Times.Never);
	});

	[Fact]
	public Task StartWorkFromHistory_CreatesNewEntryStartingNow() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		var entry = new WorkEntryBuilder().WithId(7).WithTicketId("PROJ-7").WithDescription("Old work").WithTimes(9, 10).Build();
		harness.EditOrchestrator
			.Setup(o => o.SaveNewAsync("PROJ-7", LocalNow, null, "Old work", It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(true));
		using var vm = harness.CreateViewModel();

		await ((IAsyncRelayCommand<WorkEntryRowViewModel>)vm.StartWorkFromHistoryCommand).ExecuteAsync(Row(harness, entry));

		harness.EditOrchestrator.Verify(
			o => o.SaveNewAsync("PROJ-7", LocalNow, null, "Old work", It.IsAny<CancellationToken>()), Times.Once);
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Never);
	});

	[Theory]
	[InlineData(1, 0, "EntryCountOne:1")]
	[InlineData(2, 0, "EntryCountFew:2")]
	[InlineData(4, 0, "EntryCountFew:4")]
	[InlineData(5, 0, "EntryCountMany:5")]
	[InlineData(3, 1, "EntryCountFew:3 · RunningCount:1")]
	public Task EntriesSummary_ChoosesPluralFormAndCountsRunning(int count, int running, string expected) => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		for (var i = 0; i < count; i++)
		{
			var builder = new WorkEntryBuilder().WithId(i + 1).WithTimes(8 + i, 9 + i);
			harness.Entries.Add(i < running ? builder.Active().Build() : builder.Build());
		}

		using var vm = harness.CreateViewModel();

		vm.EntriesSummary.Should().Be(expected);
	});

	[Fact]
	public Task Overview_SplitsTheDayByProjectAndRanksTheRows() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTicketId("AAA-1").WithTimes(9, 10).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(2).WithTicketId("BBB-1").WithTimes(10, 12).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(3).WithTicketId(null).WithTimes(12, 13).Build());

		using var vm = harness.CreateViewModel();

		vm.OverviewCategories.Should().Equal(
			new DayCategoryItem("BBB", "DurationHoursMinutes:2|0", 0),
			new DayCategoryItem("AAA", "DurationHoursMinutes:1|0", 1),
			new DayCategoryItem("NoTicket", "DurationHoursMinutes:1|0", -1));
		vm.WorkEntries.Select(r => r.ProjectRank).Should().Equal(1, 0, -1);
		vm.DayTotalDisplay.Should().Be("DurationHoursMinutes:4|0");
	});

	[Fact]
	public Task SelectedDateDisplay_IsALongDateWithCapitalLetter() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();
		var raised = new List<string?>();
		vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

		vm.SelectedDateDisplay.Should().Be("Čtvrtek 15. ledna 2026");
		vm.IsSelectedDateToday.Should().BeTrue();

		vm.PreviousDayCommand.Execute(null);

		vm.SelectedDateDisplay.Should().Be("Středa 14. ledna 2026");
		vm.IsSelectedDateToday.Should().BeFalse();
		raised.Should().Contain([nameof(MainViewModel.SelectedDateDisplay), nameof(MainViewModel.IsSelectedDateToday)]);
	});

	[Fact]
	public Task LanguageChange_RefreshesComputedTextsAndRows() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTimes(9, 10).Build());
		using var vm = harness.CreateViewModel();
		var raised = new List<string?>();
		vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
		vm.WorkEntries[0].DurationText.Should().Be("DurationHoursMinutes:1|0");

		harness.Localization
			.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>()))
			.Returns((string key, object[] args) => $"other {key}:{string.Join("|", args)}");
		harness.Localization.Raise(l => l.PropertyChanged += null, harness.Localization.Object, new PropertyChangedEventArgs(string.Empty));

		vm.WorkEntries[0].DurationText.Should().Be("other DurationHoursMinutes:1|0");
		raised.Should().Contain(string.Empty);
	});

	[Fact]
	public Task CurrentWork_ShowsRunningSinceAndElapsedTime() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		using var vm = harness.CreateViewModel();
		vm.ElapsedTime.Should().Be("0:00:00");
		vm.RunningSinceDisplay.Should().BeNull();

		var work = new WorkEntryBuilder().WithStartTime(LocalNow.AddMinutes(-42).AddSeconds(-18)).Active().Build();
		harness.WorklogState.SetupGet(s => s.IsWorking).Returns(true);
		harness.WorklogState.SetupGet(s => s.CurrentWork).Returns(work);
		harness.WorklogState.Raise(s => s.CurrentWorkChanged += null, harness.WorklogState.Object, work);

		vm.ElapsedTime.Should().Be("0:42:18");
		vm.RunningSinceDisplay.Should().Be("RunningSince:11:17");
	});

	[Fact]
	public Task StartFavorite_AsTemplate_OpensTheEntryDialog() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		var favorite = new FavoriteWorkItem { Name = "Standup", TicketId = "PROJ-1", Description = "Daily", ShowAsTemplate = true };
		using var vm = harness.CreateViewModel();

		await ((IAsyncRelayCommand<FavoriteWorkItem>)vm.StartFavoriteCommand).ExecuteAsync(favorite);

		harness.Dialogs.Verify(d => d.ShowNewWorkEntryDialogAsync("PROJ-1", "Daily", null, null, null), Times.Once);
		harness.WorklogState.Verify(
			s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
	});

	[Fact]
	public Task StartFavorite_Direct_StartsTrackingWithoutAToast() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		var favorite = new FavoriteWorkItem { Name = "Standup", TicketId = "PROJ-1", Description = "Daily" };
		harness.WorklogState
			.Setup(s => s.StartTrackingAsync("PROJ-1", "Daily", It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(new WorkEntryBuilder().Active().Build()));
		using var vm = harness.CreateViewModel();

		await ((IAsyncRelayCommand<FavoriteWorkItem>)vm.StartFavoriteCommand).ExecuteAsync(favorite);

		harness.WorklogState.Verify(s => s.StartTrackingAsync("PROJ-1", "Daily", It.IsAny<CancellationToken>()), Times.Once);
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Never);
		harness.Dialogs.Verify(
			d => d.ShowNewWorkEntryDialogAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>()), Times.Never);
	});

	[Fact]
	public Task StartFavorite_Failure_ShowsError() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		var favorite = new FavoriteWorkItem { Name = "Standup", TicketId = "PROJ-1" };
		harness.WorklogState
			.Setup(s => s.StartTrackingAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Failure<WorkEntry>("overlap detected"));
		using var vm = harness.CreateViewModel();

		await ((IAsyncRelayCommand<FavoriteWorkItem>)vm.StartFavoriteCommand).ExecuteAsync(favorite);

		harness.Dialogs.Verify(d => d.ShowAlertAsync(It.Is<Alert>(alert =>
			alert.Title == "FailedToStartWork" && alert.Message == "overlap detected" && alert.Kind == AlertKind.Error)), Times.Once);
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Never);
	});

	[Fact]
	public Task SettingsChanged_RefreshesFavoritesAndPomodoro() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();
		var raised = new List<string?>();
		vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
		var pomodoroRaised = new List<string?>();
		vm.Pomodoro.PropertyChanged += (_, e) => pomodoroRaised.Add(e.PropertyName);
		vm.HasFavorites.Should().BeFalse();

		harness.AppSettings.FavoriteWorkItems.Add(new FavoriteWorkItem { Name = "Standup" });
		harness.Settings.Raise(s => s.SettingsChanged += null, harness.Settings.Object, EventArgs.Empty);

		vm.Favorites.Should().ContainSingle().Which.Name.Should().Be("Standup");
		vm.HasFavorites.Should().BeTrue();
		raised.Should().Contain([nameof(MainViewModel.Favorites), nameof(MainViewModel.HasFavorites)]);
		pomodoroRaised.Should().Contain(nameof(PomodoroViewModel.IsEnabled));
	});

	[Fact]
	public Task Overview_SpansTheStoredTimelineRange_AndFollowsItsChange() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.AppSettings.Timeline = new TimelineRange(6, 15);
		using var vm = harness.CreateViewModel();
		vm.Overview.Hours.Select(h => h.Hour).Should().Equal(Enumerable.Range(6, 10));

		harness.AppSettings.Timeline = new TimelineRange(7, 20);
		harness.Settings.Raise(s => s.SettingsChanged += null, harness.Settings.Object, EventArgs.Empty);

		vm.Overview.Hours.Select(h => h.Hour).Should().Equal(Enumerable.Range(7, 14));
	});

	private static WorkEntry Finished(int id, DateTime start, DateTime end) =>
		new WorkEntryBuilder().WithId(id).WithTicketId("DEMO-1").WithTimes(start, end).Build();

	[Fact]
	public Task Goal_TodayWithRunningWork_ShowsWhatIsLeftAndWhenItIsReached() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		harness.Entries.Add(Finished(1, LocalNow.Date.AddHours(4).AddMinutes(30), LocalNow.Date.AddHours(11).AddMinutes(30)));
		harness.Entries.Add(new WorkEntryBuilder().WithId(2).WithStartTime(LocalNow.AddMinutes(-30).AddSeconds(-18)).Active().Build());

		using var vm = harness.CreateViewModel();

		vm.HasGoal.Should().BeTrue();
		vm.ShowsTodayLabel.Should().BeFalse();
		vm.IsGoalPending.Should().BeTrue();
		vm.IsGoalReached.Should().BeFalse();
		vm.GoalProgress.Should().BeApproximately((7.5 * 3600 + 18) / (8 * 3600.0), 1e-9);
		vm.GoalTargetDisplay.Should().Be("DailyGoalOf:DurationHours:8");
		vm.GoalStatus.Should().Be(new EmphasizedText("DailyGoalRemaining", "DurationMinutes:30", " · DailyGoalEstimate:12:30"));
		vm.GoalMarkerDisplay.Should().Be("DailyGoalMarker:DurationHours:8");
		vm.GoalReachedDisplay.Should().BeNull();
		vm.GoalOvertimeDisplay.Should().BeNull();
	});

	[Fact]
	public Task Goal_TodayReached_ShowsWhenAndTheOvertime() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		harness.Entries.Add(Finished(1, LocalNow.Date.AddHours(3), LocalNow.Date.AddHours(11).AddMinutes(30)));

		using var vm = harness.CreateViewModel();

		vm.IsGoalReached.Should().BeTrue();
		vm.IsGoalPending.Should().BeFalse();
		vm.GoalReachedDisplay.Should().Be("DailyGoalReachedAt:11:00");
		vm.GoalOvertimeDisplay.Should().Be("DailyGoalOvertime:DurationMinutes:30");
		vm.GoalStatus.Should().BeNull();
		vm.GoalMarkerDisplay.Should().Be("DailyGoalMarker:DurationHours:8");
	});

	[Fact]
	public Task Goal_ReachedSecondsBeforeAMinute_ShowsTheMinuteItRoundsTo() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		harness.Entries.Add(Finished(1, LocalNow.Date.AddHours(3).AddSeconds(-10), LocalNow.Date.AddHours(11).AddMinutes(30)));

		using var vm = harness.CreateViewModel();

		vm.GoalReachedDisplay.Should().Be("DailyGoalReachedAt:11:00");
	});

	[Fact]
	public Task Goal_TodayWithAnEntryAheadOfNow_ShowsTheTimeWorkedSoFarAgainstTheTarget() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithStartTime(LocalNow.AddHours(-2)).Active().Build());
		harness.Entries.Add(Finished(2, LocalNow.AddHours(3), LocalNow.AddHours(4)));

		using var vm = harness.CreateViewModel();

		vm.DayTotalDisplay.Should().Be("DurationHoursMinutes:3|0");
		vm.GoalTargetDisplay.Should().Be("DailyGoalWorkedOf:DurationHoursMinutes:2|0|DurationHours:8");
		vm.GoalStatus.Should().Be(new EmphasizedText("DailyGoalRemaining", "DurationHoursMinutes:6|0", " · DailyGoalEstimate:18:00"));
	});

	[Fact]
	public Task Goal_PreviousDayWithWorkStillRunning_ShowsWhatIsLeftWithoutAnEstimate() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		harness.AppSettings.DailyTargetHours = 16;
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithStartTime(LocalNow.Date.AddHours(-2)).Active().Build());
		using var vm = harness.CreateViewModel();

		vm.PreviousDayCommand.Execute(null);

		vm.IsGoalPending.Should().BeTrue();
		vm.GoalStatus.Should().Be(new EmphasizedText("DailyGoalRemaining", "DurationHoursMinutes:2|0", ""));
	});

	[Fact]
	public Task Goal_ReachedExactly_HasNoOvertime() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		harness.Entries.Add(Finished(1, LocalNow.Date.AddHours(2), LocalNow.Date.AddHours(10)));

		using var vm = harness.CreateViewModel();

		vm.GoalReachedDisplay.Should().Be("DailyGoalReachedAt:10:00");
		vm.GoalOvertimeDisplay.Should().BeNull();
	});

	[Fact]
	public Task Goal_TodayWithNothingRunning_ShowsOnlyWhatIsLeft() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		harness.AppSettings.DailyTargetHours = 7.5;
		harness.Entries.Add(Finished(1, LocalNow.Date.AddHours(8), LocalNow.Date.AddHours(11)));

		using var vm = harness.CreateViewModel();

		vm.GoalTargetDisplay.Should().Be("DailyGoalOf:DurationHoursMinutes:7|30");
		vm.GoalStatus.Should().Be(new EmphasizedText("DailyGoalRemaining", "DurationHoursMinutes:4|30", ""));
		vm.GoalMarkerDisplay.Should().BeNull();
	});

	[Fact]
	public Task Goal_PastDayShort_ShowsWhatWasMissing() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		var yesterday = LocalNow.Date.AddDays(-1);
		harness.Entries.Add(Finished(1, yesterday.AddHours(9), yesterday.AddHours(16).AddMinutes(15)));
		using var vm = harness.CreateViewModel();

		vm.PreviousDayCommand.Execute(null);

		vm.IsGoalPending.Should().BeTrue();
		vm.GoalTargetDisplay.Should().Be("DailyGoalOf:DurationHours:8");
		vm.GoalStatus.Should().Be(new EmphasizedText("DailyGoalMissed", "DurationMinutes:45", ""));
		vm.GoalMarkerDisplay.Should().BeNull();
		vm.ShowsTodayLabel.Should().BeFalse();
	});

	[Fact]
	public Task Goal_PastDayReached_ShowsWhenWithoutAnEstimate() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		var yesterday = LocalNow.Date.AddDays(-1);
		harness.Entries.Add(Finished(1, yesterday.AddHours(9), yesterday.AddHours(17).AddMinutes(25)));
		using var vm = harness.CreateViewModel();

		vm.PreviousDayCommand.Execute(null);

		vm.GoalReachedDisplay.Should().Be("DailyGoalReachedAt:17:00");
		vm.GoalOvertimeDisplay.Should().Be("DailyGoalOvertime:DurationMinutes:25");
		vm.GoalStatus.Should().BeNull();
	});

	[Fact]
	public Task Goal_DayStillToCome_IsNotShown() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		var tomorrow = LocalNow.Date.AddDays(1);
		harness.Entries.Add(Finished(1, tomorrow.AddHours(9), tomorrow.AddHours(10)));
		using var vm = harness.CreateViewModel();

		vm.NextDayCommand.Execute(null);

		vm.HasGoal.Should().BeFalse();
		vm.IsGoalPending.Should().BeFalse();
		vm.IsGoalReached.Should().BeFalse();
		vm.GoalTargetDisplay.Should().BeNull();
		vm.GoalStatus.Should().BeNull();
	});

	[Fact]
	public Task Goal_DayWithoutEntries_IsNotShown() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();

		using var vm = harness.CreateViewModel();

		vm.HasGoal.Should().BeFalse();
		vm.GoalTargetDisplay.Should().BeNull();
	});

	[Fact]
	public Task Goal_TurnedOff_IsNotShown_AndComesBackWhenTurnedOn() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		UseFormattedStrings(harness);
		harness.AppSettings.ShowDailyTarget = false;
		harness.Entries.Add(Finished(1, LocalNow.Date.AddHours(3), LocalNow.Date.AddHours(11).AddMinutes(30)));
		using var vm = harness.CreateViewModel();

		vm.HasGoal.Should().BeFalse();
		vm.ShowsTodayLabel.Should().BeTrue();
		vm.GoalReachedDisplay.Should().BeNull();
		vm.GoalMarkerDisplay.Should().BeNull();
		vm.Overview.Segments.Should().NotContain(s => s.IsOvertime);

		harness.AppSettings.ShowDailyTarget = true;
		harness.Settings.Raise(s => s.SettingsChanged += null, harness.Settings.Object, EventArgs.Empty);

		vm.HasGoal.Should().BeTrue();
		vm.GoalReachedDisplay.Should().Be("DailyGoalReachedAt:11:00");
	});

	[Fact]
	public Task Dispose_StopsListeningToSettingsChanges() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		var vm = harness.CreateViewModel();
		vm.Dispose();

		harness.AppSettings.FavoriteWorkItems.Add(new FavoriteWorkItem { Name = "Standup" });
		harness.Settings.Raise(s => s.SettingsChanged += null, harness.Settings.Object, EventArgs.Empty);

		vm.Favorites.Should().BeEmpty();
	});

	[Fact]
	public Task RefreshRecentWorkAsync_ShowsTheWorkFinishedInTheLastDaysAndTodaysTotal() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTicketId("CORE-91").WithDescription("Fix").WithTimes(LocalNow.AddDays(-2).AddHours(-2), LocalNow.AddDays(-2).AddHours(-1)).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(2).WithTicketId("DEMO-151").WithDescription("Prototype").WithTimes(LocalNow.AddHours(-3), LocalNow.AddHours(-1)).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(3).WithTicketId("DEMO-148").WithDescription("Merge request").WithTimes(LocalNow.AddHours(-4), LocalNow.AddHours(-3)).Build());
		UseFormattedStrings(harness);
		using var vm = harness.CreateViewModel();
		harness.WorkEntryService.Invocations.Clear();

		await vm.RefreshRecentWorkAsync();

		harness.WorkEntryService.Verify(
			s => s.GetWorkEntriesByDateRangeAsync(LocalNow.Date.AddDays(-6), LocalNow.Date, It.IsAny<CancellationToken>()), Times.Once);
		vm.RecentWork.Select(row => row.Entry.Id).Should().Equal(2, 3, 1);
		vm.HasRecentWork.Should().BeTrue();
		vm.TodayTotalDisplay.Should().Be("DurationHoursMinutes:3|0");
	});

	[Fact]
	public Task RefreshRecentWorkAsync_ShowsTodayAgainstTheTarget_WhicheverDayIsSelected() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(Finished(1, LocalNow.AddDays(-1).AddHours(-4), LocalNow.AddDays(-1)));
		harness.Entries.Add(Finished(2, LocalNow.AddHours(-3), LocalNow.AddHours(-1)));
		UseFormattedStrings(harness);
		using var vm = harness.CreateViewModel();
		vm.PreviousDayCommand.Execute(null);

		await vm.RefreshRecentWorkAsync();

		vm.TodayOverview.Should().NotBeNull();
		vm.TodayOverview!.Total.Should().Be(TimeSpan.FromHours(2));
		vm.TodayTotalDisplay.Should().Be("DurationHoursMinutes:2|0");
		vm.TodayGoalDisplay.Should().Be("DailyGoalRemaining:DurationHoursMinutes:6|0");
		vm.IsTodayOvertime.Should().BeFalse();
		vm.TodaySummary.Should().Be("Today DurationHoursMinutes:2|0 · DailyGoalRemaining:DurationHoursMinutes:6|0");
	});

	[Fact]
	public Task RefreshRecentWorkAsync_WithWorkRunning_PlacesTheEstimateOfTheTarget() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(Finished(1, LocalNow.AddHours(-4), LocalNow.AddHours(-1)));
		harness.Entries.Add(new WorkEntryBuilder().WithId(2).WithTicketId("DEMO-2").WithStartTime(LocalNow.AddMinutes(-30)).Active().Build());
		using var vm = harness.CreateViewModel();

		await vm.RefreshRecentWorkAsync();

		vm.TodayOverview!.Goal!.IsEstimate.Should().BeTrue();
		vm.TodayOverview.Goal.Position.Should().NotBeNull();
	});

	[Fact]
	public Task RefreshRecentWorkAsync_PastTheTarget_ShowsTheOvertime() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.AppSettings.DailyTargetHours = 2;
		harness.Entries.Add(Finished(1, LocalNow.AddHours(-3), LocalNow.AddHours(-0.5)));
		UseFormattedStrings(harness);
		using var vm = harness.CreateViewModel();

		await vm.RefreshRecentWorkAsync();

		vm.TodayGoalDisplay.Should().Be("DailyGoalOvertime:DurationMinutes:30");
		vm.IsTodayOvertime.Should().BeTrue();
	});

	[Fact]
	public Task RefreshRecentWorkAsync_TodayWithoutEntries_HasNoOverview() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(Finished(1, LocalNow.AddDays(-1).AddHours(-4), LocalNow.AddDays(-1)));
		UseFormattedStrings(harness);
		using var vm = harness.CreateViewModel();

		await vm.RefreshRecentWorkAsync();

		vm.TodayOverview.Should().BeNull();
		vm.TodayGoalDisplay.Should().BeNull();
		vm.TodayTotalDisplay.Should().Be("DurationMinutes:0");
		vm.TodaySummary.Should().Be("Today DurationMinutes:0");
	});

	[Fact]
	public Task SettingsChanged_TurningTheTargetOff_LeavesTodayWithoutIt() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(Finished(1, LocalNow.AddHours(-3), LocalNow.AddHours(-1)));
		using var vm = harness.CreateViewModel();
		await vm.RefreshRecentWorkAsync();

		harness.AppSettings.ShowDailyTarget = false;
		harness.Settings.Raise(s => s.SettingsChanged += null, harness.Settings.Object, EventArgs.Empty);

		vm.TodayOverview!.Goal.Should().BeNull();
		vm.TodayGoalDisplay.Should().BeNull();
	});

	/// <summary>
	/// Like the entries list, the tickets of the two leading projects are colored, here the two
	/// worked on most recently.
	/// </summary>
	[Fact]
	public Task RefreshRecentWorkAsync_RanksTheProjectsByHowRecentlyTheyWereWorkedOn() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTicketId("DEMO-1").WithTimes(LocalNow.AddHours(-2), LocalNow.AddHours(-1)).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(2).WithTicketId("CORE-1").WithTimes(LocalNow.AddHours(-3), LocalNow.AddHours(-2)).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(3).WithTicketId(null).WithDescription("No ticket").WithTimes(LocalNow.AddHours(-4), LocalNow.AddHours(-3)).Build());
		using var vm = harness.CreateViewModel();

		await vm.RefreshRecentWorkAsync();

		vm.RecentWork.Select(row => row.ProjectRank).Should().Equal(0, 1, -1);
	});

	[Fact]
	public Task CurrentWorkChanged_RefreshesTheRecentWorkWithoutTheWorkNowRunning() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTicketId("DEMO-1").WithDescription("Review").WithTimes(LocalNow.AddHours(-2), LocalNow.AddHours(-1)).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(2).WithTicketId("CORE-1").WithDescription("Fix").WithTimes(LocalNow.AddHours(-3), LocalNow.AddHours(-2)).Build());
		using var vm = harness.CreateViewModel();
		var work = new WorkEntryBuilder().WithId(3).WithTicketId("DEMO-1").WithDescription("Review").WithStartTime(LocalNow).Active().Build();
		harness.Entries.Add(work);
		harness.WorklogState.SetupGet(s => s.IsWorking).Returns(true);
		harness.WorklogState.SetupGet(s => s.CurrentWork).Returns(work);

		harness.WorklogState.Raise(s => s.CurrentWorkChanged += null, harness.WorklogState.Object, work);

		vm.RecentWork.Select(row => row.Entry.Id).Should().Equal(2);
	});

	[Fact]
	public Task Constructor_OffersTheWorkFinishedLast() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTicketId("DEMO-1").WithTimes(LocalNow.AddHours(-2), LocalNow.AddHours(-1)).Build());

		using var vm = harness.CreateViewModel();

		Assert.Equal(1, vm.LastWork?.Entry.Id);
	});

	[Fact]
	public Task WorkEntriesModified_StopsOfferingADeletedEntry() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTicketId("DEMO-1").WithTimes(LocalNow.AddHours(-3), LocalNow.AddHours(-2)).Build());
		var deleted = new WorkEntryBuilder().WithId(2).WithTicketId("CORE-1").WithTimes(LocalNow.AddHours(-2), LocalNow.AddHours(-1)).Build();
		harness.Entries.Add(deleted);
		using var vm = harness.CreateViewModel();
		Assert.Equal(2, vm.LastWork?.Entry.Id);

		harness.Entries.Remove(deleted);
		harness.WorklogState.Raise(s => s.WorkEntriesModified += null, EventArgs.Empty);

		Assert.Equal(1, vm.LastWork?.Entry.Id);
	});

	[Fact]
	public Task WorkEntriesModified_RightAfterCurrentWorkChanged_DropsTheEarlierRead() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();
		var earlier = new TaskCompletionSource<IEnumerable<WorkEntry>>();
		var old = new WorkEntryBuilder().WithId(1).WithTicketId("DEMO-1").WithTimes(LocalNow.AddHours(-3), LocalNow.AddHours(-2)).Build();
		var current = new WorkEntryBuilder().WithId(2).WithTicketId("CORE-1").WithTimes(LocalNow.AddHours(-2), LocalNow.AddHours(-1)).Build();
		harness.WorkEntryService
			.SetupSequence(s => s.GetWorkEntriesByDateRangeAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.Returns(earlier.Task)
			.ReturnsAsync([current]);

		harness.WorklogState.Raise(s => s.CurrentWorkChanged += null, harness.WorklogState.Object, null!);
		harness.WorklogState.Raise(s => s.WorkEntriesModified += null, EventArgs.Empty);
		earlier.SetResult([old]);

		Assert.Equal(2, vm.LastWork?.Entry.Id);
	});

	[Fact]
	public Task RefreshRecentWorkAsync_WithNothingFinished_HasNoRecentWork() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		using var vm = harness.CreateViewModel();

		await vm.RefreshRecentWorkAsync();

		vm.RecentWork.Should().BeEmpty();
		vm.HasRecentWork.Should().BeFalse();
		vm.LastWork.Should().BeNull();
		vm.LastWorkDisplay.Should().BeNull();
	});

	[Fact]
	public Task RefreshRecentWorkAsync_OffersTheWorkFinishedLastToContinue() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTicketId("CORE-91").WithTimes(LocalNow.AddHours(-5), LocalNow.AddHours(-4)).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(2).WithTicketId("DEMO-148").WithTimes(LocalNow.AddHours(-3), LocalNow.AddHours(-1)).Build());
		UseFormattedStrings(harness);
		using var vm = harness.CreateViewModel();
		var raised = new List<string?>();
		vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

		await vm.RefreshRecentWorkAsync();

		vm.LastWork!.Entry.Id.Should().Be(2);
		vm.LastWorkDisplay.Should().Be("LastWorkToday:9:00–11:00");
		raised.Should().Contain([nameof(MainViewModel.LastWork), nameof(MainViewModel.LastWorkDisplay)]);
	});

	[Fact]
	public Task Constructor_WithoutEntriesToday_ShowsTheEmptyDay() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.SuggestionOrchestrator.SetupGet(o => o.HasSuggestionPlugins).Returns(true);

		using var vm = harness.CreateViewModel();

		vm.IsDayEmpty.Should().BeTrue();
		vm.EmptyDayTitle.Should().Be("EmptyToday");
		vm.EmptyDayText.Should().Be("EmptyTodayText");
		vm.CanAddOnEmptyDay.Should().BeTrue();
		vm.CanSuggestOnEmptyDay.Should().BeTrue();
		vm.ShowsTodayLabel.Should().BeFalse();
		vm.EntriesSummary.Should().Be("NoEntries");
	});

	[Fact]
	public Task SlowLoad_ShowsTheLoadingStateAfterTheDelay_UntilTheDayIsLoaded() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		var time = new FakeTimeProvider(new DateTimeOffset(LocalNow, TimeSpan.Zero));
		time.SetLocalTimeZone(TimeZoneInfo.Utc);
		harness.Time = time;
		var load = new TaskCompletionSource<IEnumerable<WorkEntry>>();
		harness.WorkEntryService
			.Setup(s => s.GetWorkEntriesByDateAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
			.Returns(load.Task);
		using var vm = harness.CreateViewModel();

		time.Advance(TimeSpan.FromMilliseconds(299));
		vm.IsLoading.Should().BeFalse();

		time.Advance(TimeSpan.FromMilliseconds(1));
		vm.IsLoading.Should().BeTrue();
		vm.ShowsEntries.Should().BeFalse();
		vm.ShowsEmptyDay.Should().BeFalse();
		vm.EntriesSummary.Should().Be("LoadingEntries");

		load.SetResult([]);
		Dispatcher.UIThread.RunJobs();
		vm.IsLoading.Should().BeFalse();
		vm.ShowsEmptyDay.Should().BeTrue();
	});

	[Fact]
	public Task QuickLoad_NeverShowsTheLoadingState() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		var time = new FakeTimeProvider(new DateTimeOffset(LocalNow, TimeSpan.Zero));
		time.SetLocalTimeZone(TimeZoneInfo.Utc);
		harness.Time = time;
		using var vm = harness.CreateViewModel();

		time.Advance(TimeSpan.FromSeconds(1));

		vm.IsLoading.Should().BeFalse();
		vm.ShowsEmptyDay.Should().BeTrue();
	});

	[Fact]
	public Task Constructor_WithoutSuggestionPlugins_OffersNoSuggestionsOnTheEmptyDay() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();

		using var vm = harness.CreateViewModel();

		vm.IsDayEmpty.Should().BeTrue();
		vm.CanSuggestOnEmptyDay.Should().BeFalse();
	});

	[Fact]
	public Task Constructor_WithEntries_ShowsNoEmptyDay() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(new WorkEntryBuilder().WithTicketId("PROJ-1").WithTimes(LocalNow.AddHours(-2), LocalNow.AddHours(-1)).Build());

		using var vm = harness.CreateViewModel();

		vm.IsDayEmpty.Should().BeFalse();
		vm.EmptyDayTitle.Should().BeNull();
		vm.CanAddOnEmptyDay.Should().BeFalse();
	});
}
