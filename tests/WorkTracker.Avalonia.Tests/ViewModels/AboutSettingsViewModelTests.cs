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

	private readonly Mock<IClipboardService> _clipboard = new();
	private readonly FakeTimeProvider _time = new();

	private AboutSettingsViewModel CreateViewModel()
	{
		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l.GetFormattedString("VersionFormat", It.IsAny<object[]>()))
			.Returns((string _, object[] args) => $"Version {args[0]}");
		_clipboard.Setup(c => c.SetTextAsync(It.IsAny<string>())).Returns(Task.CompletedTask);

		return new AboutSettingsViewModel(Info, localization.Object, new ClipboardCopy(_clipboard.Object, _time, NullLogger.Instance));
	}

	[Fact]
	public void Texts_AreTheVersionAndTheSystem()
	{
		var vm = CreateViewModel();

		vm.VersionText.Should().Be("Version 1.6.0");
		vm.SystemText.Should().Be(".NET 10.0.1 · Windows 11 (build 26100)");
		vm.VersionAndSystemText.Should().Be("Version 1.6.0 · .NET 10.0.1 · Windows 11 (build 26100)");
		vm.UserGuideUri.Should().Be(AboutInfo.UserGuideUri);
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
	public void RefreshTexts_RaisesTheVersionLine()
	{
		var vm = CreateViewModel();
		using var monitor = vm.Monitor();

		vm.RefreshTexts();

		monitor.Should().RaisePropertyChangeFor(x => x.VersionText);
		monitor.Should().RaisePropertyChangeFor(x => x.VersionAndSystemText);
	}
}
