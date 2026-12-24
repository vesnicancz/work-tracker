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

	private static readonly Size Panel = new(340, 500);

	/// <summary>
	/// A 1512×982 MacBook screen: the menu bar is 24 points tall and the working area starts below it.
	/// </summary>
	private static readonly PixelRect MacScreenWorkingArea = new(0, 24, 1512, 958);

	[Fact]
	public void PlaceBelow_CentresThePanelOnTheItemJustBelowTheMenuBar()
	{
		var item = new PixelRect(1200, 0, 30, 24);

		var position = TrayFlyoutPlacement.PlaceBelow(item, MacScreenWorkingArea, Panel.Width);

		position.Should().Be(new PixelPoint(1200 + 15 - 170, 24 + 4));
	}

	[Fact]
	public void PlaceBelow_ItemNearTheRightEdge_KeepsThePanelInsideTheScreen()
	{
		var item = new PixelRect(1480, 0, 24, 24);

		var position = TrayFlyoutPlacement.PlaceBelow(item, MacScreenWorkingArea, Panel.Width);

		position.Should().Be(new PixelPoint(1512 - 12 - 340, 28));
	}

	[Fact]
	public void PlaceBelow_ItemNearTheLeftEdge_KeepsThePanelInsideTheScreen()
	{
		var item = new PixelRect(20, 0, 24, 24);

		var position = TrayFlyoutPlacement.PlaceBelow(item, MacScreenWorkingArea, Panel.Width);

		position.X.Should().Be(12);
	}

	/// <summary>
	/// A menu bar that hides itself leaves the working area the whole screen; the panel still goes
	/// below the item, which is where the menu bar shows.
	/// </summary>
	[Fact]
	public void PlaceBelow_MenuBarHidingItself_GoesBelowTheItem()
	{
		var item = new PixelRect(1200, 0, 30, 24);

		var position = TrayFlyoutPlacement.PlaceBelow(item, new PixelRect(0, 0, 1512, 982), Panel.Width);

		position.Y.Should().Be(28);
	}

	/// <summary>
	/// A second screen above the primary one has negative coordinates, and its own menu bar.
	/// </summary>
	[Fact]
	public void PlaceBelow_ItemOnAScreenAboveThePrimaryOne_UsesThatScreen()
	{
		var item = new PixelRect(1500, -1440, 30, 24);
		var workingArea = new PixelRect(-500, -1416, 2560, 1416);

		var position = TrayFlyoutPlacement.PlaceBelow(item, workingArea, Panel.Width);

		position.Should().Be(new PixelPoint(1500 + 15 - 170, -1416 + 4));
	}

	/// <summary>
	/// Cocoa counts from the bottom of the primary screen upwards, Avalonia from its top downwards.
	/// </summary>
	[Fact]
	public void FromCocoaScreen_ItemInTheMenuBarOfThePrimaryScreen_IsAtTheTop()
	{
		var rect = TrayFlyoutPlacement.FromCocoaScreen(1200, 958, 30, 24, 982);

		rect.Should().Be(new PixelRect(1200, 0, 30, 24));
	}

	[Fact]
	public void FromCocoaScreen_ScreenAboveThePrimaryOne_IsAboveZero()
	{
		var rect = TrayFlyoutPlacement.FromCocoaScreen(2000, 982 + 1440 - 24, 30, 24, 982);

		rect.Should().Be(new PixelRect(2000, -1440, 30, 24));
	}

	[Fact]
	public void FromCocoaScreen_RoundsFractionalPoints()
	{
		var rect = TrayFlyoutPlacement.FromCocoaScreen(1200.4, 957.6, 30.4, 24, 982);

		rect.Should().Be(new PixelRect(1200, 0, 30, 24));
	}

	private static PixelRect Scaled(int x, int y, int width, int height, double scaling) =>
		new((int)(x * scaling), (int)(y * scaling), (int)(width * scaling), (int)(height * scaling));

	private static PixelPoint Scaled(int x, int y, double scaling) =>
		new((int)(x * scaling), (int)(y * scaling));
}
