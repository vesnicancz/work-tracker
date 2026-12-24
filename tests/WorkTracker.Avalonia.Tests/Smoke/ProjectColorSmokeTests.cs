using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using FluentAssertions;
using Moq;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.Tests.ViewModels;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Tests.Common.Builders;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// A ticket takes the color its project has on the day overview: the accent for the first project,
/// the palette in turn for the others, and the plain text color without a project.
/// </summary>
public class ProjectColorSmokeTests
{
	[Fact]
	public Task Ticket_TakesTheColorOfItsProject_AndLosesItWithoutOne() => UiThread.Dispatch(() =>
	{
		var ticket = new TextBlock { Text = "MO-3139" };
		ticket.Classes.Add("ticket");
		var window = new Window { Content = ticket };
		window.Show();
		Dispatcher.UIThread.RunJobs();
		var plain = ticket.Foreground;

		try
		{
			// Ranks past the palette start it again, as the segments on the timeline do
			foreach (var (rank, key) in new[] { (0, "AccentText"), (1, "CategoryText2"), (2, "CategoryText3"), (5, "CategoryText6"), (6, "CategoryText2") })
			{
				ProjectColor.SetRank(ticket, rank);
				Dispatcher.UIThread.RunJobs();

				ticket.TryFindResource(key, ticket.ActualThemeVariant, out var expected).Should().BeTrue(key);
				ticket.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color
					.Should().Be(((ISolidColorBrush)expected!).Color, $"rank {rank} is {key}");
			}

			ProjectColor.SetRank(ticket, -1);
			Dispatcher.UIThread.RunJobs();

			ticket.Classes.Should().Equal("ticket");
			ticket.Foreground.Should().Be(plain);
		}
		finally
		{
			window.Close();
		}
	});

	/// <summary>
	/// The third project of the day is drawn in the third color of the timeline, so its tickets in the
	/// list take the text of that color too, not the plain text of a ticket.
	/// </summary>
	[Fact]
	public Task MainWindow_TicketOfTheThirdProject_TakesItsColorOnTheTimeline() => UiThread.Dispatch(() =>
	{
		var harness = new MainViewModelHarness();
		harness.Entries.Add(new WorkEntryBuilder().WithId(1).WithTicketId("AAA-1").WithTimes(6, 9).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(2).WithTicketId("BBB-1").WithTimes(9, 11).Build());
		harness.Entries.Add(new WorkEntryBuilder().WithId(3).WithTicketId("CCC-1").WithTimes(11, 12).Build());
		using var viewModel = harness.CreateViewModel();
		var window = new MainWindow();
		window.Initialize(viewModel, new Mock<ITrayIconService>().Object, harness.Settings.Object);
		window.Show();
		Dispatcher.UIThread.RunJobs();

		try
		{
			// In the list: the card of the last work shows the same ticket
			var ticket = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "CCC-1" && t.Classes.Contains("ticket") && t.DataContext is WorkEntryRowViewModel);
			ThemeBrush.CategoryKey(2).Should().Be("CategoryFill3");
			ticket.TryFindResource("CategoryText3", ticket.ActualThemeVariant, out var expected).Should().BeTrue();
			ticket.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)expected!).Color);
		}
		finally
		{
			window.Close();
		}
	});
}
