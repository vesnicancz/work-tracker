using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.Controls;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FluentAssertions;
using Moq;
using WorkTracker.Application.Common;
using WorkTracker.Application.DTOs;
using WorkTracker.Avalonia.Tests.ViewModels;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Avalonia.Orchestrators;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// After a failure the prominent button at the far right has to be the one that sends only the failed
/// rows, because the other one sends the finished rows again and creates duplicates. Moving on to
/// other data has to bring back the plain submit button.
/// </summary>
public class SubmitWorklogButtonsSmokeTests
{
	private static (SubmitWorklogViewModel ViewModel, SubmitWorklogWindow Dialog, Button Send, Button Retry) CreateDialog()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.Worklogs.Add(new WorklogDto { TicketId = "PROJ-1", DurationMinutes = 60 });
		harness.Orchestrator
			.Setup(o => o.SubmitAsync(It.IsAny<IReadOnlyList<WorklogDto>>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new SubmissionOutcome(true, "1 failed", [new SubmissionError { ErrorMessage = "Conflict", WorklogIndex = 0 }]));

		var viewModel = harness.CreateViewModel();
		var dialog = new SubmitWorklogWindow { DataContext = viewModel };
		dialog.Show();

		var form = dialog.GetVisualDescendants().OfType<SubmitWorklogForm>().Single();
		return (viewModel, dialog, form.FindControl<Button>("SendButton")!, form.FindControl<Button>("RetryButton")!);
	}

	private static void ShouldOfferPlainSubmit(SubmitWorklogViewModel viewModel, Button send, Button retry)
	{
		retry.IsVisible.Should().BeFalse();
		send.Classes.Should().Contain("accent");
		viewModel.SubmitLabel.Should().Be(viewModel.IsAggregatedMode ? "Submit 1 worklog" : "Submit 1 entry");
		viewModel.SubmitToolTip.Should().BeNull();
	}

	private static void ShouldPreferRetry(Button send, Button retry)
	{
		retry.IsVisible.Should().BeTrue();
		send.Classes.Should().NotContain("accent");
	}

	[Fact]
	public Task RetryButton_IsTheOutermostActionOfThePlatform() => UiThread.Dispatch(() =>
	{
		var (viewModel, dialog, send, retry) = CreateDialog();

		try
		{
			// The main action leads the row on Windows and ends it on macOS; submit is next to it
			var actions = ((DialogButtonPanel)send.Parent!).Children;
			if (DialogButtonPanel.PutsMainActionLast(PlatformDesign.Current))
			{
				actions[^1].Should().BeSameAs(retry);
				actions[^2].Should().BeSameAs(send);
			}
			else
			{
				actions[0].Should().BeSameAs(retry);
				actions[1].Should().BeSameAs(send);
			}
		}
		finally
		{
			dialog.Close();
			viewModel.Dispose();
		}
	});

	[Fact]
	public Task AfterFailure_RetryIsProminent_AndAnotherDayBringsBackPlainSubmit() => UiThread.Dispatch(async () =>
	{
		var (viewModel, dialog, send, retry) = CreateDialog();

		try
		{
			await viewModel.InitializeAsync(SubmitWorklogViewModelHarness.LocalNow.Date, isWeek: false);
			ShouldOfferPlainSubmit(viewModel, send, retry);

			await viewModel.SendCommand.ExecuteAsync(null);
			ShouldPreferRetry(send, retry);

			viewModel.SelectedDate = SubmitWorklogViewModelHarness.LocalNow.Date.AddDays(-1);
			ShouldOfferPlainSubmit(viewModel, send, retry);
		}
		finally
		{
			dialog.Close();
			viewModel.Dispose();
		}
	});

	[Fact]
	public Task AfterFailure_SwitchingToTheWholeWeekBringsBackPlainSubmit() => UiThread.Dispatch(async () =>
	{
		var (viewModel, dialog, send, retry) = CreateDialog();

		try
		{
			await viewModel.InitializeAsync(SubmitWorklogViewModelHarness.LocalNow.Date, isWeek: false);
			await viewModel.SendCommand.ExecuteAsync(null);

			viewModel.IsWeekly = true;

			ShouldOfferPlainSubmit(viewModel, send, retry);
		}
		finally
		{
			dialog.Close();
			viewModel.Dispose();
		}
	});

	[Fact]
	public Task AfterFailure_ChangingTheModeBringsBackPlainSubmit() => UiThread.Dispatch(async () =>
	{
		var (viewModel, dialog, send, retry) = CreateDialog();

		try
		{
			await viewModel.InitializeAsync(SubmitWorklogViewModelHarness.LocalNow.Date, isWeek: false);
			viewModel.SelectedProvider = SubmitWorklogViewModelHarness.BothModesProvider;
			await viewModel.SendCommand.ExecuteAsync(null);
			ShouldPreferRetry(send, retry);

			viewModel.SelectedMode = WorklogSubmissionMode.Aggregated;

			ShouldOfferPlainSubmit(viewModel, send, retry);
		}
		finally
		{
			dialog.Close();
			viewModel.Dispose();
		}
	});

	[Fact]
	public Task AfterFailure_ResetBringsBackPlainSubmit() => UiThread.Dispatch(async () =>
	{
		var (viewModel, dialog, send, retry) = CreateDialog();

		try
		{
			await viewModel.InitializeAsync(SubmitWorklogViewModelHarness.LocalNow.Date, isWeek: false);
			await viewModel.SendCommand.ExecuteAsync(null);

			viewModel.ResetCommand.Execute(null);

			ShouldOfferPlainSubmit(viewModel, send, retry);
		}
		finally
		{
			dialog.Close();
			viewModel.Dispose();
		}
	});
}
