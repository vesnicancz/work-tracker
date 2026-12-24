using System.Globalization;
using System.Runtime.InteropServices;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;

namespace WorkTracker.Avalonia.Tests.ViewModels;

public class AboutSettingsViewModelTests
{
	private static readonly AboutInfo Info =
		AboutInfo.Create("1.6.0", new Version(10, 0, 1), DesignPlatform.Windows, new Version(10, 0, 26100), "Microsoft Windows 10.0.26100", Architecture.X64);

	private static readonly DataLocations Locations = new(
		new DataLocation(@"C:\Users\jan\AppData\Local\WorkTracker", @"%LOCALAPPDATA%\WorkTracker"),
		new DataLocation(@"C:\Users\jan\AppData\Local\WorkTracker\worktracker.db", "worktracker.db"),
		new DataLocation(@"C:\Users\jan\AppData\Local\WorkTracker\logs", "logs"));

	private readonly Mock<IClipboardService> _clipboard = new();
	private readonly Mock<IFileManagerService> _fileManager = new();
	private readonly FakeTimeProvider _time = new();

	private AboutSettingsViewModel CreateViewModel(DataLocations? locations = null)
	{
		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l.GetFormattedString("VersionFormat", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => $"Version {args[0]}");
		localization.Setup(l => l.GetFormattedString("ReleaseNotesDescription", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => $"Changes in version {args[0]}");
		localization.SetupGet(l => l.CurrentCulture).Returns(CultureInfo.GetCultureInfo("cs"));
		_clipboard.Setup(c => c.SetTextAsync(It.IsAny<string>())).Returns(Task.CompletedTask);

		return new AboutSettingsViewModel(Info, locations ?? Locations, localization.Object,
			new ClipboardCopy(_clipboard.Object, _time, NullLogger.Instance), _fileManager.Object);
	}

	[Fact]
	public void Texts_AreTheVersionAndTheSystem()
	{
		var vm = CreateViewModel();

		vm.VersionText.Should().Be("Version 1.6.0");
		vm.SystemText.Should().Be(".NET 10.0.1 · Windows 11 (build 26100)");
	}

	[Fact]
	public void Links_AreTheGuideTheReleaseTheIssueAndTheRepository()
	{
		var vm = CreateViewModel();

		vm.UserGuideUri.Should().Be(AboutInfo.UserGuideUri);
		vm.ReleaseNotesUri.Should().Be(Info.ReleaseNotesUri);
		vm.ReleaseNotesText.Should().Be("Changes in version 1.6.0");
		vm.ReportBugUri.Should().Be(Info.ReportBugUri);
		vm.RepositoryUri.Should().Be(AboutInfo.RepositoryUri);
		vm.RepositoryName.Should().Be("github.com/vesnicancz/work-tracker");
	}

	[Fact]
	public void Reveal_ShowsThePathInTheFileManager()
	{
		var vm = CreateViewModel();

		vm.RevealCommand.Execute(Locations.Logs);

		_fileManager.Verify(f => f.Reveal(Locations.Logs.Path), Times.Once);
	}

	[Fact]
	public void DatabaseText_AddsTheSizeOfTheFile()
	{
		var file = Path.GetTempFileName();
		try
		{
			File.WriteAllBytes(file, new byte[(int)(2.4 * 1024 * 1024)]);
			var vm = CreateViewModel(Locations with { Database = new DataLocation(file, "worktracker.db") });

			vm.DatabaseText.Should().Be("worktracker.db · 2,4 MB");
		}
		finally
		{
			File.Delete(file);
		}
	}

	[Fact]
	public void DatabaseText_WithoutTheFile_IsThePathAlone()
	{
		var vm = CreateViewModel(Locations with { Database = new DataLocation(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), "worktracker.db") });

		vm.DatabaseText.Should().Be("worktracker.db");
	}

	[Fact]
	public void DatabaseText_OfADataSourceThatIsNoFile_IsNull()
	{
		var vm = CreateViewModel(Locations with { Database = null });

		vm.DatabaseText.Should().BeNull();
	}

	[Fact]
	public async Task Copy_PutsTheVersionLineOnTheClipboard_AndConfirmsItForTwoSeconds()
	{
		var vm = CreateViewModel();

		var copying = vm.CopyVersionInfoCommand.ExecuteAsync(null);

		_clipboard.Verify(c => c.SetTextAsync("WorkTracker 1.6.0 · .NET 10.0.1 · Windows 11 (build 26100)"), Times.Once);
		vm.VersionInfoCopy.IsCopied.Should().BeTrue();

		_time.Advance(ClipboardCopy.FeedbackDuration - TimeSpan.FromMilliseconds(1));
		vm.VersionInfoCopy.IsCopied.Should().BeTrue("the confirmation lasts two seconds");

		_time.Advance(TimeSpan.FromMilliseconds(1));
		await copying;
		vm.VersionInfoCopy.IsCopied.Should().BeFalse();
	}

	[Fact]
	public async Task SecondCopy_WhileConfirming_StartsTheTimeAgain()
	{
		var vm = CreateViewModel();
		var first = vm.CopyVersionInfoCommand.ExecuteAsync(null);
		_time.Advance(TimeSpan.FromSeconds(1.5));

		vm.CopyVersionInfoCommand.CanExecute(null).Should().BeTrue("the button stays enabled while it confirms");
		var second = vm.CopyVersionInfoCommand.ExecuteAsync(null);
		await first;
		_time.Advance(TimeSpan.FromSeconds(1.5));

		vm.VersionInfoCopy.IsCopied.Should().BeTrue("the second copy has its own two seconds");

		_time.Advance(TimeSpan.FromSeconds(0.5));
		await second;
		vm.VersionInfoCopy.IsCopied.Should().BeFalse();
	}

	[Fact]
	public async Task FailedCopy_SaysSoForTwoSeconds()
	{
		var vm = CreateViewModel();
		_clipboard.Setup(c => c.SetTextAsync(It.IsAny<string>())).ThrowsAsync(new InvalidOperationException("clipboard is busy"));

		var copying = vm.CopyVersionInfoCommand.ExecuteAsync(null);

		vm.VersionInfoCopy.IsFailed.Should().BeTrue();
		vm.VersionInfoCopy.IsCopied.Should().BeFalse();

		_time.Advance(ClipboardCopy.FeedbackDuration);
		await copying;
		vm.VersionInfoCopy.IsIdle.Should().BeTrue();
	}

	[Fact]
	public void RefreshTexts_RaisesTheTextsFromResources()
	{
		var vm = CreateViewModel();
		using var monitor = vm.Monitor();

		vm.RefreshTexts();

		monitor.Should().RaisePropertyChangeFor(x => x.VersionText);
		monitor.Should().RaisePropertyChangeFor(x => x.ReleaseNotesText);
		monitor.Should().RaisePropertyChangeFor(x => x.DatabaseText);
	}
}
