using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using FluentAssertions;
using WorkTracker.Avalonia.Controls;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The dialog host keeps the keyboard in its dialog, and a popup the dialog opened is part of it.
/// </summary>
public class DialogHostSmokeTests
{
	/// <summary>
	/// A window as tall as its content (Settings on macOS) keeps the height of its page under a taller
	/// dialog, and the dialog shrinks into it, so that its list scrolls.
	/// </summary>
	[Fact]
	public Task ATallDialog_DoesNotMakeTheWindowTaller_AndFitsInIt() => UiThread.Dispatch(() =>
	{
		var list = new ScrollViewer { Content = new Border { Height = 2000 } };
		var host = new DialogHost();
		var window = new Window
		{
			Width = 600,
			SizeToContent = SizeToContent.Height,
			Content = new Grid { Children = { new Border { Height = 400 }, host } },
		};
		window.Show();

		try
		{
			_ = host.ShowAsync(list);
			Dispatcher.UIThread.RunJobs();
			window.UpdateLayout();

			window.Bounds.Height.Should().Be(400);
			list.Bounds.Height.Should().BeLessThan(400);
			list.TranslatePoint(new Point(0, list.Bounds.Height), window)!.Value.Y.Should().BeLessThanOrEqualTo(400);
		}
		finally
		{
			window.Close();
		}
	});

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

	/// <summary>
	/// The keyboard focus frame shows when the keyboard moves the focus, not because a dialog opened.
	/// </summary>
	[Fact]
	public Task FocusContent_OnAButton_ShowsNoFocusFrame() => UiThread.Dispatch(() =>
	{
		var button = new Button { Content = "Cancel" };
		var host = new DialogHost();
		var window = new Window { Content = host };
		window.Show();

		try
		{
			_ = host.ShowAsync(new StackPanel { Children = { button } });
			Dispatcher.UIThread.RunJobs();
			host.FocusContent();
			Dispatcher.UIThread.RunJobs();

			button.IsFocused.Should().BeTrue();
			AdornerLayer.GetAdornerLayer(button)!.Children.Should().BeEmpty();
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task FocusContent_OnATextField_SelectsItsText() => UiThread.Dispatch(() =>
	{
		var field = new TextBox { Text = "PROJ-1" };
		var host = new DialogHost();
		var window = new Window { Content = host };
		window.Show();

		try
		{
			_ = host.ShowAsync(new StackPanel { Children = { field } });
			Dispatcher.UIThread.RunJobs();
			host.FocusContent();
			Dispatcher.UIThread.RunJobs();

			field.IsFocused.Should().BeTrue();
			field.SelectedText.Should().Be("PROJ-1");
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task FocusRing_FollowsTheCornersOfTheControl() => UiThread.Dispatch(() =>
	{
		var button = new Button
		{
			Content = "Save",
			CornerRadius = new CornerRadius(6),
			FocusAdorner = new FuncTemplate<Control>(() => new FocusRing
			{
				Margin = new Thickness(-3),
				BorderThickness = new Thickness(2),
				InnerBrush = Brushes.White
			})
		};
		var window = new Window { Content = button };
		window.Show();

		try
		{
			button.Focus(NavigationMethod.Tab);
			Dispatcher.UIThread.RunJobs();

			var ring = AdornerLayer.GetAdornerLayer(button)!.Children.OfType<FocusRing>().Should().ContainSingle().Subject;
			ring.CornerRadius.Should().Be(new CornerRadius(9), "the ring lies 3 px outside a control with corners of 6");
			var inner = ring.Child.Should().BeOfType<Border>().Subject;
			inner.CornerRadius.Should().Be(new CornerRadius(7), "the inner stroke starts inside the outer one of 2 px");
			inner.BorderBrush.Should().Be(Brushes.White);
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

	/// <summary>
	/// Two buttons in a dialog, Cancel first as on macOS, and which of them Return pressed.
	/// </summary>
	private static void PressReturnOnCancel(Control dialog, Button cancel, Action check)
	{
		var host = new DialogHost();
		var window = new Window { Content = host };
		window.Show();

		try
		{
			_ = host.ShowAsync(dialog);
			Dispatcher.UIThread.RunJobs();
			cancel.Focus(NavigationMethod.Tab);

			window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);

			check();
		}
		finally
		{
			window.Close();
		}
	}

	[Fact]
	public Task Return_OnAnotherButton_PressesTheDefaultOne() => UiThread.Dispatch(() =>
	{
		var pressed = new List<string>();
		var cancel = new Button { Content = "Cancel" };
		var save = new Button { Content = "Save" };
		DialogHost.SetIsDefault(save, true);
		cancel.Click += (_, _) => pressed.Add("cancel");
		save.Click += (_, _) => pressed.Add("save");

		PressReturnOnCancel(new StackPanel { Children = { cancel, save } }, cancel, () => pressed.Should().Equal("save"));
	});

	/// <summary>
	/// Windows marks no default button, and a macOS one it hides: Enter stays with the focused button.
	/// </summary>
	[Fact]
	public Task Return_WithoutAVisibleDefaultButton_PressesTheFocusedOne() => UiThread.Dispatch(() =>
	{
		var pressed = new List<string>();
		var cancel = new Button { Content = "Cancel" };
		var save = new Button { Content = "Save" };
		DialogHost.SetIsDefault(save, true);
		cancel.Click += (_, _) => pressed.Add("cancel");
		save.Click += (_, _) => pressed.Add("save");

		PressReturnOnCancel(new StackPanel { Children = { cancel, new Panel { IsVisible = false, Children = { save } } } }, cancel,
			() => pressed.Should().Equal("cancel"));
	});
}
