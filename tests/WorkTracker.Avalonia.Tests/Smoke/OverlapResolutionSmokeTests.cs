using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Domain.Services;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The overlap of a saved entry opens over the form it was saved from, which comes back on Cancel.
/// </summary>
public class OverlapResolutionSmokeTests
{
	private static readonly DateTime Day = new(2025, 1, 1);

	private static DialogService CreateDialogService(MainWindow mainWindow, ILocalizationService localization)
	{
		var services = new ServiceCollection();
		services.AddSingleton(Mock.Of<IWorkEntryEditOrchestrator>());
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
