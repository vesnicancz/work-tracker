using Avalonia;
using FluentAssertions;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Services;

public class TrayFlyoutPlacementTests
{
	private static readonly Size Flyout = new(360, 500);

	/// <summary>
	/// A 1920×1080 screen at 100 %, scaled up: the screen, the taskbar and the gap all grow by the
	/// scaling, so the flyout lands at the same spot in device-independent pixels.
	/// </summary>
	[Theory]
	[InlineData(1.0)]
	[InlineData(1.5)]
	[InlineData(2.0)]
	public void TaskbarAtTheBottom_PutsTheFlyoutAboveItsRightEnd(double scaling)
	{
		var bounds = Scaled(0, 0, 1920, 1080, scaling);
		var workingArea = Scaled(0, 0, 1920, 1032, scaling);

		var position = TrayFlyoutPlacement.Place(bounds, workingArea, Flyout, scaling);

		position.Should().Be(Scaled(1920 - 12 - 360, 1032 - 12 - 500, scaling));
	}

	[Theory]
	[InlineData(1.0)]
	[InlineData(1.5)]
	[InlineData(2.0)]
	public void TaskbarAtTheTop_PutsTheFlyoutBelowItsRightEnd(double scaling)
	{
		var bounds = Scaled(0, 0, 1920, 1080, scaling);
		var workingArea = Scaled(0, 48, 1920, 1032, scaling);

		var position = TrayFlyoutPlacement.Place(bounds, workingArea, Flyout, scaling);

		position.Should().Be(Scaled(1920 - 12 - 360, 48 + 12, scaling));
	}

	[Theory]
	[InlineData(1.0)]
	[InlineData(1.5)]
	[InlineData(2.0)]
	public void TaskbarOnTheLeft_PutsTheFlyoutBesideItsBottomEnd(double scaling)
	{
		var bounds = Scaled(0, 0, 1920, 1080, scaling);
		var workingArea = Scaled(64, 0, 1856, 1080, scaling);

		var position = TrayFlyoutPlacement.Place(bounds, workingArea, Flyout, scaling);

		position.Should().Be(Scaled(64 + 12, 1080 - 12 - 500, scaling));
	}

	[Theory]
	[InlineData(1.0)]
	[InlineData(1.5)]
	[InlineData(2.0)]
	public void TaskbarOnTheRight_PutsTheFlyoutBesideItsBottomEnd(double scaling)
	{
		var bounds = Scaled(0, 0, 1920, 1080, scaling);
		var workingArea = Scaled(0, 0, 1856, 1080, scaling);

		var position = TrayFlyoutPlacement.Place(bounds, workingArea, Flyout, scaling);

		position.Should().Be(Scaled(1856 - 12 - 360, 1080 - 12 - 500, scaling));
	}

	[Theory]
	[InlineData(1.0)]
	[InlineData(1.5)]
	[InlineData(2.0)]
	public void TaskbarHidingItself_PutsTheFlyoutAtTheBottomRight(double scaling)
	{
		var bounds = Scaled(0, 0, 1920, 1080, scaling);

		var position = TrayFlyoutPlacement.Place(bounds, bounds, Flyout, scaling);

		position.Should().Be(Scaled(1920 - 12 - 360, 1080 - 12 - 500, scaling));
	}

	/// <summary>
	/// Screen coordinates are shared by all monitors: one left of the primary one starts below zero,
	/// and each has a scaling of its own.
	/// </summary>
	[Fact]
	public void SecondScreen_UsesItsOwnCoordinatesAndScaling()
	{
		var bounds = new PixelRect(-3840, -200, 3840, 2160);
		var workingArea = new PixelRect(-3840, -200, 3840, 2088);

		var position = TrayFlyoutPlacement.Place(bounds, workingArea, Flyout, 2.0);

		position.Should().Be(new PixelPoint(-24 - 720, -200 + 2088 - 24 - 1000));
	}

	/// <summary>
	/// The size in device-independent pixels can have a fraction; the flyout keeps its whole height
	/// above the gap.
	/// </summary>
	[Fact]
	public void FractionalHeight_IsRoundedUp()
	{
		var position = TrayFlyoutPlacement.Place(
			new PixelRect(0, 0, 3840, 2160), new PixelRect(0, 0, 3840, 2088), new Size(360, 419.33), 1.5);

		position.Should().Be(new PixelPoint(3840 - 18 - 540, 2088 - 18 - 629));
	}

	[Fact]
	public void FlyoutTallerThanTheScreen_KeepsItsTopOnIt()
	{
		var position = TrayFlyoutPlacement.Place(
			new PixelRect(0, 0, 1280, 720), new PixelRect(0, 0, 1280, 672), new Size(360, 900), 1.0);

		position.Y.Should().Be(0);
	}

	private static PixelRect Scaled(int x, int y, int width, int height, double scaling) =>
		new((int)(x * scaling), (int)(y * scaling), (int)(width * scaling), (int)(height * scaling));

	private static PixelPoint Scaled(int x, int y, double scaling) =>
		new((int)(x * scaling), (int)(y * scaling));
}
