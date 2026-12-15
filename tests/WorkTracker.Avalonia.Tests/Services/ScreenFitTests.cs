using Avalonia;
using FluentAssertions;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class ScreenFitTests
{
	// 1920 by 1080 with a taskbar of 72 pixels at the bottom
	private static readonly PixelRect FullHdWorkingArea = new(0, 0, 1920, 1008);

	[Fact]
	public void MaxClientSize_FullHdAt150Percent_IsTheWorkingAreaInPoints()
	{
		var max = ScreenFit.MaxClientSize(FullHdWorkingArea, 1.5, default, new Size(750, 520));

		max.Should().Be(new Size(1280, 672));
	}

	[Fact]
	public void MaxClientSize_LeavesRoomForTheFrameOfTheSystem()
	{
		var max = ScreenFit.MaxClientSize(FullHdWorkingArea, 1.5, new Size(2, 37), new Size(0, 0));

		max.Should().Be(new Size(1278, 635));
	}

	[Fact]
	public void MaxClientSize_NeverGoesBelowTheMinimumOfTheWindow()
	{
		var max = ScreenFit.MaxClientSize(new PixelRect(0, 0, 1024, 600), 1.5, default, new Size(750, 520));

		max.Should().Be(new Size(750, 520));
	}

	[Fact]
	public void Place_AWindowInsideTheArea_StaysWhereItIs()
	{
		ScreenFit.Place(new PixelPoint(100, 50), new PixelSize(1650, 900), FullHdWorkingArea)
			.Should().Be(new PixelPoint(100, 50));
	}

	[Fact]
	public void Place_AWindowCentredOnTheWholeScreen_MovesAboveTheTaskbar()
	{
		// Capped at the working area and still where centring on the screen put it: its bottom lies under the taskbar
		ScreenFit.Place(new PixelPoint(135, 30), new PixelSize(1650, 1008), FullHdWorkingArea)
			.Should().Be(new PixelPoint(135, 0));
	}

	[Fact]
	public void Place_AWindowLargerThanTheArea_GoesToItsStart()
	{
		ScreenFit.Place(new PixelPoint(-40, -20), new PixelSize(2000, 1200), new PixelRect(0, 24, 1920, 1000))
			.Should().Be(new PixelPoint(0, 24));
	}
}
