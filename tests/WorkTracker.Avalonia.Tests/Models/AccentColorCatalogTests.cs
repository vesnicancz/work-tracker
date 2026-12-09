using FluentAssertions;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia.Tests.Models;

public class AccentColorCatalogTests
{
	[Fact]
	public void AllNames_StartsWithSystem_AndListsEveryColor()
	{
		AccentColorCatalog.AllNames.First().Should().Be(AccentColorCatalog.System);
		AccentColorCatalog.AllNames.Skip(1).Should().Equal(AccentColorCatalog.Colors.Select(c => c.Name));
	}

	[Fact]
	public void Colors_HaveUniqueNames_AndOpaqueRgbValues()
	{
		AccentColorCatalog.Colors.Select(c => c.Name).Should().OnlyHaveUniqueItems();
		AccentColorCatalog.Colors.Should().OnlyContain(c => c.Rgb <= 0xFFFFFF);
	}

	[Theory]
	[InlineData("System", "System")]
	[InlineData("Blue", "Blue")]
	[InlineData("Graphite", "Graphite")]
	[InlineData("Chartreuse", "System")]
	[InlineData("blue", "System")]
	[InlineData("", "System")]
	[InlineData(null, "System")]
	public void Normalize_KeepsKnownNames_AndTreatsEverythingElseAsSystem(string? name, string expected)
	{
		AccentColorCatalog.Normalize(name).Should().Be(expected);
	}

	[Fact]
	public void FindRgb_KnownName_GivesItsColor()
	{
		AccentColorCatalog.FindRgb("Blue").Should().Be(0x007AFF);
	}

	[Theory]
	[InlineData("System")]
	[InlineData("Chartreuse")]
	[InlineData("")]
	[InlineData(null)]
	public void FindRgb_SystemUnknownOrMissing_GivesNull(string? name)
	{
		AccentColorCatalog.FindRgb(name).Should().BeNull();
	}
}
