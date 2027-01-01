using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Avalonia.Controls;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Domain.Services;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The overlap of a saved entry opens over the form it was saved from, which comes back on Cancel. Its
/// buttons stay in the window however many entries give way.
/// </summary>
public class OverlapResolutionSmokeTests
{
	private static readonly DateTime Day = new(2025, 1, 1);

	private static DialogService CreateDialogService(MainWindow mainWindow, ILocalizationService localization)
	{
		var services = new ServiceCollection();
		services.AddSingleton(Mock.Of<IWorkEntryEditOrchestrator>());
		services.AddSingleton(Mock.Of<IWorkSuggestionOrchestrator>());
		services.AddSingleton(Mock.Of<IDialogService>());
		services.AddSingleton(localization);
		services.AddSingleton(TimeProvider.System);
		services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
		services.AddTransient<WorkEntryEditViewModel>();
		var provider = services.BuildServiceProvider();

		var accessor = new Mock<IMainWindowAccessor>();
		accessor.SetupGet(a => a.MainWindow).Returns(mainWindow);
		return new DialogService(provider.GetRequiredService<IServiceScopeFactory>(), accessor.Object, NullLogger<DialogService>.Instance);
	}

	private static Task<bool> ShowOverlap(DialogService dialogService) => dialogService.ShowOverlapResolutionAsync(
		new OverlapNewEntry("NEW-1", null, Day.AddHours(10), Day.AddHours(11)),
		new OverlapResolutionPlan
		{
			Adjustments = [new OverlapAdjustment(2, "OLD-1", "Review", OverlapAdjustmentKind.TrimEnd, Day.AddHours(9), Day.AddHours(10.5), null, Day.AddHours(10))]
		},
		DayOverview.Empty,
		Day.AddHours(16));

	private static OverlapResolutionViewModel ShownViewModel(MainWindow mainWindow) =>
		(OverlapResolutionViewModel)mainWindow.DialogHost.Content.Should().BeOfType<OverlapResolutionView>().Subject.DataContext!;

	private static OverlapResolutionView ShowRows(MainWindow mainWindow, int count)
	{
		var plan = new OverlapResolutionPlan
		{
			Adjustments = Enumerable.Range(0, count)
				.Select(i => new OverlapAdjustment(i + 2, $"OLD-{i}", "Review", OverlapAdjustmentKind.Delete, Day.AddHours(8 + i), Day.AddHours(9 + i), null, null))
				.ToList()
		};
		var view = new OverlapResolutionView
		{
			DataContext = new OverlapResolutionViewModel(
				new OverlapNewEntry("NEW-1", null, Day.AddHours(8), Day.AddHours(8 + count)), plan, _ => 0, Day.AddHours(23),
				new LocalizationService(CultureInfo.GetCultureInfo("en"), PlatformDesign.Current))
		};
		_ = mainWindow.DialogHost.ShowAsync(view);
		Settle(mainWindow);
		return view;
	}

	private static void Settle(MainWindow mainWindow)
	{
		Dispatcher.UIThread.RunJobs();
		mainWindow.UpdateLayout();
	}

	[Theory]
	[InlineData(720)]
	[InlineData(650)]
	[InlineData(520)]
	public Task ManyRows_ScrollAboveTheButtons_AlsoByTheKeyboard(double windowHeight) => UiThread.Dispatch(() =>
	{
		var mainWindow = new MainWindow { Height = windowHeight };
		mainWindow.Show();

		try
		{
			var view = ShowRows(mainWindow, 12);

			var buttons = view.GetVisualDescendants().OfType<Button>()
				.Where(button => button.Classes.Contains("dialogButton") && button.IsEffectivelyVisible).ToList();
			Assert.Equal(2, buttons.Count);
			Assert.All(buttons, button =>
			{
				var bottom = button.TranslatePoint(new Point(0, button.Bounds.Height), mainWindow)!.Value.Y;
				Assert.InRange(bottom, 0, mainWindow.Bounds.Height);
			});

			var scroller = view.FindControl<ScrollViewer>("RowsScroller")!;
			Assert.True(scroller.Extent.Height > scroller.Viewport.Height);

			// The focus is on a button, the rows take none
			Assert.IsType<Button>(mainWindow.FocusManager!.GetFocusedElement());
			mainWindow.KeyPress(Key.End, RawInputModifiers.None, PhysicalKey.End, null);
			Settle(mainWindow);
			Assert.Equal(scroller.Extent.Height - scroller.Viewport.Height, scroller.Offset.Y, 0.5);
		}
		finally
		{
			mainWindow.DialogHost.CloseAll();
			mainWindow.Close();
		}
	});

	[Fact]
	public Task FewRows_AreAllShown_AndTheDialogIsNoTallerThanThem() => UiThread.Dispatch(() =>
	{
		var mainWindow = new MainWindow { Height = 720 };
		mainWindow.Show();

		try
		{
			var view = ShowRows(mainWindow, 2);

			var scroller = view.FindControl<ScrollViewer>("RowsScroller")!;
			Assert.Equal(scroller.Extent.Height, scroller.Viewport.Height, 0.5);
			Assert.Equal(scroller.GetVisualDescendants().OfType<ItemsControl>().Single().Bounds.Height, scroller.Bounds.Height, 0.5);
			Assert.True(view.Bounds.Height < mainWindow.Bounds.Height - 100);
		}
		finally
		{
			mainWindow.DialogHost.CloseAll();
			mainWindow.Close();
		}
	});

