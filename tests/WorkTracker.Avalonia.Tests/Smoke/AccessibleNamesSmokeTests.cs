using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// A screen reader takes the name of a control from its accessible name or its label, not from its
/// tooltip, so a button that shows only an icon needs a name of its own and a field the label beside it.
/// </summary>
public class AccessibleNamesSmokeTests
{
	private static bool ShowsOnlyIcons(Button button) => button.Content switch
	{
		Icon => true,
		Panel panel => panel.Children.Count > 0 && panel.Children.All(child => child is Icon),
		_ => false
	};

	private static void IconButtons_HaveNames(ILogical view)
	{
		var buttons = view.GetLogicalDescendants().OfType<Button>().Where(ShowsOnlyIcons).ToList();

		buttons.Should().NotBeEmpty();
		buttons.Should().OnlyContain(button => !string.IsNullOrEmpty(AutomationProperties.GetName(button)));
	}

	[Fact]
	public Task MainWindow_IconButtons_HaveNames() => UiThread.Dispatch(() =>
	{
		var window = new MainWindow();
		try
		{
			IconButtons_HaveNames(window);
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task TrayPanel_IconButtons_HaveNames() => UiThread.Dispatch(() => IconButtons_HaveNames(new TrayPanel()));

	[Fact]
	public Task WorkEntryForm_Fields_AreNamedByTheirLabels() => UiThread.Dispatch(() =>
	{
		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
		var viewModel = new WorkEntryEditViewModel(
			new Mock<IWorkEntryEditOrchestrator>().Object, new Mock<IWorkSuggestionOrchestrator>().Object, new Mock<IDialogService>().Object, localization.Object, TimeProvider.System, NullLogger<WorkEntryEditViewModel>.Instance);
		viewModel.InitializeForNew("PROJ-1", "Work");
		viewModel.HasEndTime = true;
		var form = new WorkEntryEditForm { DataContext = viewModel };
		var window = new Window { Content = form };
		window.Show();

		try
		{
			var fields = form.GetLogicalDescendants()
				.Where(control => control is TextBox or DatePicker or CalendarDatePicker or ToggleSwitch)
				.Cast<Control>()
				.ToList();

			fields.Should().HaveCountGreaterThanOrEqualTo(8);
			fields.Should().OnlyContain(field => !string.IsNullOrEmpty(ControlAutomationPeer.CreatePeerForElement(field).GetName()));
		}
		finally
		{
			window.Close();
		}
	});
}
