using FluentAssertions;

namespace WorkTracker.Application.Tests;

public class DatabaseLocationTests
{
	[Theory]
	[InlineData(":memory:")]
	[InlineData("file:worktracker.db?mode=ro")]
	[InlineData("FILE:worktracker.db")]
	public void SpecialDataSource_HasNoFile(string dataSource)
	{
		new DatabaseLocation(dataSource).FilePath.Should().BeNull();
	}

	[Fact]
	public void Path_IsTheFile()
	{
		var path = Path.Combine(Path.GetTempPath(), "worktracker.db");

		new DatabaseLocation(path).FilePath.Should().Be(path);
	}
}