	/// <summary>
	/// The label in a bar and the icon in a tile are readable on every color of the palette, also after
	/// the variant changes under an open dialog.
	/// </summary>
	[Theory]
	[InlineData("Windows")]
	[InlineData("MacOS")]
	public Task LabelsAndIcons_AreReadableOnTheirFill_InBothVariants(string look) => UiThread.Dispatch(() =>
	{
		int[] categories = [-1, 0, 1, 2, 3, 4, 5];
		var bars = categories.Select(category => new OverlapBar(0, 1, category, "OLD-1", OverlapBarKind.Entry))
			.Append(new OverlapBar(0, 1, 0, "NEW-1", OverlapBarKind.New)).ToList();
		var timeline = new OverlapTimeline { Bars = bars, Width = 200 };
		var tiles = categories.Select(category => new CategorySwatch { CategoryIndex = category, Symbol = "delete", Width = 24, Height = 24 }).ToList();
		var panel = new StackPanel { Children = { timeline } };
		panel.Children.AddRange(tiles);
		var tokens = new Uri($"avares://WorkTracker.Avalonia/Resources/Platforms/{look}/Tokens.axaml");
		var window = new Window { Content = panel };
		window.Resources.MergedDictionaries.Add(new ResourceInclude(tokens) { Source = tokens });
		window.Show();

		try
		{
			foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark, ThemeVariant.Light })
			{
				window.RequestedThemeVariant = variant;
				window.UpdateLayout();

				var labels = Drawn(timeline.Render).OfType<GlyphRunDrawing>().Select(label => label.Foreground).ToList();
				var fills = Drawn(timeline.Render).OfType<GeometryDrawing>().Select(bar => bar.Brush).ToList();
				Assert.Equal(bars.Count, labels.Count);
				Assert.All(fills.Zip(labels), pair => AssertReadable(pair.First, pair.Second));

				Assert.All(tiles, tile =>
				{
					var drawn = Drawn(tile.Render).OfType<GeometryDrawing>().ToList();
					Assert.Equal(2, drawn.Count);
					AssertReadable(drawn[0].Brush, drawn[1].Pen?.Brush);
				});
			}
		}
		finally
		{
			window.Close();
		}
	});

	private static void AssertReadable(IBrush? fill, IBrush? label)
	{
		var contrast = AccentPalette.Contrast(Assert.IsAssignableFrom<ISolidColorBrush>(fill).Color, Assert.IsAssignableFrom<ISolidColorBrush>(label).Color);
		Assert.True(contrast >= 4.5, $"{label} on {fill} has a contrast of {contrast:0.0}");
	}

	private static List<Drawing> Drawn(Action<DrawingContext> render)
	{
		var group = new DrawingGroup();
		using (var context = group.Open())
		{
			render(context);
		}

		return Flatten(group).ToList();

		static IEnumerable<Drawing> Flatten(Drawing drawing) =>
			drawing is DrawingGroup inner ? inner.Children.SelectMany(Flatten) : [drawing];
	}

	[Fact]
	public Task Cancel_ReturnsToTheFormItWasSavedFrom() => UiThread.Dispatch(async () =>
	{
		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
		localization.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>())).Returns((string key, object[] _) => key);
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var dialogService = CreateDialogService(mainWindow, localization.Object);

		var formClosed = dialogService.ShowNewWorkEntryDialogAsync();
		var form = dialogService.OpenWorkEntryForm;

		try
		{
			var answer = ShowOverlap(dialogService);

			ShownViewModel(mainWindow).CancelCommand.Execute(null);

			(await answer).Should().BeFalse();
			mainWindow.DialogHost.Content.Should().BeSameAs(form);
			formClosed.IsCompleted.Should().BeFalse();
		}
		finally
		{
			mainWindow.DialogHost.CloseAll();
		}

		(await formClosed).Should().BeFalse();
		mainWindow.Close();
	});

	[Fact]
	public Task Confirm_WithoutAForm_ClosesTheDialog() => UiThread.Dispatch(async () =>
	{
		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);
		localization.Setup(l => l.GetFormattedString(It.IsAny<string>(), It.IsAny<object[]>())).Returns((string key, object[] _) => key);
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var dialogService = CreateDialogService(mainWindow, localization.Object);

		try
		{
			var answer = ShowOverlap(dialogService);
			mainWindow.DialogHost.IsOpen.Should().BeTrue();

			ShownViewModel(mainWindow).ConfirmCommand.Execute(null);

			(await answer).Should().BeTrue();
			mainWindow.DialogHost.IsOpen.Should().BeFalse();
		}
		finally
		{
			mainWindow.Close();
		}
	});
}
