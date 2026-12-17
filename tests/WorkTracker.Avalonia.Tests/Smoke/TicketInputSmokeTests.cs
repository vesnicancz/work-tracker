using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using FluentAssertions;
using WorkTracker.Avalonia.Controls;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// A ticket field writes the project code in upper case as it is typed, and typing goes on where it was.
/// </summary>
public class TicketInputSmokeTests
{
	[Fact]
	public Task TypingADash_WritesTheProjectCodeInUpperCase_AndKeepsTheCaret() => UiThread.Dispatch(() =>
	{
		var textBox = new TextBox { Text = "ito55" };
		TicketInput.SetUpperCaseProject(textBox, true);
		var window = new Window { Content = textBox };
		window.Show();
		Dispatcher.UIThread.RunJobs();

		try
		{
			textBox.Focus();
			textBox.CaretIndex = 3;
			window.KeyTextInput("-");
			Dispatcher.UIThread.RunJobs();

			textBox.Text.Should().Be("ITO-55");
			textBox.CaretIndex.Should().Be(4);
		}
		finally
		{
			window.Close();
		}
	});

	[Fact]
	public Task WithoutTheProperty_TheTicketStaysAsTyped() => UiThread.Dispatch(() =>
	{
		var textBox = new TextBox();
		var window = new Window { Content = textBox };
		window.Show();
		Dispatcher.UIThread.RunJobs();

		try
		{
			textBox.Text = "ito-55";
			Dispatcher.UIThread.RunJobs();

			textBox.Text.Should().Be("ito-55");
		}
		finally
		{
			window.Close();
		}
	});
}
