using Avalonia.Controls;
using Avalonia.Threading;
using FluentAssertions;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The icon before the title of a window: the application's own, or the symbol of what the window is for.
/// </summary>
public class WindowTitleBarSmokeTests
{
	private static void InWindow(WindowTitleBar bar, Action<Image, Icon> body)
	{
		var window = new Window { Content = bar };
		window.Show();
		Dispatcher.UIThread.RunJobs();

		try
		{
			body(bar.FindControl<Image>("AppIcon")!, bar.FindControl<Icon>("SymbolIcon")!);
		}
		finally
		{
			window.Close();
		}
	}

	[Fact]
	public Task WithoutASymbol_ShowsTheApplicationIcon() => UiThread.Dispatch(() =>
		InWindow(new WindowTitleBar { Title = "WorkTracker", ShowIcon = true }, (appIcon, symbol) =>
		{
			appIcon.IsVisible.Should().BeTrue();
			appIcon.Source.Should().BeSameAs(AppIconProvider.AppImage).And.NotBeNull();
			symbol.IsVisible.Should().BeFalse();
		}));

	[Fact]
	public Task WithASymbol_ShowsTheSymbol() => UiThread.Dispatch(() =>
		InWindow(new WindowTitleBar { Title = "Submit", ShowIcon = true, IconSymbol = "cloud-upload" }, (appIcon, symbol) =>
		{
			appIcon.IsVisible.Should().BeFalse();
			symbol.IsVisible.Should().BeTrue();
		}));

	[Fact]
	public Task WithoutShowIcon_ShowsNoIcon() => UiThread.Dispatch(() =>
		InWindow(new WindowTitleBar { Title = "Settings" }, (appIcon, symbol) =>
		{
			appIcon.IsVisible.Should().BeFalse();
			symbol.IsVisible.Should().BeFalse();
		}));
}
