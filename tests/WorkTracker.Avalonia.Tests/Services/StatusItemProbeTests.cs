using System.Diagnostics;
using FluentAssertions;

namespace WorkTracker.Avalonia.Tests.Services;

/// <summary>
/// The item in the macOS menu bar, through the real AppKit. AppKit takes it only on the main thread,
/// which the test host keeps for itself, so the probe runs it in a process of its own; a native crash
/// there fails this test with the probe's output instead of taking the test run down.
/// </summary>
public class StatusItemProbeTests
{
	private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

	[Fact]
	public async Task StatusItem_OnTheMainThread_ShowsItsImageTooltipFrameAndClick()
	{
		Assert.SkipUnless(OperatingSystem.IsMacOS(), "The menu bar item exists on macOS only.");

		var probe = Path.Combine(AppContext.BaseDirectory, "WorkTracker.Avalonia.MacOSProbe.dll");
		File.Exists(probe).Should().BeTrue($"the probe is built next to the tests, at {probe}");

		var startInfo = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
		{
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
		};
		startInfo.ArgumentList.Add(probe);

		using var process = Process.Start(startInfo)!;
		var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
		var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);

		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		timeout.CancelAfter(Timeout);
		try
		{
			await process.WaitForExitAsync(timeout.Token);
		}
		catch (OperationCanceledException)
		{
			process.Kill(entireProcessTree: true);
			throw new TimeoutException($"The probe did not finish within {Timeout.TotalSeconds:0} s.\n{await output}\n{await error}");
		}

		var report = $"exit code {process.ExitCode}\n--- output\n{await output}\n--- errors\n{await error}";
		process.ExitCode.Should().Be(0, report);
		(await output).Should().Contain("PASS", report);
	}
}
