using CultureInfo = System.Globalization.CultureInfo;
using CalendarWeekRule = System.Globalization.CalendarWeekRule;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using FluentAssertions;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The calendar's template is the app's own on each platform: it still has to draw the week numbers
/// (macOS turns them on) and names the days as the culture abbreviates them.
/// </summary>
public class CalendarWeekNumbersSmokeTests
{
	[Fact]
	public Task CalendarDatePicker_ShowsIsoWeekNumbersInItsCalendar() => UiThread.Dispatch(() =>
	{
		var picker = new CalendarDatePicker
		{
			// Fixed rather than taken from the test machine's culture.
			FirstDayOfWeek = DayOfWeek.Monday,
			WeekNumberRule = CalendarWeekRule.FirstFourDayWeek,
			DisplayDate = new DateTime(2026, 1, 15),
			IsWeekNumberVisible = true,
		};
		var window = new Window { Content = picker };
		window.Show();

		try
		{
			picker.IsDropDownOpen = true;
			window.UpdateLayout();

			// The calendar lives in the template's popup, outside the picker's own trees.
			var popup = picker.GetVisualDescendants().OfType<Popup>().Single();
			var calendar = popup.Child.Should().BeOfType<Calendar>().Subject;
			calendar.UpdateLayout();
			var labels = calendar.GetVisualDescendants().OfType<Grid>()
				.Single(g => g.Name == "PART_ElementWeekNumberLabels");

			labels.IsVisible.Should().BeTrue();
			// January 2026 starts on a Thursday, so the first row (from Monday 29 December) is ISO week 1.
			labels.Children.OfType<ContentControl>().Where(label => Grid.GetRow(label) > 0).Select(c => c.Content?.ToString())
				.Should().StartWith(["1", "2", "3"]);
		}
		finally
		{
			picker.IsDropDownOpen = false;
			window.Close();
		}
	});

	[Fact]
	public Task Calendar_NamesTheDaysAsTheCultureAbbreviatesThem() => UiThread.Dispatch(() =>
	{
		var culture = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = new CultureInfo("cs-CZ");
		var calendar = new Calendar { FirstDayOfWeek = DayOfWeek.Monday, DisplayDate = new DateTime(2026, 12, 9) };
		var window = new Window { Content = calendar };
		window.Show();

		try
		{
			window.UpdateLayout();

			calendar.GetVisualDescendants().OfType<TextBlock>()
				.Where(title => title.GetType().Name == "CalendarDayTitle")
				.OrderBy(Grid.GetColumn)
				.Select(title => title.Text?.ToLowerInvariant())
				.Should().Equal("po", "út", "st", "čt", "pá", "so", "ne");
		}
		finally
		{
			window.Close();
			CultureInfo.CurrentCulture = culture;
		}
	});
}
