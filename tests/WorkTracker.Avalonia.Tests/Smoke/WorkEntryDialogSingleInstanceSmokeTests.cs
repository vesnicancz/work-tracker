using Avalonia.Controls;
using Avalonia.Threading;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Views;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The work entry form opens inside the main window. The global hotkey and the tray menu stay usable
/// while it is open, so a second request must bring the open form forward rather than replace it.
/// </summary>
public class WorkEntryDialogSingleInstanceSmokeTests
{
	private static (DialogService Service, Mock<IMainWindowAccessor> Accessor) CreateDialogService(Window? mainWindow)
	{
		var localization = new Mock<ILocalizationService>();
		localization.Setup(l => l[It.IsAny<string>()]).Returns((string key) => key);

		var services = new ServiceCollection();
		services.AddSingleton(Mock.Of<IWorkEntryEditOrchestrator>());
		services.AddSingleton(Mock.Of<IWorkSuggestionOrchestrator>());
		services.AddSingleton(Mock.Of<IDialogService>());
		services.AddSingleton(localization.Object);
		services.AddSingleton(TimeProvider.System);
		services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
		services.AddTransient<WorkEntryEditViewModel>();
		var provider = services.BuildServiceProvider();

		var accessor = new Mock<IMainWindowAccessor>();
		accessor.SetupGet(a => a.MainWindow).Returns(mainWindow);

		var service = new DialogService(
			provider.GetRequiredService<IServiceScopeFactory>(),
			accessor.Object,
			NullLogger<DialogService>.Instance);
		return (service, accessor);
	}

	[Fact]
	public Task NewEntryRequest_ShowsTheFormInTheMainWindowAndBringsItForward() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var (dialogService, accessor) = CreateDialogService(mainWindow);

		var result = dialogService.ShowNewWorkEntryDialogAsync("PROJ-1");

		try
		{
			var form = dialogService.OpenWorkEntryForm;
			form.Should().NotBeNull();
			mainWindow.DialogHost.IsOpen.Should().BeTrue();
			mainWindow.DialogHost.IsVisible.Should().BeTrue();
			mainWindow.DialogHost.Content.Should().BeSameAs(form);
			((WorkEntryEditViewModel)form!.DataContext!).TicketId.Should().Be("PROJ-1");
			accessor.Verify(a => a.BringForward(), Times.Once);
			result.IsCompleted.Should().BeFalse();

			((WorkEntryEditViewModel)form.DataContext!).CancelCommand.Execute(null);

			(await result).Should().BeFalse();
			mainWindow.DialogHost.IsOpen.Should().BeFalse();
			mainWindow.DialogHost.IsVisible.Should().BeFalse();
			dialogService.OpenWorkEntryForm.Should().BeNull();
		}
		finally
		{
			mainWindow.Close();
		}
	});

	[Fact]
	public Task SecondNewEntryRequest_WhileFormOpen_ReusesIt() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var (dialogService, accessor) = CreateDialogService(mainWindow);

		var first = dialogService.ShowNewWorkEntryDialogAsync();
		var openForm = dialogService.OpenWorkEntryForm;
		openForm.Should().NotBeNull();

		try
		{
			var second = dialogService.ShowNewWorkEntryDialogAsync();

			second.IsCompleted.Should().BeTrue();
			(await second).Should().BeFalse();
			first.IsCompleted.Should().BeFalse();
			dialogService.OpenWorkEntryForm.Should().BeSameAs(openForm);
			accessor.Verify(a => a.BringForward(), Times.Exactly(2));
		}
		finally
		{
			mainWindow.DialogHost.Close();
		}

		(await first).Should().BeFalse();
		mainWindow.Close();
	});

	[Fact]
	public Task NewEntryRequest_AfterFormClosed_OpensNewOne() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var (dialogService, _) = CreateDialogService(mainWindow);

		var first = dialogService.ShowNewWorkEntryDialogAsync();
		var firstForm = dialogService.OpenWorkEntryForm!;
		mainWindow.DialogHost.Close();
		await first;

		dialogService.OpenWorkEntryForm.Should().BeNull();

		var second = dialogService.ShowNewWorkEntryDialogAsync();
		try
		{
			dialogService.OpenWorkEntryForm.Should().NotBeNull().And.NotBeSameAs(firstForm);
		}
		finally
		{
			mainWindow.DialogHost.Close();
		}

		await second;
		mainWindow.Close();
	});

	[Fact]
	public Task Focus_ThatLandsBehindTheOpenForm_GoesBackIntoIt() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var (dialogService, _) = CreateDialogService(mainWindow);

		var result = dialogService.ShowNewWorkEntryDialogAsync();
		var form = dialogService.OpenWorkEntryForm!;

		try
		{
			mainWindow.FindControl<ListBox>("WorkEntriesList")!.Focus();
			Dispatcher.UIThread.RunJobs();

			form.IsKeyboardFocusWithin.Should().BeTrue();
		}
		finally
		{
			mainWindow.DialogHost.Close();
		}

		await result;
		mainWindow.Close();
	});

	[Fact]
	public Task NewEntryRequest_WhileAModalWindowIsOpen_IsRefused() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var modal = new Window();
		_ = modal.ShowDialog(mainWindow);
		var (dialogService, _) = CreateDialogService(mainWindow);

		try
		{
			(await dialogService.ShowNewWorkEntryDialogAsync()).Should().BeFalse();
			mainWindow.DialogHost.IsOpen.Should().BeFalse();
		}
		finally
		{
			modal.Close();
			mainWindow.Close();
		}
	});

	[Fact]
	public Task ClosingTheMainWindow_WithTheFormOpen_AnswersNotSaved() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var (dialogService, _) = CreateDialogService(mainWindow);

		var result = dialogService.ShowNewWorkEntryDialogAsync();
		mainWindow.Close();

		(await result).Should().BeFalse();
		dialogService.OpenWorkEntryForm.Should().BeNull();
	});

	[Fact]
	public Task NewEntryRequest_WithoutMainWindow_ReturnsFalse() => UiThread.Dispatch(async () =>
	{
		var (dialogService, _) = CreateDialogService(null);

		(await dialogService.ShowNewWorkEntryDialogAsync()).Should().BeFalse();
		dialogService.OpenWorkEntryForm.Should().BeNull();
	});
}
