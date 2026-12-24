using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.Tests.ViewModels;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The options over the table stay on one row inside the window, also with the longest period: a week
/// that begins in one year and ends in the next.
/// </summary>
[Collection("LocalizationTests")]
public class SubmitWorklogLayoutSmokeTests
{
	private static readonly DateTime WeekAcrossYears = new(2025, 12, 30);

	private static Task WithForm(string language, Func<SubmitWorklogViewModel, Task> body) => UiThread.Dispatch(async () =>
	{
		var originalInstance = LocalizationService.Instance;
		var localization = new LocalizationService(CultureInfo.GetCultureInfo(language), PlatformDesign.Current);
		LocalizationService.SetInstance(localization);
		localization.ApplyLanguage(language);

		try
		{
			var viewModel = new SubmitWorklogViewModelHarness { Localization = localization }.CreateViewModel();
			await viewModel.InitializeAsync(WeekAcrossYears, true);
			await body(viewModel);
		}
		finally
		{
			LocalizationService.SetInstance(originalInstance ?? new LocalizationService(CultureInfo.CurrentUICulture));
		}
	});

	/// <summary>
	/// The headless platform has no real fonts: every character is as wide as the font size, twice the
	/// average of a real one. At half the size the texts take about the room they take on the screen.
	/// </summary>
	private static void UseRealisticTextWidths(Window window, double fontSize) =>
		window.Styles.Add(new Style(selector => selector.OfType<Grid>().Class("submitOptions").Descendant().Is<TextBlock>())
		{
			Setters = { new Setter(TextBlock.FontSizeProperty, fontSize / 2) }
		});

	private static void AssertOptionsInside(Window window)
	{
		Dispatcher.UIThread.RunJobs();
		window.UpdateLayout();

		var provider = window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.Name == "ProviderComboBox");
		var left = provider.TranslatePoint(new Point(0, 0), window)!.Value.X;
		Assert.InRange(left + provider.Bounds.Width, 0, window.Bounds.Width);
		Assert.True(provider.Bounds.Width >= 80, $"The provider box is only {provider.Bounds.Width} wide");
	}

	[Theory]
	[InlineData("cs")]
	[InlineData("en")]
	public Task WeekAcrossTwoYears_KeepsTheProviderInsideTheWindow_AtTheDefaultAndTheMinimumWidth(string language) => WithForm(language, viewModel =>
	{
		var window = new SubmitWorklogWindow { DataContext = viewModel };
		UseRealisticTextWidths(window, fontSize: 14);
		window.Show();

		try
		{
			AssertOptionsInside(window);

			window.Width = window.MinWidth;
			AssertOptionsInside(window);
			Assert.Equal(window.MinWidth, window.Bounds.Width);
		}
		finally
		{
			window.Close();
		}

		return Task.CompletedTask;
	});

	/// <summary>
	/// The sheet of macOS is wider than the smallest main window, and gives way to it.
	/// </summary>
	[Fact]
	public Task Sheet_InTheSmallestMainWindow_KeepsTheProviderInside() => WithForm("cs", viewModel =>
	{
		var window = new MainWindow();
		window.Width = window.MinWidth;
		if (PlatformDesign.Current != DesignPlatform.MacOS)
		{
			var styles = new Uri("avares://WorkTracker.Avalonia/Resources/Platforms/MacOS/Styles.axaml");
			window.Styles.Add(new StyleInclude(styles) { Source = styles });
		}

		UseRealisticTextWidths(window, fontSize: 12);
		window.Show();

		try
		{
			_ = window.DialogHost.ShowAsync(new SubmitWorklogForm { DataContext = viewModel });

			AssertOptionsInside(window);
		}
		finally
		{
			window.DialogHost.CloseAll();
			window.Close();
		}

		return Task.CompletedTask;
	});
}
