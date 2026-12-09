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
}
