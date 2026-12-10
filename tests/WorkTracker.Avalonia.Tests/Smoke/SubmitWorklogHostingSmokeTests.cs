using Avalonia.Controls;
using Avalonia.Threading;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Application.DTOs;
using WorkTracker.Avalonia.Services;
using WorkTracker.Plugin.Abstractions;
using WorkTracker.Avalonia.Tests.ViewModels;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// The submit form is a sheet in the main window on macOS and a modal window over it elsewhere.
/// Either way the main window comes forward first, and Settings, which can replace the plugin being
/// uploaded to, stay closed while it is open.
/// </summary>
public class SubmitWorklogHostingSmokeTests
{
	private static (DialogService Service, Mock<IMainWindowAccessor> Accessor) CreateDialogService(MainWindow mainWindow, SubmitWorklogViewModelHarness? harness = null)
	{
		harness ??= new SubmitWorklogViewModelHarness();
		var services = new ServiceCollection();
		services.AddTransient(_ => harness.CreateViewModel());
		var provider = services.BuildServiceProvider();

		var accessor = new Mock<IMainWindowAccessor>();
		accessor.SetupGet(a => a.MainWindow).Returns(mainWindow);

		return (new DialogService(provider.GetRequiredService<IServiceScopeFactory>(), accessor.Object, NullLogger<DialogService>.Instance), accessor);
	}

	private static SubmitWorklogViewModel OpenViewModel(MainWindow mainWindow)
	{
		if (PlatformDesign.Current == DesignPlatform.MacOS)
		{
			mainWindow.DialogHost.IsOpen.Should().BeTrue();
			mainWindow.DialogHost.Classes.Should().Contain("wide");
			return (SubmitWorklogViewModel)mainWindow.DialogHost.Content.Should().BeOfType<SubmitWorklogForm>().Subject.DataContext!;
		}

		mainWindow.DialogHost.IsOpen.Should().BeFalse();
		var window = mainWindow.OwnedWindows.Should().ContainSingle().Which.Should().BeOfType<SubmitWorklogWindow>().Subject;
		window.IsVisible.Should().BeTrue();
		return (SubmitWorklogViewModel)window.DataContext!;
	}

	[Fact]
	public Task SubmitRequest_ShowsTheFormForThePlatform_AndCloseClosesIt() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var (dialogService, accessor) = CreateDialogService(mainWindow);

		var shown = dialogService.ShowSubmitWorklogDialogAsync(SubmitWorklogViewModelHarness.LocalNow.Date);
		Dispatcher.UIThread.RunJobs();

		try
		{
			var viewModel = OpenViewModel(mainWindow);
			accessor.Verify(a => a.BringForward(), Times.Once);
			shown.IsCompleted.Should().BeFalse();

			viewModel.CancelCommand.Execute(null);
			await shown;

			mainWindow.DialogHost.IsOpen.Should().BeFalse();
			mainWindow.DialogHost.Classes.Should().NotContain("wide");
			mainWindow.OwnedWindows.Should().BeEmpty();
		}
		finally
		{
			mainWindow.Close();
		}
	});

	[Fact]
	public Task SettingsRequest_WhileTheSubmitFormIsOpen_IsRefused() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var (dialogService, _) = CreateDialogService(mainWindow);

		var shown = dialogService.ShowSubmitWorklogDialogAsync(SubmitWorklogViewModelHarness.LocalNow.Date);
		Dispatcher.UIThread.RunJobs();
		var viewModel = OpenViewModel(mainWindow);

		try
		{
			// The settings view model is not registered, so opening them would throw
			await dialogService.ShowSettingsDialogAsync();

			OpenViewModel(mainWindow).Should().BeSameAs(viewModel);
		}
		finally
		{
			viewModel.CancelCommand.Execute(null);
			await shown;
			mainWindow.Close();
		}
	});

	[Fact]
	public Task DialogOpenedWhileThePreviewLoads_Wins() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var harness = new SubmitWorklogViewModelHarness();
		var loaded = new TaskCompletionSource<IReadOnlyList<WorklogSubmissionDto>>();
		harness.Orchestrator
			.Setup(o => o.LoadPreviewAsync(It.IsAny<DateTime>(), It.IsAny<bool>(), It.IsAny<WorklogSubmissionMode>(), It.IsAny<CancellationToken>()))
			.Returns(loaded.Task);
		var (dialogService, _) = CreateDialogService(mainWindow, harness);

		var submit = dialogService.ShowSubmitWorklogDialogAsync(SubmitWorklogViewModelHarness.LocalNow.Date);
		Dispatcher.UIThread.RunJobs();
		var other = new TextBlock();
		var otherShown = mainWindow.DialogHost.ShowAsync(other);

		try
		{
			loaded.SetResult([]);
			await submit;

			mainWindow.DialogHost.Content.Should().BeSameAs(other);
			mainWindow.OwnedWindows.Should().BeEmpty();
		}
		finally
		{
			mainWindow.DialogHost.Close();
			await otherShown;
			mainWindow.Close();
		}
	});
}
