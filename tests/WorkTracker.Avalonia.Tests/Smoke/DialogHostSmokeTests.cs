using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using FluentAssertions;
using WorkTracker.Avalonia.Controls;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The dialog host keeps the keyboard in its dialog, and a popup the dialog opened is part of it.
/// </summary>
public class DialogHostSmokeTests
{
	[Fact]
	public Task Focus_InAPopupOfTheDialog_StaysThere() => UiThread.Dispatch(() =>
	{
		var inPopup = new Button { Content = "Accept" };
		var popup = new Popup { Child = inPopup };
		var inDialog = new Button { Content = "Open" };
		var host = new DialogHost();
		var window = new Window { Content = host };
		window.Show();

		try
		{
			_ = host.ShowAsync(new StackPanel { Children = { inDialog, popup } });
			Dispatcher.UIThread.RunJobs();
			popup.PlacementTarget = inDialog;
			popup.IsOpen = true;

			inPopup.Focus();
			Dispatcher.UIThread.RunJobs();

			inPopup.IsFocused.Should().BeTrue();
			inDialog.IsFocused.Should().BeFalse();
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task Focus_OutsideTheDialog_GoesBackIntoIt() => UiThread.Dispatch(() =>
	{
		var behind = new Button { Content = "Behind" };
		var inDialog = new Button { Content = "Open" };
		var host = new DialogHost();
		var window = new Window { Content = new StackPanel { Children = { behind, host } } };
		window.Show();

		try
		{
			_ = host.ShowAsync(new StackPanel { Children = { inDialog } });
			Dispatcher.UIThread.RunJobs();

			behind.Focus();
			Dispatcher.UIThread.RunJobs();

			inDialog.IsFocused.Should().BeTrue();
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task DialogOverAnother_ClosesBackToIt_WithItsFocus() => UiThread.Dispatch(async () =>
	{
		var first = new TextBox();
		var form = new StackPanel { Children = { new Button { Content = "Save" }, first } };
		var inOver = new Button { Content = "Confirm" };
		var host = new DialogHost();
		var window = new Window { Content = host };
		window.Show();

		try
		{
			var closedEvents = 0;
			host.Closed += (_, _) => closedEvents++;
			var formClosed = host.ShowAsync(form);
			Dispatcher.UIThread.RunJobs();
			first.Focus();

			var overClosed = host.ShowOverAsync(new StackPanel { Children = { inOver } });
			Dispatcher.UIThread.RunJobs();
			inOver.IsFocused.Should().BeTrue();

			host.Close();
			await overClosed;
			Dispatcher.UIThread.RunJobs();

			host.Content.Should().BeSameAs(form);
			host.IsOpen.Should().BeTrue();
			first.IsFocused.Should().BeTrue();
			formClosed.IsCompleted.Should().BeFalse();
			closedEvents.Should().Be(0);

			host.Close();
			await formClosed;
			host.IsOpen.Should().BeFalse();
			closedEvents.Should().Be(1);
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task CloseAll_AnswersEveryOpenDialog() => UiThread.Dispatch(async () =>
	{
		var host = new DialogHost();
		var window = new Window { Content = host };
		window.Show();

		try
		{
			var formClosed = host.ShowAsync(new Button());
			var overClosed = host.ShowOverAsync(new Button());

			host.CloseAll();

			await Task.WhenAll(formClosed, overClosed);
			host.IsOpen.Should().BeFalse();
			host.Content.Should().BeNull();
		}
		finally
		{
			window.Close();
		}
	});
}
