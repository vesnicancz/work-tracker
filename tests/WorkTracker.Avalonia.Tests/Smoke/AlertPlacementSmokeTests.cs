using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using WorkTracker.Avalonia.Models;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;

namespace WorkTracker.Avalonia.Tests.Smoke;

/// <summary>
/// A message goes over the main window, over whatever dialog it has open. With the application in the
/// tray there is no visible main window, and Avalonia refuses a hidden owner, so the message stands on
/// its own; it has to reach the user anyway.
/// </summary>
public class AlertPlacementSmokeTests
{
	private static readonly Alert Question = new("Delete?", "It can't be undone.", AlertKind.Destructive, "Delete", "Cancel");

	private static DialogService CreateDialogService(Window? mainWindow = null)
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

		return new DialogService(
			provider.GetRequiredService<IServiceScopeFactory>(),
			Mock.Of<IMainWindowAccessor>(a => a.MainWindow == mainWindow),
			NullLogger<DialogService>.Instance);
	}

	[Fact]
	public Task WithoutMainWindow_IsShownOnItsOwn() => UiThread.Dispatch(async () =>
	{
		var dialogService = CreateDialogService();

		var answer = dialogService.ShowAlertAsync(Question);

		var window = dialogService.OpenAlertWindow;
		window.Should().NotBeNull();
		window!.IsVisible.Should().BeTrue();
		window.Owner.Should().BeNull();
		answer.IsCompleted.Should().BeFalse();

		window.Close();

		(await answer).Should().BeFalse();
		dialogService.OpenAlertWindow.Should().BeNull();
	});

	[Fact]
	public Task WithHiddenMainWindow_IsShownOnItsOwn() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		var dialogService = CreateDialogService(mainWindow);

		var answer = dialogService.ShowAlertAsync(Question);

		try
		{
			var window = dialogService.OpenAlertWindow!;
			window.IsVisible.Should().BeTrue();
			window.Owner.Should().BeNull();
			mainWindow.DialogHost.IsOpen.Should().BeFalse();

			((AlertViewModel)window.DataContext!).ConfirmCommand.Execute(null);
			(await answer).Should().BeTrue();
		}
		finally
		{
			mainWindow.Close();
		}
	});

	[Fact]
	public Task WithVisibleMainWindow_IsInItsDialogHost() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var dialogService = CreateDialogService(mainWindow);

		var answer = dialogService.ShowAlertAsync(Question);

		try
		{
			dialogService.OpenAlertWindow.Should().BeNull();
			var view = mainWindow.DialogHost.Content.Should().BeOfType<AlertView>().Subject;

			((AlertViewModel)view.DataContext!).ConfirmCommand.Execute(null);

			(await answer).Should().BeTrue();
			mainWindow.DialogHost.IsOpen.Should().BeFalse();
		}
		finally
		{
			mainWindow.Close();
		}
	});

	[Fact]
	public Task OverTheWorkEntryForm_ReturnsToIt() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var dialogService = CreateDialogService(mainWindow);

		var formClosed = dialogService.ShowNewWorkEntryDialogAsync();
		var form = dialogService.OpenWorkEntryForm;
		form.Should().NotBeNull();

		try
		{
			var answer = dialogService.ShowAlertAsync(Question);
			var view = mainWindow.DialogHost.Content.Should().BeOfType<AlertView>().Subject;

			((AlertViewModel)view.DataContext!).CancelCommand.Execute(null);

			(await answer).Should().BeFalse();
			mainWindow.DialogHost.Content.Should().BeSameAs(form);
		}
		finally
		{
			mainWindow.DialogHost.CloseAll();
		}

		await formClosed;
		mainWindow.Close();
	});

	[Fact]
	public Task WithAModalWindowOpen_IsOwnedByIt() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var modal = new Window();
		_ = modal.ShowDialog(mainWindow);
		var dialogService = CreateDialogService(mainWindow);

		var answer = dialogService.ShowAlertAsync(Question);

		try
		{
			var window = dialogService.OpenAlertWindow!;
			window.Owner.Should().BeSameAs(modal);
			mainWindow.DialogHost.IsOpen.Should().BeFalse();

			window.Close();
			await answer;
		}
		finally
		{
			modal.Close();
			mainWindow.Close();
		}
	});

	[Fact]
	public Task Destructive_OpensOnCancel_AndEscapeCancels() => UiThread.Dispatch(async () =>
	{
		var mainWindow = new MainWindow();
		mainWindow.Show();
		var dialogService = CreateDialogService(mainWindow);

		var answer = dialogService.ShowAlertAsync(Question);

		try
		{
			Dispatcher.UIThread.RunJobs();
			var view = mainWindow.DialogHost.Content.Should().BeOfType<AlertView>().Subject;
			var focused = mainWindow.FocusManager!.GetFocusedElement().Should().BeOfType<Button>().Subject;
			focused.Command.Should().BeSameAs(((AlertViewModel)view.DataContext!).CancelCommand);

			view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = view });

			(await answer).Should().BeFalse();
		}
		finally
		{
			mainWindow.Close();
		}
	});
}
