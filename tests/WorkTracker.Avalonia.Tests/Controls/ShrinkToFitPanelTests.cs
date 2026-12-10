using FluentAssertions;
using WorkTracker.Avalonia.Controls;

namespace WorkTracker.Avalonia.Tests.Controls;

public class ShrinkToFitPanelTests
{
	[Fact]
	public void Share_WhenAllFit_GivesEachItsWidth()
	{
		ShrinkToFitPanel.Share([60, 100], 400).Should().Equal(60, 100);
	}

	[Fact]
	public void Share_WhenTooWide_TakesFromTheWidestFirst()
	{
		ShrinkToFitPanel.Share([60, 200, 300], 300).Should().Equal(60, 120, 120);
	}

	[Fact]
	public void Share_WithoutRoom_GivesNothing()
	{
		ShrinkToFitPanel.Share([60, 100], -10).Should().Equal(0, 0);
	}
}
