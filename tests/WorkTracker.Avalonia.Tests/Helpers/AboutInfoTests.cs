using System.Runtime.InteropServices;
using FluentAssertions;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Helpers;

public class AboutInfoTests
{
	[Theory]
	[InlineData(26300, Architecture.X64, "Windows 11 (build 26300)")]
	[InlineData(22000, Architecture.X64, "Windows 11 (build 22000)")]
	[InlineData(19045, Architecture.X64, "Windows 10 (build 19045)")]
	[InlineData(26100, Architecture.Arm64, "Windows 11 (build 26100, arm64)")]
	public void Windows_IsNamedByItsBuild_AsItStillReportsVersion10(int build, Architecture architecture, string expected)
	{
		var description = AboutInfo.DescribeOperatingSystem(
			DesignPlatform.Windows, new Version(10, 0, build), $"Microsoft Windows 10.0.{build}", architecture);

		description.Should().Be(expected);
	}

	[Theory]
	[InlineData("26.1.0", Architecture.Arm64, "macOS 26.1 (Apple silicon)")]
	[InlineData("15.3.2", Architecture.Arm64, "macOS 15.3.2 (Apple silicon)")]
	[InlineData("14.7", Architecture.X64, "macOS 14.7 (Intel)")]
	public void MacOS_IsItsVersionAndKindOfProcessor(string version, Architecture architecture, string expected)
	{
		var description = AboutInfo.DescribeOperatingSystem(
			DesignPlatform.MacOS, Version.Parse(version), $"macOS {version}", architecture);

		description.Should().Be(expected);
	}

	[Theory]
	[InlineData("Ubuntu 24.04.1 LTS", Architecture.X64, "Ubuntu 24.04.1 LTS")]
	[InlineData("Fedora Linux 41 (Workstation Edition)", Architecture.Arm64, "Fedora Linux 41 (Workstation Edition) (arm64)")]
	[InlineData("  ", Architecture.X64, "Linux")]
	public void Linux_IsTheDistributionDotNetReports(string osDescription, Architecture architecture, string expected)
	{
		var description = AboutInfo.DescribeOperatingSystem(DesignPlatform.Linux, new Version(6, 8, 0), osDescription, architecture);

		description.Should().Be(expected);
	}

	[Fact]
	public void SystemLine_IsTheRuntimeAndTheSystem()
	{
		var info = AboutInfo.Create("1.6.0", new Version(10, 0, 1), DesignPlatform.MacOS, new Version(26, 1, 0), "macOS 26.1.0", Architecture.Arm64);

		info.SystemLine.Should().Be(".NET 10.0.1 · macOS 26.1 (Apple silicon)");
	}

	[Fact]
	public void CopyLine_HasTheApplicationVersionRuntimeAndSystemOnOneLine()
	{
		var info = AboutInfo.Create("1.6.0", new Version(10, 0, 1), DesignPlatform.Windows, new Version(10, 0, 26100), "Microsoft Windows 10.0.26100", Architecture.X64);

		info.CopyLine.Should().Be("WorkTracker 1.6.0 · .NET 10.0.1 · Windows 11 (build 26100)");
	}

	[Fact]
	public void UserGuide_IsTheGuideOnTheDefaultBranchOfTheRepository()
	{
		AboutInfo.UserGuideUri.Should().Be(new Uri("https://github.com/vesnicancz/work-tracker/blob/master/docs/user-guide.md"));
	}

	[Fact]
	public void ReleaseNotes_AreTheReleaseOfTheTagOfTheVersion()
	{
		var info = AboutInfo.Create("2.0.0-beta.4", new Version(10, 0, 1), DesignPlatform.Windows, new Version(10, 0, 26100), "Microsoft Windows 10.0.26100", Architecture.X64);

		info.ReleaseNotesUri.Should().Be(new Uri("https://github.com/vesnicancz/work-tracker/releases/tag/v2.0.0-beta.4"));
	}

	[Fact]
	public void ReportBug_OpensANewIssueWithTheCopyLineUnderRoomForTheDescription()
	{
		var info = AboutInfo.Create("1.6.0", new Version(10, 0, 1), DesignPlatform.Windows, new Version(10, 0, 26100), "Microsoft Windows 10.0.26100", Architecture.X64);

		var uri = info.ReportBugUri;

		uri.GetLeftPart(UriPartial.Path).Should().Be("https://github.com/vesnicancz/work-tracker/issues/new");
		uri.Query.Should().StartWith("?body=");
		Uri.UnescapeDataString(uri.Query["?body=".Length..]).Should().Be("\n\n---\nWorkTracker 1.6.0 · .NET 10.0.1 · Windows 11 (build 26100)");
	}

	[Fact]
	public void Copyright_WritesTheSignInPlaceOfTheWords()
	{
		AboutInfo.FormatCopyright("Copyright (c) 2026 Petr Musil", string.Empty).Should().Be("© 2026 Petr Musil");
	}

	[Fact]
	public void Copyright_LeavesTheAuthorToTheLink()
	{
		AboutInfo.FormatCopyright("Copyright (c) 2026-2027 Petr Musil", "Petr Musil").Should().Be("© 2026-2027");
	}

	[Fact]
	public void Copyright_IsTheOneOfTheBuild()
	{
		AboutInfo.Author.Should().Be("Petr Musil");
		AboutInfo.Copyright.Should().Be($"© 2026-{DateTime.UtcNow.Year}");
	}

	[Fact]
	public void LicenseText_IsTheLicenseOfTheRepository()
	{
		AboutInfo.LicenseText.Should().StartWith("MIT License").And.Contain("Permission is hereby granted");
	}
}
