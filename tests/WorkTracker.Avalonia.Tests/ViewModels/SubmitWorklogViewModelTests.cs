using System.Globalization;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Application.Common;
using WorkTracker.Application.DTOs;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class SubmitWorklogViewModelTests
{
	private static readonly DateTime LocalNow = SubmitWorklogViewModelHarness.LocalNow;
	private static readonly ProviderInfo TimedOnlyProvider = SubmitWorklogViewModelHarness.TimedOnlyProvider;
	private static readonly ProviderInfo BothModesProvider = SubmitWorklogViewModelHarness.BothModesProvider;

	private static readonly ProviderInfo TicketRequiredProvider = new()
	{
		Id = "tempo",
		Name = "Tempo",
		SupportedModes = WorklogSubmissionMode.Timed | WorklogSubmissionMode.Aggregated,
		RequiredFields = WorklogFields.Ticket
	};

	private static WorklogDto Worklog(string? ticketId = "PROJ-1", int minutes = 60) =>
		new() { TicketId = ticketId, DurationMinutes = minutes };

	private static SubmissionOutcome Delivered(params SubmissionError[] errors) => new(true, "sent", errors);

	private static SubmissionError FailureAt(int index, string message = "Conflict") =>
		new() { ErrorMessage = message, WorklogIndex = index };

	/// <summary>
	/// Answers with the given outcomes one after another and collects what each call was asked to send.
	/// </summary>
	private static List<IReadOnlyList<WorklogDto>> AnswerSubmitWith(SubmitWorklogViewModelHarness harness, params SubmissionOutcome[] outcomes)
	{
		var sent = new List<IReadOnlyList<WorklogDto>>();
		var answers = new Queue<SubmissionOutcome>(outcomes);
		harness.Orchestrator
			.Setup(o => o.SubmitAsync(It.IsAny<IReadOnlyList<WorklogDto>>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.Callback((IReadOnlyList<WorklogDto> worklogs, string _, string _, WorklogSubmissionMode _, CancellationToken _) => sent.Add(worklogs))
			.ReturnsAsync(answers.Dequeue);
		return sent;
	}

	private static async Task<SubmitWorklogViewModel> LoadedViewModelAsync(SubmitWorklogViewModelHarness harness, params WorklogDto[] worklogs)
	{
		harness.Worklogs.AddRange(worklogs);
		var vm = harness.CreateViewModel();
		await vm.InitializeAsync(LocalNow.Date, isWeek: false);
		return vm;
	}

	[Fact]
	public void Constructor_NoRememberedProvider_RestoresGlobalModeAndAProviderThatSupportsIt()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.SettingsModel.LastSubmissionMode = WorklogSubmissionMode.Aggregated;

		using var vm = harness.CreateViewModel();

		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Aggregated);
		vm.IsAggregatedMode.Should().BeTrue();
		vm.SelectedProvider.Should().Be(BothModesProvider, "Tempo cannot do Aggregated");
	}

	[Fact]
	public void Constructor_TimedMode_ListsAllProvidersAndSelectsFirst()
	{
		var harness = new SubmitWorklogViewModelHarness();

		using var vm = harness.CreateViewModel();

		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Timed);
		vm.AvailableProviders.Should().HaveCount(2);
		vm.SelectedProvider.Should().Be(TimedOnlyProvider);
	}

	[Fact]
	public void Constructor_RestoresRememberedProviderAndItsOwnMode()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.SettingsModel.LastSubmissionMode = WorklogSubmissionMode.Timed;
		harness.SettingsModel.LastSubmissionProviderId = "goran";
		harness.SettingsModel.SubmissionModeByProvider["goran"] = WorklogSubmissionMode.Aggregated;

		using var vm = harness.CreateViewModel();

		vm.SelectedProvider.Should().Be(BothModesProvider);
		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Aggregated, "the mode is remembered per provider");
	}

	[Fact]
	public void Constructor_UnknownRememberedProvider_FallsBackToGlobalMode()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.SettingsModel.LastSubmissionMode = WorklogSubmissionMode.Aggregated;
		harness.SettingsModel.LastSubmissionProviderId = "uninstalled-plugin";

		using var vm = harness.CreateViewModel();

		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Aggregated);
		vm.SelectedProvider.Should().Be(BothModesProvider);
	}

	[Fact]
	public void Constructor_RememberedModeNoLongerSupported_FallsBackToASupportedMode()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.SettingsModel.LastSubmissionMode = WorklogSubmissionMode.Aggregated;
		harness.SettingsModel.LastSubmissionProviderId = "tempo";
		harness.SettingsModel.SubmissionModeByProvider["tempo"] = WorklogSubmissionMode.Aggregated;

		using var vm = harness.CreateViewModel();

		vm.SelectedProvider.Should().Be(TimedOnlyProvider);
		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Timed, "Tempo only supports Timed");
	}

	[Fact]
	public void Constructor_DoesNotPersistTheRestoredSelection()
	{
		var harness = new SubmitWorklogViewModelHarness();

		using var vm = harness.CreateViewModel();

		harness.SettingsModel.LastSubmissionProviderId.Should().BeNull();
		harness.Settings.Verify(
			s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public void AvailableProviders_AreNeverFilteredByTheSelectedMode()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = harness.CreateViewModel();
		vm.SelectedProvider = BothModesProvider;

		vm.SelectedMode = WorklogSubmissionMode.Aggregated;

		// Tempo cannot do Aggregated, but it stays listed — the provider is the primary choice and
		// hiding it is what would make switching back to it impossible.
		vm.AvailableProviders.Should().HaveCount(2);
		vm.SelectedProvider.Should().Be(BothModesProvider);
	}

	[Fact]
	public void CanUseMode_FollowsWhatTheSelectedProviderSupports()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = harness.CreateViewModel();

		vm.SelectedProvider.Should().Be(TimedOnlyProvider);
		vm.CanUseTimedMode.Should().BeTrue();
		vm.CanUseAggregatedMode.Should().BeFalse();

		vm.SelectedProvider = BothModesProvider;

		vm.CanUseTimedMode.Should().BeTrue();
		vm.CanUseAggregatedMode.Should().BeTrue();
	}

	[Fact]
	public void ModeChange_UnsupportedByTheSelectedProvider_IsIgnored()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = harness.CreateViewModel();
		vm.SelectedProvider.Should().Be(TimedOnlyProvider);

		// The dialog disables this radio button; a programmatic set must not slip past it either.
		vm.SelectedMode = WorklogSubmissionMode.Aggregated;

		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Timed);
		vm.IsTimedMode.Should().BeTrue();
		harness.Settings.Verify(
			s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public void ModeChange_RemembersTheModeForTheSelectedProvider()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = harness.CreateViewModel();
		vm.SelectedProvider = BothModesProvider;

		vm.SelectedMode = WorklogSubmissionMode.Aggregated;

		harness.SettingsModel.LastSubmissionMode.Should().Be(WorklogSubmissionMode.Aggregated);
		harness.SettingsModel.LastSubmissionProviderId.Should().Be("goran");
		harness.SettingsModel.SubmissionModeByProvider["goran"].Should().Be(WorklogSubmissionMode.Aggregated);
	}

	[Fact]
	public void ProviderChange_RestoresTheModeRememberedForThatProvider()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.SettingsModel.LastSubmissionProviderId = "tempo";
		harness.SettingsModel.SubmissionModeByProvider["goran"] = WorklogSubmissionMode.Aggregated;
		using var vm = harness.CreateViewModel();
		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Timed);

		vm.SelectedProvider = BothModesProvider;

		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Aggregated);
		vm.SelectedProvider.Should().Be(BothModesProvider);
	}

	[Fact]
	public void ProviderChange_ToAProviderThatCannotDoTheCurrentMode_SwitchesTheMode()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.SettingsModel.LastSubmissionProviderId = "goran";
		harness.SettingsModel.SubmissionModeByProvider["goran"] = WorklogSubmissionMode.Aggregated;
		using var vm = harness.CreateViewModel();
		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Aggregated);

		vm.SelectedProvider = TimedOnlyProvider;

		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Timed);
		harness.SettingsModel.SubmissionModeByProvider["goran"].Should()
			.Be(WorklogSubmissionMode.Aggregated, "leaving Goran must not rewrite its mode");
	}

	[Fact]
	public void ProviderChange_WithoutRememberedMode_KeepsCurrentMode()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = harness.CreateViewModel();

		vm.SelectedProvider = BothModesProvider;

		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Timed);
	}

	[Fact]
	public void ProviderChange_PersistsTheProviderAndItsMode()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = harness.CreateViewModel();

		vm.SelectedProvider = BothModesProvider;

		harness.SettingsModel.LastSubmissionProviderId.Should().Be("goran");
		harness.SettingsModel.SubmissionModeByProvider["goran"].Should().Be(WorklogSubmissionMode.Timed);
		harness.Settings.Verify(
			s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public async Task Send_RemembersTheProviderAndModeItWasSentWith()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.SettingsModel.LastSubmissionProviderId = "goran";
		harness.SettingsModel.SubmissionModeByProvider["goran"] = WorklogSubmissionMode.Aggregated;
		AnswerSubmitWith(harness, Delivered());
		using var vm = await LoadedViewModelAsync(harness, Worklog());

		// Nothing in the dialog is touched, so only the submit writes the selection back.
		await vm.SendCommand.ExecuteAsync(null);

		harness.SettingsModel.LastSubmissionProviderId.Should().Be("goran");
		harness.SettingsModel.SubmissionModeByProvider["goran"].Should().Be(WorklogSubmissionMode.Aggregated);
		harness.Settings.Verify(
			s => s.UpdateSettingsAsync(It.IsAny<Action<ApplicationSettings>>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	[Fact]
	public void SwitchingProvidersBackAndForth_KeepsEachProvidersOwnMode()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = harness.CreateViewModel();

		// Goran is set to Aggregated...
		vm.SelectedProvider = BothModesProvider;
		vm.SelectedMode = WorklogSubmissionMode.Aggregated;

		// ...and picking Tempo, which is Timed-only, switches the mode without touching Goran's.
		vm.SelectedProvider = TimedOnlyProvider;
		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Timed);

		// Back to Goran: Aggregated returns.
		vm.SelectedProvider = BothModesProvider;
		vm.SelectedMode.Should().Be(WorklogSubmissionMode.Aggregated);
	}

	[Fact]
	public async Task InitializeAsync_LoadsPreviewAndTotals()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.Worklogs.Add(Worklog(minutes: 60));
		harness.Worklogs.Add(Worklog(minutes: 30));
		using var vm = harness.CreateViewModel();

		await vm.InitializeAsync(LocalNow.Date, isWeek: false);

		vm.PreviewItems.Should().HaveCount(2);
		vm.TotalTimeDisplay.Should().Be("1 h 30 min");
		vm.StatusMessage.Should().Be("2 of 2 selected");
		vm.IsLoading.Should().BeFalse();
	}

	[Fact]
	public async Task CanSend_RequiresSelectedItemAndProvider()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = harness.CreateViewModel();

		await vm.InitializeAsync(LocalNow.Date, isWeek: false);
		vm.SendCommand.CanExecute(null).Should().BeFalse("there are no preview items");

		harness.Worklogs.Add(Worklog());
		await vm.InitializeAsync(LocalNow.Date, isWeek: false);
		vm.SendCommand.CanExecute(null).Should().BeTrue();

		vm.SelectedProvider = null;
		vm.SendCommand.CanExecute(null).Should().BeFalse("no provider is selected");
	}

	[Fact]
	public async Task Send_AllSucceeded_KeepsDialogOpenAndReportsStatus()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.Orchestrator
			.Setup(o => o.SubmitAsync(It.IsAny<IReadOnlyList<WorklogDto>>(), "tempo", "Tempo", WorklogSubmissionMode.Timed, It.IsAny<CancellationToken>()))
			.ReturnsAsync(Delivered());
		using var vm = await LoadedViewModelAsync(harness, Worklog());
		var closed = false;
		vm.CloseAction = () => closed = true;

		await vm.SendCommand.ExecuteAsync(null);

		closed.Should().BeFalse("the dialog is used for several days in a row");
		vm.HasFailedItems.Should().BeFalse();
		vm.StatusMessage.Should().Be("sent");
		vm.IsSending.Should().BeFalse();
	}

	[Fact]
	public async Task Send_AllSucceeded_CannotBeSentAgainUntilSomethingChanges()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, Delivered());
		using var vm = await LoadedViewModelAsync(harness, Worklog(), Worklog());

		await vm.SendCommand.ExecuteAsync(null);

		vm.SendCommand.CanExecute(null).Should().BeFalse("the same worklogs would go out twice");

		vm.PreviewItems[0].IsSelected = false;

		vm.SendCommand.CanExecute(null).Should().BeTrue();
	}

	[Fact]
	public async Task Send_AllSucceeded_CanBeSentToAnotherProvider()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, Delivered());
		using var vm = await LoadedViewModelAsync(harness, Worklog());
		await vm.SendCommand.ExecuteAsync(null);

		vm.SelectedProvider = vm.AvailableProviders.First(provider => provider != vm.SelectedProvider);

		vm.SendCommand.CanExecute(null).Should().BeTrue();
	}

	[Fact]
	public async Task Send_WithFailures_EnablesRetry()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, new SubmissionOutcome(true, "1 failed", [FailureAt(0)]));
		using var vm = await LoadedViewModelAsync(harness, Worklog());
		vm.SubmitLabel.Should().Be("Submit 1 entry");
		vm.SubmitToolTip.Should().BeNull();

		await vm.SendCommand.ExecuteAsync(null);

		vm.SubmitLabel.Should().Be("Resend all", "the button sends the rows that already went through as well");
		vm.SubmitToolTip.Should().Be(harness.Localization["ResubmitAllToolTip"]);
		vm.HasFailedItems.Should().BeTrue();
		vm.StatusMessage.Should().Be("1 failed");
		vm.RetryFailedCommand.CanExecute(null).Should().BeTrue();
	}

	[Fact]
	public async Task ItemDeselection_RecalculatesTotals()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog(minutes: 60), Worklog(minutes: 30));

		vm.PreviewItems[1].IsSelected = false;

		vm.TotalTimeDisplay.Should().Be("1 h 00 min");
	}

	#region Rows of the preview

	[Fact]
	public async Task Preview_WorklogWithoutATicket_ShowsADash()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = await LoadedViewModelAsync(harness, new WorklogDto { TicketId = null, DurationMinutes = 60 });

		var row = vm.PreviewItems.Should().ContainSingle().Subject;
		row.TicketId.Should().BeNull();
		row.TicketIdDisplay.Should().Be("—", "the provider doesn't require a ticket");
	}

	[Fact]
	public async Task Preview_Weekly_LeavesOutADayWithoutWorklogs()
	{
		var monday = new DateTime(2025, 1, 13);
		var tuesday = new DateTime(2025, 1, 14);
		var harness = new SubmitWorklogViewModelHarness();
		harness.Orchestrator
			.Setup(o => o.LoadPreviewAsync(It.IsAny<DateTime>(), true, It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(
			[
				new WorklogSubmissionDto { SubmissionDate = monday, Worklogs = [] },
				new WorklogSubmissionDto { SubmissionDate = tuesday, Worklogs = [Worklog("A-2", 30)] }
			]);
		using var vm = harness.CreateViewModel();

		await vm.InitializeAsync(monday, isWeek: true);

		vm.PreviewItems.Select(i => (i.IsDateHeader, i.Date)).Should().Equal((true, tuesday), (false, tuesday));
	}

	[Fact]
	public async Task Preview_Weekly_PutsADateHeaderBeforeEachDay()
	{
		var monday = new DateTime(2025, 1, 13);
		var tuesday = new DateTime(2025, 1, 14);
		var harness = new SubmitWorklogViewModelHarness();
		harness.Orchestrator
			.Setup(o => o.LoadPreviewAsync(It.IsAny<DateTime>(), true, It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(
			[
				new WorklogSubmissionDto { SubmissionDate = monday, Worklogs = [Worklog("A-1", 60)] },
				new WorklogSubmissionDto { SubmissionDate = tuesday, Worklogs = [Worklog("A-2", 30)] }
			]);
		using var vm = harness.CreateViewModel();

		await vm.InitializeAsync(monday, isWeek: true);

		vm.PreviewItems.Select(i => i.IsDateHeader).Should().Equal(true, false, true, false);
		vm.PreviewItems[0].Date.Should().Be(monday);
		vm.PreviewItems[2].Date.Should().Be(tuesday);
		vm.TotalTimeDisplay.Should().Be("1 h 30 min", "the headers don't count");
	}

	[Fact]
	public async Task Preview_Daily_HasNoDateHeader()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog());

		vm.PreviewItems.Should().ContainSingle().Which.IsDateHeader.Should().BeFalse();
	}

	[Fact]
	public async Task Preview_Aggregated_KeepsTheDurationOverTheTimes()
	{
		var day = LocalNow.Date;
		var harness = new SubmitWorklogViewModelHarness();
		harness.SettingsModel.LastSubmissionProviderId = "goran";
		harness.SettingsModel.SubmissionModeByProvider["goran"] = WorklogSubmissionMode.Aggregated;
		using var vm = await LoadedViewModelAsync(harness, new WorklogDto
		{
			TicketId = "PROJ-1",
			DurationMinutes = 90,
			StartTime = day.AddHours(9),
			EndTime = day.AddHours(9)
		});

		var row = vm.PreviewItems.Should().ContainSingle().Subject;
		row.IsAggregated.Should().BeTrue();
		row.Duration.Should().Be(90 * 60);
	}

	[Fact]
	public async Task Reset_RestoresTheValuesAndTheSelectionAndClearsErrors()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, Delivered(FailureAt(0)));
		using var vm = await LoadedViewModelAsync(harness, Worklog("PROJ-1"));
		await vm.SendCommand.ExecuteAsync(null);
		var row = vm.PreviewItems[0];
		row.TicketId = "CHANGED";
		row.IsSelected = false;

		vm.ResetCommand.Execute(null);

		row.TicketId.Should().Be("PROJ-1");
		row.IsSelected.Should().BeTrue();
		row.HasError.Should().BeFalse();
		row.ErrorMessage.Should().BeNull();
		vm.HasFailedItems.Should().BeFalse();
	}

	[Fact]
	public async Task InvertSelection_TogglesTheRowsAndUpdatesTheTotal()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1", 60), Worklog("A-2", 30));
		vm.PreviewItems[1].IsSelected = false;

		vm.InvertSelectionCommand.Execute(null);

		vm.PreviewItems[0].IsSelected.Should().BeFalse();
		vm.PreviewItems[1].IsSelected.Should().BeTrue();
		vm.TotalTimeDisplay.Should().Be("30 min");
	}

	[Fact]
	public async Task SelectAll_SelectsEveryRowAndUpdatesTheTotal()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1", 60), Worklog("A-2", 30));
		vm.PreviewItems[0].IsSelected = false;
		vm.PreviewItems[1].IsSelected = false;

		vm.SelectAllCommand.Execute(null);

		vm.PreviewItems.Should().OnlyContain(i => i.IsSelected);
		vm.TotalTimeDisplay.Should().Be("1 h 30 min");
	}

	#endregion

	#region Submitting rows

	[Fact]
	public async Task Send_SendsOnlyTheSelectedRowsWithWhatIsInThem()
	{
		var harness = new SubmitWorklogViewModelHarness();
		var sent = AnswerSubmitWith(harness, Delivered());
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1", 60), Worklog("A-2", 30));
		vm.PreviewItems[0].IsSelected = false;
		vm.PreviewItems[1].TicketId = "EDITED";

		await vm.SendCommand.ExecuteAsync(null);

		var worklog = sent.Should().ContainSingle().Subject.Should().ContainSingle().Subject;
		worklog.TicketId.Should().Be("EDITED");
		worklog.DurationMinutes.Should().Be(30);
	}

	[Fact]
	public async Task Send_UncheckedRowBeforeTheFailure_MarksTheRowThatWasSent()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, Delivered(FailureAt(0, "Conflict")));
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1"), Worklog("A-2"));
		vm.PreviewItems[0].IsSelected = false;

		await vm.SendCommand.ExecuteAsync(null);

		vm.PreviewItems[0].HasError.Should().BeFalse();
		vm.PreviewItems[1].HasError.Should().BeTrue();
		vm.PreviewItems[1].ErrorMessage.Should().Be("Conflict");
	}

	[Fact]
	public async Task Send_RowsThatLookAlike_MarksTheOneThatFailed()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, Delivered(FailureAt(1)));
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1"), Worklog("A-1"));

		await vm.SendCommand.ExecuteAsync(null);

		vm.PreviewItems[0].HasError.Should().BeFalse();
		vm.PreviewItems[1].HasError.Should().BeTrue();
	}

	[Fact]
	public async Task Send_AfterAFailure_ClearsTheErrorsOfEveryRow()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, Delivered(FailureAt(0)), Delivered());
		using var vm = await LoadedViewModelAsync(harness, Worklog());
		await vm.SendCommand.ExecuteAsync(null);

		await vm.SendCommand.ExecuteAsync(null);

		vm.PreviewItems[0].HasError.Should().BeFalse();
		vm.PreviewItems[0].ErrorMessage.Should().BeNull();
		vm.HasFailedItems.Should().BeFalse();
	}

	[Fact]
	public async Task Send_ProviderGaveNoAnswer_KeepsWhatWasKnownAboutTheRows()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, Delivered(FailureAt(0)), new SubmissionOutcome(false, "Network error", []));
		using var vm = await LoadedViewModelAsync(harness, Worklog());
		await vm.SendCommand.ExecuteAsync(null);

		await vm.SendCommand.ExecuteAsync(null);

		vm.PreviewItems[0].HasError.Should().BeTrue();
		vm.HasFailedItems.Should().BeTrue();
		vm.StatusMessage.Should().Be("Network error");
	}

	[Fact]
	public async Task Send_ErrorWithoutAPosition_MarksNoRow()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, new SubmissionOutcome(true, "partial", [new SubmissionError { ErrorMessage = "Conflict" }]));
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1"), Worklog("A-2"));

		await vm.SendCommand.ExecuteAsync(null);

		vm.PreviewItems.Should().OnlyContain(i => !i.HasError);
		vm.HasFailedItems.Should().BeFalse();
		vm.StatusMessage.Should().Be("partial");
	}

	[Fact]
	public async Task Retry_SendsOnlyTheSelectedFailedRows()
	{
		var harness = new SubmitWorklogViewModelHarness();
		var sent = AnswerSubmitWith(harness, Delivered(FailureAt(1), FailureAt(2)), Delivered());
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1"), Worklog("A-2"), Worklog("A-3"));
		await vm.SendCommand.ExecuteAsync(null);
		vm.PreviewItems[2].IsSelected = false;

		await vm.RetryFailedCommand.ExecuteAsync(null);

		sent[1].Select(w => w.TicketId).Should().Equal("A-2");
	}

	[Fact]
	public async Task Retry_KeepsTheErrorOfARowItDidNotSend()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, Delivered(FailureAt(0), FailureAt(1)), Delivered());
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1"), Worklog("A-2"));
		await vm.SendCommand.ExecuteAsync(null);
		vm.PreviewItems[1].IsSelected = false;

		await vm.RetryFailedCommand.ExecuteAsync(null);

		vm.PreviewItems[0].HasError.Should().BeFalse();
		vm.PreviewItems[1].HasError.Should().BeTrue();
		vm.HasFailedItems.Should().BeTrue();
	}

	[Fact]
	public async Task Retry_FailureOfASentRow_MarksThatRowByItsPositionAmongTheSent()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, Delivered(FailureAt(1)), Delivered(FailureAt(0, "Still failing")));
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1"), Worklog("A-2"));
		await vm.SendCommand.ExecuteAsync(null);

		await vm.RetryFailedCommand.ExecuteAsync(null);

		vm.PreviewItems[0].HasError.Should().BeFalse();
		vm.PreviewItems[1].ErrorMessage.Should().Be("Still failing");
	}

	#endregion

	#region Required fields

	private static SubmitWorklogViewModelHarness TicketRequiredHarness()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.Orchestrator.Setup(o => o.LoadAvailableProviders()).Returns([TicketRequiredProvider, BothModesProvider]);
		return harness;
	}

	[Fact]
	public async Task Preview_TicketRequired_ShowsARowWithoutATicketAsAnUnselectableError()
	{
		var harness = TicketRequiredHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1", 60), Worklog(null, 30));

		var row = vm.PreviewItems[1];
		row.HasError.Should().BeTrue();
		row.ErrorMessage.Should().Be(harness.Localization["ErrorMissingTicket"]);
		row.IsSelected.Should().BeFalse();
		row.CanBeSelected.Should().BeFalse();
		vm.PreviewItems[0].HasError.Should().BeFalse();
		vm.TotalTimeDisplay.Should().Be("1 h 00 min", "only the selected row counts");
		vm.HasFailedItems.Should().BeFalse("nothing was sent yet");
	}

	[Fact]
	public async Task Preview_NothingRequired_KeepsARowWithoutATicketSelected()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog(null, 30));

		vm.PreviewItems[0].HasError.Should().BeFalse();
		vm.PreviewItems[0].IsSelected.Should().BeTrue();
	}

	[Fact]
	public async Task FillingInTheTicket_ClearsTheErrorAndSelectsTheRow()
	{
		var harness = TicketRequiredHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1", 60), Worklog(null, 30));
		var row = vm.PreviewItems[1];

		row.TicketId = "A-2";

		row.HasError.Should().BeFalse();
		row.CanBeSelected.Should().BeTrue();
		row.IsSelected.Should().BeTrue();
		vm.TotalTimeDisplay.Should().Be("1 h 30 min");
	}

	[Fact]
	public async Task ClearingTheTicket_PutsTheRowInTheErrorState()
	{
		var harness = TicketRequiredHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1", 60), Worklog("A-2", 30));
		var row = vm.PreviewItems[1];

		row.TicketId = "";

		row.HasError.Should().BeTrue();
		row.IsSelected.Should().BeFalse();
		vm.TotalTimeDisplay.Should().Be("1 h 00 min");
	}

	[Fact]
	public async Task SwitchingProvider_AppliesItsRequirement()
	{
		var harness = TicketRequiredHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1", 60), Worklog(null, 30));

		vm.SelectedProvider = BothModesProvider;

		vm.PreviewItems[1].HasError.Should().BeFalse();
		vm.PreviewItems[1].IsSelected.Should().BeTrue();
		vm.TotalTimeDisplay.Should().Be("1 h 30 min");

		vm.SelectedProvider = TicketRequiredProvider;

		vm.PreviewItems[1].HasError.Should().BeTrue();
		vm.PreviewItems[1].IsSelected.Should().BeFalse();
		vm.TotalTimeDisplay.Should().Be("1 h 00 min");
	}

	[Fact]
	public async Task SelectAllAndInvert_SkipARowThatCannotBeSelected()
	{
		var harness = TicketRequiredHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1", 60), Worklog(null, 30));

		vm.InvertSelectionCommand.Execute(null);

		vm.PreviewItems.Should().OnlyContain(i => !i.IsSelected);

		vm.SelectAllCommand.Execute(null);

		vm.PreviewItems[0].IsSelected.Should().BeTrue();
		vm.PreviewItems[1].IsSelected.Should().BeFalse();
	}

	[Fact]
	public async Task Send_TicketRequired_LeavesOutTheRowWithoutATicket()
	{
		var harness = TicketRequiredHarness();
		var sent = AnswerSubmitWith(harness, Delivered());
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1", 60), Worklog(null, 30));

		await vm.SendCommand.ExecuteAsync(null);

		sent.Should().ContainSingle().Subject.Select(w => w.TicketId).Should().Equal("A-1");
		vm.HasFailedItems.Should().BeFalse();
		vm.PreviewItems[1].HasError.Should().BeTrue("the ticket is still missing");
	}

	[Fact]
	public async Task Send_ErrorWithACode_IsShownLocalized()
	{
		var harness = new SubmitWorklogViewModelHarness();
		AnswerSubmitWith(harness, Delivered(new SubmissionError { ErrorMessage = WorklogErrors.MissingTicket.Message, ErrorDetail = WorklogErrors.MissingTicket, WorklogIndex = 0 }));
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1"));

		await vm.SendCommand.ExecuteAsync(null);

		vm.PreviewItems[0].ErrorMessage.Should().Be(harness.Localization["ErrorMissingTicket"]);
	}

	[Fact]
	public async Task Preview_AggregatedAndTicketRequired_ShowsTheGroupWithoutATicketAsAnError()
	{
		var harness = TicketRequiredHarness();
		harness.SettingsModel.LastSubmissionProviderId = "tempo";
		harness.SettingsModel.SubmissionModeByProvider["tempo"] = WorklogSubmissionMode.Aggregated;
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1", 60), Worklog(null, 30));

		vm.PreviewItems.Should().OnlyContain(i => i.IsAggregated);
		vm.PreviewItems[1].HasError.Should().BeTrue();
		vm.PreviewItems[1].IsSelected.Should().BeFalse();
	}

	[Fact]
	public async Task Preview_WeekAndTicketRequired_MarksTheRowsOfEveryDayButNotTheHeaders()
	{
		var monday = new DateTime(2025, 1, 13);
		var tuesday = new DateTime(2025, 1, 14);
		var harness = TicketRequiredHarness();
		harness.Orchestrator
			.Setup(o => o.LoadPreviewAsync(It.IsAny<DateTime>(), true, It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(
			[
				new WorklogSubmissionDto { SubmissionDate = monday, Worklogs = [Worklog(null, 60)] },
				new WorklogSubmissionDto { SubmissionDate = tuesday, Worklogs = [Worklog("A-2", 30), Worklog(null, 15)] }
			]);
		using var vm = harness.CreateViewModel();

		await vm.InitializeAsync(monday, isWeek: true);

		vm.PreviewItems.Select(i => i.HasError).Should().Equal(false, true, false, false, true);
		vm.TotalTimeDisplay.Should().Be("30 min");
	}

	#endregion

	#region What the dialog says

	[Fact]
	public async Task Status_CountsTheSelectedRows_AndTheRowsWithoutATicket()
	{
		var harness = TicketRequiredHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1"), Worklog("A-2"), Worklog(null));

		vm.StatusMessage.Should().Be("2 of 3 selected");
		vm.MissingFieldsStatus.Should().Be("1 without a ticket");

		vm.PreviewItems[2].TicketId = "A-3";

		vm.StatusMessage.Should().Be("3 of 3 selected");
		vm.HasMissingFields.Should().BeFalse();
	}

	[Fact]
	public async Task Status_InCzech_SaysZeBeforeANumberThatStartsWithAConsonantCluster()
	{
		var harness = new SubmitWorklogViewModelHarness { Localization = new LocalizationService(CultureInfo.GetCultureInfo("cs"), DesignPlatform.Windows) };
		harness.Orchestrator.Setup(o => o.LoadAvailableProviders()).Returns([TicketRequiredProvider]);
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1"), Worklog("A-2"), Worklog("A-3"), Worklog("A-4"), Worklog("A-5"), Worklog(null), Worklog(null));

		vm.StatusMessage.Should().Be("5 ze 7 vybráno");
		vm.MissingFieldsStatus.Should().Be("2 bez ticketu");
		vm.SubmitLabel.Should().Be("Odeslat 5 záznamů");
		vm.MissingFieldsTitle.Should().Be("2 záznamy nemají ticket.");
		vm.MissingFieldsHint.Should().Be("Tempo je nepřijme, proto nejsou vybrané. Ticket můžeš doplnit přímo v tabulce.");
	}

	[Fact]
	public async Task MissingFields_SayWhichProviderWontTakeTheRows_AndHowTheAggregatedModeAddsUp()
	{
		var harness = TicketRequiredHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1"), Worklog(null));

		vm.HasMissingFields.Should().BeTrue();
		vm.MissingFieldsCount.Should().Be(1);
		vm.MissingFieldsTitle.Should().Be("1 entry has no ticket.");
		vm.MissingFieldsHint.Should().Be("Tempo won't accept it, so it isn't selected. You can add a ticket right in the table.");

		vm.SelectedMode = WorklogSubmissionMode.Aggregated;
		await vm.InitializeAsync(LocalNow.Date, isWeek: false);

		vm.MissingFieldsHint.Should().Be("Tempo won't accept it, so it isn't selected. Entries with the same ticket and description add up to one worklog per day.");
	}

	[Fact]
	public async Task MissingFields_NoneWithoutAProviderRequirement()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog(null));

		vm.HasMissingFields.Should().BeFalse();
	}

	[Fact]
	public async Task SubmitLabel_CountsEntriesInTheTimedMode_AndWorklogsInTheAggregatedOne()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog("A-1"), Worklog("A-2"), Worklog("A-3"));

		vm.SubmitLabel.Should().Be("Submit 3 entries");

		vm.PreviewItems[0].IsSelected = false;
		vm.SubmitLabel.Should().Be("Submit 2 entries");

		vm.SelectedProvider = BothModesProvider;
		vm.SelectedMode = WorklogSubmissionMode.Aggregated;
		await vm.InitializeAsync(LocalNow.Date, isWeek: false);

		vm.SubmitLabel.Should().Be("Submit 3 worklogs");
	}

	[Fact]
	public async Task DayHeaders_ShowTheSelectedTimeOfTheirDay()
	{
		var monday = new DateTime(2025, 1, 13);
		var tuesday = new DateTime(2025, 1, 14);
		var harness = new SubmitWorklogViewModelHarness();
		harness.Orchestrator
			.Setup(o => o.LoadPreviewAsync(It.IsAny<DateTime>(), true, It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(
			[
				new WorklogSubmissionDto { SubmissionDate = monday, Worklogs = [Worklog("A-1", 60), Worklog("A-2", 30)] },
				new WorklogSubmissionDto { SubmissionDate = tuesday, Worklogs = [Worklog("A-3", 45)] }
			]);
		using var vm = harness.CreateViewModel();
		await vm.InitializeAsync(monday, isWeek: true);

		vm.PreviewItems[0].DateDisplay.Should().Be("Monday, January 13");
		vm.PreviewItems[0].SelectedTotalDisplay.Should().Be("1 h 30 min");
		vm.PreviewItems[3].SelectedTotalDisplay.Should().Be("45 min");

		vm.PreviewItems[2].IsSelected = false;

		vm.PreviewItems[0].SelectedTotalDisplay.Should().Be("1 h 00 min");
		vm.PreviewItems[3].SelectedTotalDisplay.Should().Be("45 min");
		vm.PreviewItems.Where(i => !i.IsDateHeader).Select(i => i.IsAlternate).Should().Equal(false, true, false);
	}

	[Fact]
	public async Task DateCaption_ShowsTheDay_OrTheWeekItFallsIn()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = harness.CreateViewModel();
		await vm.InitializeAsync(new DateTime(2026, 12, 9), isWeek: false);

		vm.DateCaption.Should().Be("12/9/2026");

		vm.IsWeekly = true;
		vm.DateCaption.Should().Be("Dec 7–13, 2026");

		vm.SelectedDate = new DateTime(2026, 12, 1);
		vm.DateCaption.Should().Be("Nov 30 – Dec 6, 2026");
	}

	[Fact]
	public async Task PeriodArrows_MoveByADay_OrByAWeekWhenTheWholeWeekIsSubmitted()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = harness.CreateViewModel();
		await vm.InitializeAsync(new DateTime(2026, 12, 9), isWeek: false);

		vm.NextPeriodCommand.Execute(null);
		vm.SelectedDate.Should().Be(new DateTime(2026, 12, 10));
		vm.PreviousPeriodCommand.Execute(null);
		vm.SelectedDate.Should().Be(new DateTime(2026, 12, 9));
		vm.PreviousPeriodTip.Should().Be("Previous day");

		vm.IsWeekly = true;
		vm.PreviousPeriodCommand.Execute(null);
		vm.DateCaption.Should().Be("Nov 30 – Dec 6, 2026");
		vm.NextPeriodCommand.Execute(null);
		vm.NextPeriodCommand.Execute(null);
		vm.DateCaption.Should().Be("Dec 14–20, 2026");
		vm.NextPeriodTip.Should().Be("Next week");
	}

	[Fact]
	public void DateCaption_InCzechOnMac_NamesTheDayAndTheWeek()
	{
		var harness = new SubmitWorklogViewModelHarness { Localization = new LocalizationService(CultureInfo.GetCultureInfo("cs"), DesignPlatform.MacOS) };
		using var vm = harness.CreateViewModel();

		vm.SelectedDate = new DateTime(2026, 12, 9);
		vm.DateCaption.Should().Be("St 9. 12. 2026");

		vm.IsWeekly = true;
		vm.DateCaption.Should().Be("Týden 7.–13. 12.");
	}

	[Fact]
	public void DateCaption_InEnglishOnMac_NamesTheDayAndTheWeek()
	{
		var harness = new SubmitWorklogViewModelHarness { Localization = new LocalizationService(CultureInfo.GetCultureInfo("en"), DesignPlatform.MacOS) };
		using var vm = harness.CreateViewModel();

		vm.SelectedDate = new DateTime(2026, 12, 9);
		vm.DateCaption.Should().Be("Wed 12/9/2026");

		vm.IsWeekly = true;
		vm.DateCaption.Should().Be("Week Dec 7–13");

		vm.SelectedDate = new DateTime(2026, 12, 1);
		vm.DateCaption.Should().Be("Week Nov 30 – Dec 6");
	}

	[Fact]
	public void DateCaption_OfTheDay_FollowsTheOrderOfTheCulture()
	{
		var harness = new SubmitWorklogViewModelHarness { Localization = new LocalizationService(CultureInfo.GetCultureInfo("en-GB"), DesignPlatform.Windows) };
		using var vm = harness.CreateViewModel();

		vm.SelectedDate = new DateTime(2026, 12, 9);

		vm.DateCaption.Should().Be("09/12/2026");
	}

	[Fact]
	public async Task Tickets_AreColoredByTheProjectsWithTheMostTime()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = await LoadedViewModelAsync(harness, Worklog("CORE-1", 30), Worklog("DEMO-1", 60), Worklog("DEMO-2", 15), Worklog(null, 90));

		vm.PreviewItems.Select(i => i.ProjectRank).Should().Equal(1, 0, 0, -1);

		vm.PreviewItems[3].TicketId = "CORE-2";

		vm.PreviewItems.Select(i => i.ProjectRank).Should().Equal(0, 1, 1, 0);
	}

	[Fact]
	public async Task IsEmpty_OnlyOnceTheDayHasLoadedWithoutRows()
	{
		var harness = new SubmitWorklogViewModelHarness();
		using var vm = harness.CreateViewModel();

		await vm.InitializeAsync(LocalNow.Date, isWeek: false);
		vm.IsEmpty.Should().BeTrue();
		vm.EmptyMessage.Should().Be("There are no entries for this day");

		harness.Worklogs.Add(Worklog());
		await vm.InitializeAsync(LocalNow.Date, isWeek: false);
		vm.IsEmpty.Should().BeFalse();
	}

	[Fact]
	public async Task FailedLoad_SaysWhy_InsteadOfAnEmptyDay()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.Orchestrator
			.Setup(o => o.LoadPreviewAsync(It.IsAny<DateTime>(), It.IsAny<bool>(), It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("database is locked"));
		using var vm = harness.CreateViewModel();

		await vm.InitializeAsync(LocalNow.Date, isWeek: false);

		vm.IsEmpty.Should().BeFalse();
		vm.HasLoadError.Should().BeTrue();
		vm.LoadError.Should().Contain("database is locked");
		vm.PreviewItems.Should().BeEmpty();

		harness.Orchestrator
			.Setup(o => o.LoadPreviewAsync(It.IsAny<DateTime>(), It.IsAny<bool>(), It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([]);
		await vm.InitializeAsync(LocalNow.Date, isWeek: false);

		vm.HasLoadError.Should().BeFalse();
		vm.IsEmpty.Should().BeTrue();
	}

	#endregion
}
