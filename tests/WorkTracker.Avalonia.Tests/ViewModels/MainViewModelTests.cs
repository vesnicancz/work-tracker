using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Application.Common;
using WorkTracker.Application.Services;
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

	[Fact]
	public Task Constructor_LoadsEntriesForTodayAndComputesTotal() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTimes(9, 10).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(2).WithTimes(10, 12).Build());

		using var vm = harness.CreateViewModel();

		vm.SelectedDate.Should().Be(LocalNow.Date);
		harness.WorkEntryService.Verify(
			s => s.GetWorkEntriesByDateAsync(LocalNow.Date, It.IsAny<CancellationToken>()), Times.Once);
		vm.WorkEntries.Should().HaveCount(2);
		vm.TotalDayDuration.Should().Be("03:00:00");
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
	public Task StartWork_Success_ClearsInputAndNotifies() => UiThread.Dispatch(async () =>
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
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Once);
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

		harness.Dialogs.Verify(d => d.ShowErrorAsync("overlap detected", It.IsAny<string>()), Times.Once);
		vm.WorkInput.Should().Be("PROJ-1 Something");
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Never);
	});

	[Fact]
	public Task StopWork_Success_Notifies() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		harness.WorklogState.SetupGet(s => s.IsWorking).Returns(true);
		harness.WorklogState
			.Setup(s => s.StopCurrentWorkAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success());
		using var vm = harness.CreateViewModel();

		vm.StopWorkCommand.CanExecute(null).Should().BeTrue();
		await vm.StopWorkCommand.ExecuteAsync(null);

		harness.WorklogState.Verify(s => s.StopCurrentWorkAsync(It.IsAny<CancellationToken>()), Times.Once);
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Once);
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

		raised.Should().Contain([nameof(MainViewModel.IsWorking), nameof(MainViewModel.CurrentWork), nameof(MainViewModel.ActiveTicketDisplay)]);
		vm.StopWorkCommand.CanExecute(null).Should().BeTrue();
		vm.ActiveTicketDisplay.Should().Be("PROJ-1");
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
	public Task DeleteWorkEntry_Confirmed_DeletesAndNotifies() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		var entry = new WorkEntryBuilder().WithId(42).WithTimes(9, 10).Build();
		harness.Dialogs
			.Setup(d => d.ShowConfirmationAsync(It.IsAny<string>(), It.IsAny<string>()))
			.ReturnsAsync(true);
		harness.WorklogState
			.Setup(s => s.DeleteWorkEntryAsync(42, It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success());
		using var vm = harness.CreateViewModel();

		await ((IAsyncRelayCommand<WorkEntry>)vm.DeleteWorkEntryCommand).ExecuteAsync(entry);

		harness.WorklogState.Verify(s => s.DeleteWorkEntryAsync(42, It.IsAny<CancellationToken>()), Times.Once);
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Once);
	});

	[Fact]
	public Task DeleteWorkEntry_Declined_DoesNothing() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		var entry = new WorkEntryBuilder().WithId(42).WithTimes(9, 10).Build();
		harness.Dialogs
			.Setup(d => d.ShowConfirmationAsync(It.IsAny<string>(), It.IsAny<string>()))
			.ReturnsAsync(false);
		using var vm = harness.CreateViewModel();

		await ((IAsyncRelayCommand<WorkEntry>)vm.DeleteWorkEntryCommand).ExecuteAsync(entry);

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
	public Task StartWorkFromHistory_CreatesNewEntryStartingNow() => UiThread.Dispatch(async () =>
	{
		var harness = new MainViewModelHarness();
		var entry = new WorkEntryBuilder().WithId(7).WithTicketId("PROJ-7").WithDescription("Old work").WithTimes(9, 10).Build();
		harness.EditOrchestrator
			.Setup(o => o.SaveNewAsync("PROJ-7", LocalNow, null, "Old work", It.IsAny<CancellationToken>()))
			.ReturnsAsync(Result.Success(true));
		using var vm = harness.CreateViewModel();

		await ((IAsyncRelayCommand<WorkEntry>)vm.StartWorkFromHistoryCommand).ExecuteAsync(entry);

		harness.EditOrchestrator.Verify(
			o => o.SaveNewAsync("PROJ-7", LocalNow, null, "Old work", It.IsAny<CancellationToken>()), Times.Once);
		harness.Notifications.Verify(n => n.ShowSuccess(It.IsAny<string>()), Times.Once);
	});
}
