using System.Globalization;
using FluentAssertions;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class DataLocationsTests
{
	private const string LocalAppData = @"C:\Users\jan\AppData\Local";
	private const string WindowsHome = @"C:\Users\jan";
	private const string WindowsData = @"C:\Users\jan\AppData\Local\WorkTracker";
	private const string MacHome = "/Users/jan";
	private const string MacData = "/Users/jan/Library/Application Support/WorkTracker";

	[Fact]
	public void Windows_WritesTheDataFolderFromLocalAppData_AndWhatLiesInItByItsName()
	{
		var locations = DataLocations.Create(WindowsData, $@"{WindowsData}\worktracker.db", $@"{WindowsData}\logs",
			DesignPlatform.Windows, LocalAppData, WindowsHome);

		locations.DataFolder.Should().Be(new DataLocation(WindowsData, @"%LOCALAPPDATA%\WorkTracker"));
		locations.Database.Should().Be(new DataLocation($@"{WindowsData}\worktracker.db", "worktracker.db"));
		locations.Logs.Should().Be(new DataLocation($@"{WindowsData}\logs", "logs"));
	}

	[Fact]
	public void Windows_ComparesWithoutCase_AsItsFileSystem()
	{
		var locations = DataLocations.Create(WindowsData, @"c:\users\jan\appdata\local\worktracker\worktracker.db", $@"{WindowsData}\logs",
			DesignPlatform.Windows, LocalAppData, WindowsHome);

		locations.Database!.Display.Should().Be("worktracker.db");
	}

	[Fact]
	public void Windows_DatabaseElsewhere_IsWrittenWhole()
	{
		var locations = DataLocations.Create(WindowsData, @"D:\Data\work.db", $@"{WindowsData}\logs",
			DesignPlatform.Windows, LocalAppData, WindowsHome);

		locations.Database!.Display.Should().Be(@"D:\Data\work.db");
	}

	[Fact]
	public void Windows_AFolderOnlyStartingLikeTheDataFolder_IsNotInIt()
	{
		var locations = DataLocations.Create(WindowsData, @"C:\Users\jan\AppData\Local\WorkTrackerOld\worktracker.db", $@"{WindowsData}\logs",
			DesignPlatform.Windows, LocalAppData, WindowsHome);

		locations.Database!.Display.Should().Be(@"%LOCALAPPDATA%\WorkTrackerOld\worktracker.db");
	}

	[Theory]
	[InlineData(DesignPlatform.MacOS)]
	[InlineData(DesignPlatform.Linux)]
	public void ElsewhereTheHomeFolderIsTilde_AndEveryPathWhole(DesignPlatform platform)
	{
		var locations = DataLocations.Create(MacData, $"{MacData}/worktracker.db", $"{MacData}/logs", platform, "/unused", MacHome);

		locations.DataFolder.Display.Should().Be("~/Library/Application Support/WorkTracker");
		locations.Database!.Display.Should().Be("~/Library/Application Support/WorkTracker/worktracker.db");
		locations.Logs.Display.Should().Be("~/Library/Application Support/WorkTracker/logs");
	}

	[Fact]
	public void DataSourceThatIsNoFile_HasNoDatabaseRow()
	{
		var locations = DataLocations.Create(MacData, null, $"{MacData}/logs", DesignPlatform.MacOS, "/unused", MacHome);

		locations.Database.Should().BeNull();
	}

	[Theory]
	[InlineData(0, "1 kB")]
	[InlineData(300, "1 kB")]
	[InlineData(258_048, "252 kB")]
	[InlineData(2_516_582, "2,4 MB")]
	[InlineData(3_221_225_472, "3,0 GB")]
	public void FormatSize_RoundsAsTheFileManagers(long bytes, string expected)
	{
		DataLocations.FormatSize(bytes, CultureInfo.GetCultureInfo("cs")).Should().Be(expected);
	}
}
