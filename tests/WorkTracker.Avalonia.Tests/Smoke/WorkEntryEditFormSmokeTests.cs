using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// Keyboard in the work entry form: Tab goes through the fields in both directions without getting
/// stuck on the date (a date picker that hands its focus to an inner control must not be a tab stop
/// itself), Escape cancels and Enter saves.
/// </summary>
public class WorkEntryEditFormSmokeTests
{
	private static (Window Window, WorkEntryEditForm Form, WorkEntryEditViewModel ViewModel, Mock<IWorkEntryEditOrchestrator> Orchestrator) ShowForm()
	{
		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
		var orchestrator = new Mock<IWorkEntryEditOrchestrator>();
		var suggestions = new Mock<IWorkSuggestionOrchestrator>();
		suggestions.SetupGet(s => s.HasSuggestionPlugins).Returns(true);
		var viewModel = new WorkEntryEditViewModel(
			orchestrator.Object, suggestions.Object, new Mock<IDialogService>().Object, localization.Object, TimeProvider.System, NullLogger<WorkEntryEditViewModel>.Instance);
		viewModel.InitializeForNew("PROJ-1", "Work");

		var form = new WorkEntryEditForm { DataContext = viewModel };
		var window = new Window { Content = form };
		window.Show();
		return (window, form, viewModel, orchestrator);
	}

	[Fact]
	public Task Tab_FromDescription_MovesIntoTheStartRow_AndShiftTabBack() => UiThread.Dispatch(() =>
	{
		var (window, form, _, _) = ShowForm();

		try
		{
			var description = form.FindControl<TextBox>("DescriptionBox")!;
			var startRow = form.FindControl<Border>("StartRow")!;

			description.Focus(NavigationMethod.Tab);
			window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);

			var focused = window.FocusManager!.GetFocusedElement() as global::Avalonia.Visual;
			focused.Should().NotBeNull();
			startRow.IsVisualAncestorOf(focused!).Should().BeTrue();

			window.KeyPress(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null);

			window.FocusManager!.GetFocusedElement().Should().BeSameAs(description);
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task TheTicketRuleButton_ShowsBesideTheTicket_AndNeedsOne() => UiThread.Dispatch(() =>
	{
		var (window, form, viewModel, _) = ShowForm();

		try
		{
			var button = form.FindControl<Button>("CreateTicketRuleButton")!;
			button.IsEffectivelyVisible.Should().BeTrue();
			button.IsEffectivelyEnabled.Should().BeTrue();
			AutomationProperties.GetName(button).Should().NotBeNullOrEmpty("an icon alone says nothing to a screen reader");

			var ticket = form.GetVisualDescendants().OfType<TextBox>().First();
			ticket.Focus(NavigationMethod.Tab);
			window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
			window.FocusManager!.GetFocusedElement().Should().BeSameAs(form.FindControl<TextBox>("DescriptionBox"), "Tab passes the button by");

			viewModel.TicketId = null;

			button.IsEffectivelyEnabled.Should().BeFalse();
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task TheStartTime_IsTypedAsText() => UiThread.Dispatch(() =>
	{
		var (window, form, viewModel, _) = ShowForm();

		try
		{
			var time = form.FindControl<TextBox>("StartTimeBox")!;
			time.IsEffectivelyVisible.Should().BeTrue();

			time.Text = "9:30";

			viewModel.StartTime.Should().Be(new TimeSpan(9, 30, 0));
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Escape_Cancels() => UiThread.Dispatch(() =>
	{
		var (window, form, viewModel, _) = ShowForm();
		var closed = false;
		viewModel.CloseAction = () => closed = true;

		try
		{
			form.FindControl<TextBox>("DescriptionBox")!.Focus();
			window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

			closed.Should().BeTrue();
			viewModel.DialogResult.Should().BeFalse();
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Escape_WithAnOpenCalendar_ClosesTheCalendarFirst() => UiThread.Dispatch(() =>
	{
		var (window, form, viewModel, _) = ShowForm();
		var closed = false;
		viewModel.CloseAction = () => closed = true;

		try
		{
			// The calendar picker is in the form on every platform, only hidden where the look uses another one
			var picker = form.GetVisualDescendants().OfType<CalendarDatePicker>().First();
			form.FindControl<TextBox>("DescriptionBox")!.Focus();
			picker.IsDropDownOpen = true;

			window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

			picker.IsDropDownOpen.Should().BeFalse();
			closed.Should().BeFalse();

			window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

			closed.Should().BeTrue();
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Enter_WithAnOpenCalendar_ClosesTheCalendarWithoutSaving() => UiThread.Dispatch(() =>
	{
		var (window, form, _, orchestrator) = ShowForm();

		try
		{
			var picker = form.GetVisualDescendants().OfType<CalendarDatePicker>().First();
			form.GetVisualDescendants().OfType<TextBox>().First(box => !box.AcceptsReturn).Focus();
			picker.IsDropDownOpen = true;

			window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);

			picker.IsDropDownOpen.Should().BeFalse();
			orchestrator.Verify(
				o => o.SaveNewAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
				Times.Never);
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Enter_SavesOutsideTheDescription_AndIsANewLineInIt() => UiThread.Dispatch(() =>
	{
		var (window, form, _, orchestrator) = ShowForm();

		try
		{
			form.FindControl<TextBox>("DescriptionBox")!.Focus();
			window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
			orchestrator.Verify(
				o => o.SaveNewAsync(It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
				Times.Never);

			form.GetVisualDescendants().OfType<TextBox>().First(box => !box.AcceptsReturn).Focus();
			window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
			orchestrator.Verify(
				o => o.SaveNewAsync("PROJ-1", It.IsAny<DateTime>(), It.IsAny<DateTime?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
				Times.Once);
		}
		finally
		{
			window.Close();
		}
	});
}
