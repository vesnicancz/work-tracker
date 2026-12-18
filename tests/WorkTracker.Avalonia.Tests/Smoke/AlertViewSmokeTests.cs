using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The buttons of a message on macOS, which Return presses and which is drawn as the default, and
/// the keyboard passing its texts by.
/// </summary>
public class AlertViewSmokeTests
{
	private static readonly Alert Question = new("Delete?", "It can't be undone.", AlertKind.Destructive, "Delete", "Cancel");

	/// <summary>
	/// The message in a window of its own, as without a main window to show it in, in the layout of
	/// macOS whatever the platform the tests run on.
	/// </summary>
	private static void InMacLayout(Alert alert, Action<Window, AlertView, AlertViewModel> body)
	{
		var viewModel = new AlertViewModel(alert);
		var view = new AlertView { DataContext = viewModel };
		var window = new Window { Content = view };
		window.Styles.Add(new Style(selector => selector.Is<Control>().Class("macOnly"))
		{
			Setters = { new Setter(Visual.IsVisibleProperty, true) }
		});
		window.Styles.Add(new Style(selector => selector.Is<Control>().Class("winOnly"))
		{
			Setters = { new Setter(Visual.IsVisibleProperty, false) }
		});
		window.Show();

		try
		{
			Dispatcher.UIThread.RunJobs();
			body(window, view, viewModel);
		}
		finally
		{
			window.Close();
		}
	}

	/// <summary>
	/// The notice keeps only the spacing of the alert below it, not the margin of a bar over a page.
	/// </summary>
	[Fact]
	public Task Notice_AddsNoRoomOfItsOwnBelowIt() => UiThread.Dispatch(() =>
	{
		var alert = new Alert("The database could not be opened", "Connect the drive and try again.", AlertKind.Warning,
			"Try again", "Quit", new AlertNotice("The file is not available:", @"F:\WorkTracker\worktracker.db"));
		var view = new AlertView { DataContext = new AlertViewModel(alert) };
		var window = new Window { Content = view };
		window.Show();

		try
		{
			Dispatcher.UIThread.RunJobs();

			var notice = view.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("alertNotice"));
			notice.Margin.Should().Be(new Thickness(0));
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task MacLayout_ReturnOnTheDestructiveButton_PressesCancel() => UiThread.Dispatch(() =>
		InMacLayout(Question, (window, view, viewModel) =>
		{
			var closed = false;
			viewModel.CloseAction = () => closed = true;
			view.FindControl<Button>("MacPrimary")!.Focus(NavigationMethod.Tab);

			window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);

			closed.Should().BeTrue();
			viewModel.DialogResult.Should().BeFalse("Return presses the default button, Cancel, not the focused one");
		}));

	[Fact]
	public Task MacLayout_BeforeSomethingThatCantBeUndone_DrawsCancelAsTheDefault() => UiThread.Dispatch(() =>
		InMacLayout(Question, (_, view, _) =>
		{
			var cancel = view.FindControl<Button>("MacCancel")!;
			var primary = view.FindControl<Button>("MacPrimary")!;

			DialogHost.GetIsDefault(cancel).Should().BeTrue();
			cancel.Classes.Should().Contain("accent");
			DialogHost.GetIsDefault(primary).Should().BeFalse();
			primary.Classes.Should().NotContain("accent");
		}));

	[Fact]
	public Task MacLayout_OtherwiseTheMainButtonIsTheDefault() => UiThread.Dispatch(() =>
		InMacLayout(new Alert("Save?", null, AlertKind.Warning, "Save", "Cancel"), (_, view, _) =>
		{
			var cancel = view.FindControl<Button>("MacCancel")!;
			var primary = view.FindControl<Button>("MacPrimary")!;

			DialogHost.GetIsDefault(primary).Should().BeTrue();
			primary.Classes.Should().Contain("accent");
			DialogHost.GetIsDefault(cancel).Should().BeFalse();
			cancel.Classes.Should().NotContain("accent");
		}));

	/// <summary>
	/// The texts stay selectable with the mouse, but Tab doesn't stop on them, where no focus frame
	/// would show it.
	/// </summary>
	[Fact]
	public Task Texts_AreNoTabStops() => UiThread.Dispatch(() =>
		InMacLayout(Question with { Notice = new AlertNotice("Entry", "PROJ-1"), Details = "Stack trace" }, (window, view, _) =>
		{
			view.FindControl<ToggleButton>("MacDetailsToggle")!.IsChecked = true;
			window.UpdateLayout();

			var texts = view.GetVisualDescendants().OfType<SelectableTextBlock>().Where(text => text.IsEffectivelyVisible).ToList();

			texts.Should().HaveCount(3, "the notice, the message and the details");
			texts.Should().OnlyContain(text => !KeyboardNavigation.GetIsTabStop(text));
		}));
}
