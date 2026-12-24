using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Moq;
using WorkTracker.Application.DTOs;
using WorkTracker.Application.Common;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Tests.ViewModels;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// In a cell of the table Enter keeps the edit and Escape drops it, both handing the focus to the
/// checkbox of the row. Elsewhere, focused or not, Escape closes the dialog unless a submission
/// runs, and Enter never submits.
/// </summary>
public class SubmitWorklogKeyboardSmokeTests
{
	private sealed record Dialog(SubmitWorklogWindow Window, SubmitWorklogViewModel ViewModel, SubmitWorklogViewModelHarness Harness, TextBox TicketEditor, CheckBox RowCheck)
	{
		public bool Closed { get; set; }
	}

	private static async Task<Dialog> OpenAsync()
	{
		var harness = new SubmitWorklogViewModelHarness();
		harness.Worklogs.Add(new WorklogDto { TicketId = "A-1", Description = "Review", DurationMinutes = 60 });
		var viewModel = harness.CreateViewModel();
		await viewModel.InitializeAsync(SubmitWorklogViewModelHarness.LocalNow.Date, isWeek: false);

		var window = new SubmitWorklogWindow { DataContext = viewModel };
		window.Show();
		Dispatcher.UIThread.RunJobs();

		var row = window.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("submitRow"));
		var editor = row.GetVisualDescendants().OfType<TextBox>().First(t => t.Classes.Contains("cellEditor"));
		var check = row.GetVisualDescendants().OfType<CheckBox>().Single();
		var dialog = new Dialog(window, viewModel, harness, editor, check);
		viewModel.CloseAction = () => dialog.Closed = true;
		return dialog;
	}

	private static void Press(SubmitWorklogWindow window, Key key, PhysicalKey physicalKey)
	{
		window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
		Dispatcher.UIThread.RunJobs();
	}

	[Fact]
	public Task EnterInACell_KeepsTheEdit_AndMovesToTheCheckboxOfTheRow() => UiThread.Dispatch(async () =>
	{
		var dialog = await OpenAsync();
		var window = dialog.Window;

		try
		{
			dialog.TicketEditor.Focus();
			dialog.TicketEditor.Text = "B-2";
			dialog.ViewModel.PreviewItems[0].TicketId.Should().Be("A-1", "the cell keeps its text until it is left");

			Press(window, Key.Enter, PhysicalKey.Enter);

			dialog.ViewModel.PreviewItems[0].TicketId.Should().Be("B-2");
			dialog.RowCheck.IsFocused.Should().BeTrue();
			dialog.Closed.Should().BeFalse();
		}
		finally
		{
			window.Close();
			dialog.ViewModel.Dispose();
		}
	});

	[Fact]
	public Task EscapeInACell_DropsTheEdit_AndKeepsTheDialogOpen() => UiThread.Dispatch(async () =>
	{
		var dialog = await OpenAsync();
		var window = dialog.Window;

		try
		{
			dialog.TicketEditor.Focus();
			dialog.TicketEditor.Text = "B-2";

			Press(window, Key.Escape, PhysicalKey.Escape);

			dialog.ViewModel.PreviewItems[0].TicketId.Should().Be("A-1");
			dialog.TicketEditor.Text.Should().Be("A-1");
			dialog.RowCheck.IsFocused.Should().BeTrue();
			dialog.Closed.Should().BeFalse();
		}
		finally
		{
			window.Close();
			dialog.ViewModel.Dispose();
		}
	});

	[Fact]
	public Task EscapeOutsideACell_ClosesTheDialog_AndEnterDoesNotSubmit() => UiThread.Dispatch(async () =>
	{
		var dialog = await OpenAsync();
		var window = dialog.Window;

		try
		{
			dialog.RowCheck.Focus();

			Press(window, Key.Enter, PhysicalKey.Enter);

			dialog.Harness.Orchestrator.Verify(
				o => o.SubmitAsync(It.IsAny<IReadOnlyList<WorklogDto>>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()),
				Times.Never);
			dialog.Closed.Should().BeFalse();

			Press(window, Key.Escape, PhysicalKey.Escape);

			dialog.Closed.Should().BeTrue();
		}
		finally
		{
			window.Close();
			dialog.ViewModel.Dispose();
		}
	});

	[Fact]
	public Task SpaceOnTheCheckbox_TogglesTheRow() => UiThread.Dispatch(async () =>
	{
		var dialog = await OpenAsync();
		var window = dialog.Window;

		try
		{
			dialog.RowCheck.Focus();

			// A toggle button acts when the key comes up
			Press(window, Key.Space, PhysicalKey.Space);
			window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
			Dispatcher.UIThread.RunJobs();

			dialog.ViewModel.PreviewItems[0].IsSelected.Should().BeFalse();
		}
		finally
		{
			window.Close();
			dialog.ViewModel.Dispose();
		}
	});

	private static TaskCompletionSource<SubmissionOutcome> HoldSubmission(SubmitWorklogViewModelHarness harness)
	{
		var pending = new TaskCompletionSource<SubmissionOutcome>();
		harness.Orchestrator
			.Setup(o => o.SubmitAsync(It.IsAny<IReadOnlyList<WorklogDto>>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.Returns(pending.Task);
		return pending;
	}

	[Fact]
	public Task EscapeWithNothingFocused_ClosesTheDialog() => UiThread.Dispatch(async () =>
	{
		var dialog = await OpenAsync();
		var window = dialog.Window;

		try
		{
			// As right after the window opens: the key goes to the window itself
			window.FocusManager!.Focus(null, NavigationMethod.Unspecified, KeyModifiers.None);
			window.FocusManager.GetFocusedElement().Should().BeNull();

			Press(window, Key.Escape, PhysicalKey.Escape);

			dialog.Closed.Should().BeTrue();
		}
		finally
		{
			window.Close();
			dialog.ViewModel.Dispose();
		}
	});

	[Fact]
	public Task Escape_WaitsForARunningSubmission_AndClosesOnceItFinished() => UiThread.Dispatch(async () =>
	{
		var dialog = await OpenAsync();
		var window = dialog.Window;
		var pending = HoldSubmission(dialog.Harness);
		var sendButton = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "SendButton");

		try
		{
			sendButton.Focus();
			var sending = dialog.ViewModel.SendCommand.ExecuteAsync(null);
			Dispatcher.UIThread.RunJobs();
			dialog.ViewModel.IsSending.Should().BeTrue();

			Press(window, Key.Escape, PhysicalKey.Escape);
			dialog.Closed.Should().BeFalse("closing would drop the dialog under the running upload");

			pending.SetResult(new SubmissionOutcome(true, "sent", [new SubmissionError { ErrorMessage = "Conflict", WorklogIndex = 0 }]));
			await sending;
			Dispatcher.UIThread.RunJobs();

			Press(window, Key.Escape, PhysicalKey.Escape);
			dialog.Closed.Should().BeTrue();
		}
		finally
		{
			window.Close();
			dialog.ViewModel.Dispose();
		}
	});

	[Fact]
	public Task ClosingTheWindow_IsRefusedWhileASubmissionRuns() => UiThread.Dispatch(async () =>
	{
		var dialog = await OpenAsync();
		var window = dialog.Window;
		var pending = HoldSubmission(dialog.Harness);

		try
		{
			var sending = dialog.ViewModel.SendCommand.ExecuteAsync(null);
			Dispatcher.UIThread.RunJobs();

			window.Close();
			Dispatcher.UIThread.RunJobs();
			window.IsVisible.Should().BeTrue();

			pending.SetResult(new SubmissionOutcome(true, "sent", []));
			await sending;

			window.Close();
			Dispatcher.UIThread.RunJobs();
			window.IsVisible.Should().BeFalse();
		}
		finally
		{
			window.Close();
			dialog.ViewModel.Dispose();
		}
	});
}
