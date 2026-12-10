using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Domain.Entities;
using WorkTracker.Avalonia;
using WorkTracker.Avalonia.Orchestrators;
using WorkTracker.Avalonia.Services;

namespace WorkTracker.Avalonia.Services;

public sealed class DialogService : IDialogService
{
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly IMainWindowAccessor _mainWindowAccessor;
	private readonly ILogger<DialogService> _logger;

	// At most one new/edit work entry form at a time. Only touched on the UI thread.
	private WorkEntryEditForm? _openWorkEntryForm;

	internal WorkEntryEditForm? OpenWorkEntryForm => _openWorkEntryForm;

	// The message box most recently opened. Only touched on the UI thread.
	private MessageBoxWindow? _openMessageBox;

	internal MessageBoxWindow? OpenMessageBox => _openMessageBox;

	public DialogService(IServiceScopeFactory scopeFactory, IMainWindowAccessor mainWindowAccessor, ILogger<DialogService> logger)
	{
		_scopeFactory = scopeFactory;
		_mainWindowAccessor = mainWindowAccessor;
		_logger = logger;
	}

	public Task<bool> ShowEditWorkEntryDialogAsync(WorkEntry workEntry)
	{
		return ShowWorkEntryDialogCoreAsync(workEntry);
	}

	public Task<bool> ShowNewWorkEntryDialogAsync(string? ticketId = null, string? description = null, DateTime? date = null, DateTime? startTime = null, DateTime? endTime = null)
	{
		return ShowWorkEntryDialogCoreAsync(null, ticketId, description, date, startTime, endTime);
	}

	/// <summary>
	/// The form is shown inside the main window, so a window hidden in the tray comes up first.
	/// </summary>
	private async Task<bool> ShowWorkEntryDialogCoreAsync(WorkEntry? workEntry, string? templateTicketId = null, string? templateDescription = null, DateTime? date = null, DateTime? startTime = null, DateTime? endTime = null)
	{
		if (_mainWindowAccessor.MainWindow is not MainWindow mainWindow)
		{
			_logger.LogWarning("Work entry dialog requested before the main window exists");
			return false;
		}

		var host = mainWindow.DialogHost;

		// The global hotkey and the tray menu still work while the form is open. A second request
		// brings the open one forward; whatever it was opened with stays, nothing new has been saved.
		if (host.IsOpen)
		{
			_logger.LogDebug("A dialog is already open in the main window, bringing it forward");
			_mainWindowAccessor.BringForward();
			host.FocusContent();
			return false;
		}

		// A form opened under a modal window could be neither seen nor used
		if (ActivateOpenModal())
		{
			return false;
		}

		using var scope = _scopeFactory.CreateScope();
		var viewModel = scope.ServiceProvider.GetRequiredService<WorkEntryEditViewModel>();

		if (workEntry != null)
		{
			viewModel.InitializeForEdit(workEntry);
		}
		else
		{
			viewModel.InitializeForNew(templateTicketId, templateDescription, date, startTime, endTime);
		}

		var form = new WorkEntryEditForm { DataContext = viewModel };
		// A save still running after the form was cancelled must not close the form opened after it
		viewModel.CloseAction = () =>
		{
			if (ReferenceEquals(host.Content, form))
			{
				host.Close();
			}
		};
		_openWorkEntryForm = form;
		try
		{
			_mainWindowAccessor.BringForward();
			await host.ShowAsync(form);
		}
		finally
		{
			if (ReferenceEquals(_openWorkEntryForm, form))
			{
				_openWorkEntryForm = null;
			}
		}

		return viewModel.DialogResult;
	}

	/// <summary>
	/// Brings forward a dialog already open over the main window or inside it, if there is one.
	/// </summary>
	private bool ActivateOpenDialog(Controls.DialogHost host)
	{
		if (host.IsOpen)
		{
			_logger.LogDebug("A dialog is already open in the main window, bringing it forward");
			_mainWindowAccessor.BringForward();
			host.FocusContent();
			return true;
		}

		return ActivateOpenModal();
	}

	/// <summary>
	/// A modal window over the main one (settings, suggestions, a question) keeps the main window
	/// disabled, and whoever asks for another dialog from outside it (the tray, a hotkey, a remote
	/// control) gets the open one instead.
	/// </summary>
	private bool ActivateOpenModal()
	{
		if (_mainWindowAccessor.MainWindow?.OwnedWindows.FirstOrDefault(window => window.IsVisible) is not { } modal)
		{
			return false;
		}

		_logger.LogDebug("A dialog was requested while another window is open, activating that one");
		modal.Activate();
		return true;
	}

	/// <summary>
	/// On macOS the form is a sheet in the main window, elsewhere it has a modal window of its own over
	/// the main one. Either way the main window comes up first.
	/// </summary>
	public async Task ShowSubmitWorklogDialogAsync(DateTime? date = null, bool isWeek = false)
	{
		if (_mainWindowAccessor.MainWindow is not MainWindow mainWindow)
		{
			_logger.LogWarning("Submit worklog dialog requested before the main window exists");
			return;
		}

		var host = mainWindow.DialogHost;
		if (ActivateOpenDialog(host))
		{
			return;
		}

		using var scope = _scopeFactory.CreateScope();
		var viewModel = scope.ServiceProvider.GetRequiredService<SubmitWorklogViewModel>();
		await viewModel.InitializeAsync(date, isWeek);

		// Another dialog may have opened while the preview loaded: it wins, the loaded one is dropped
		if (ActivateOpenDialog(host))
		{
			return;
		}

		_mainWindowAccessor.BringForward();
		if (PlatformDesign.Current == DesignPlatform.MacOS)
		{
			var form = new SubmitWorklogForm { DataContext = viewModel };
			viewModel.CloseAction = () =>
			{
				if (ReferenceEquals(host.Content, form))
				{
					host.Close();
				}
			};
			// A sheet nearly as wide as the window dims less of it
			host.Classes.Add("wide");
			try
			{
				await host.ShowAsync(form);
			}
			finally
			{
				host.Classes.Remove("wide");
			}
		}
		else
		{
			var window = new SubmitWorklogWindow { DataContext = viewModel };
			viewModel.CloseAction = window.Close;
			await window.ShowDialog(mainWindow);
		}
	}

	public Task<bool> ShowConfirmationAsync(string message, string title = "Confirm")
	{
		return ShowMessageBoxAsync(title, message, MessageBoxButtons.YesNo);
	}

	public Task ShowErrorAsync(string message, string title = "Error")
	{
		return ShowMessageBoxAsync(title, message, MessageBoxButtons.Ok);
	}

	public Task ShowInformationAsync(string message, string title = "Information")
	{
		return ShowMessageBoxAsync(title, message, MessageBoxButtons.Ok);
	}

	/// <summary>
	/// Shows a message on top of the main window. A window can't own a dialog while it is hidden, so
	/// with the application in the tray the message stands on its own.
	/// </summary>
	private async Task<bool> ShowMessageBoxAsync(string title, string message, MessageBoxButtons buttons)
	{
		var dialog = new MessageBoxWindow(title, message, buttons);
		_openMessageBox = dialog;
		dialog.Closed += (_, _) => _openMessageBox = null;

		var owner = GetVisibleMainWindow();
		if (owner != null)
		{
			await dialog.ShowDialog(owner);
			return dialog.Result;
		}

		// Without an owner the dialog defaults would hide it off-centre and off the taskbar
		dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		dialog.ShowInTaskbar = true;

		var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		dialog.Closed += (_, _) => closed.TrySetResult();
		dialog.Show();
		dialog.Activate();
		await closed.Task;

		return dialog.Result;
	}

	public async Task ShowSettingsDialogAsync()
	{
		if (ActivateOpenModal())
		{
			return;
		}

		// Settings can replace a plugin, so they wait while the submit sheet (macOS) is open, as they
		// do while the submit window is
		if (_mainWindowAccessor.MainWindow is MainWindow { DialogHost: { IsOpen: true, Content: SubmitWorklogForm } host })
		{
			_mainWindowAccessor.BringForward();
			host.FocusContent();
			return;
		}

		using var scope = _scopeFactory.CreateScope();
		var viewModel = scope.ServiceProvider.GetRequiredService<SettingsViewModel>();

		var dialog = new SettingsWindow { DataContext = viewModel };
		var mainWindow = _mainWindowAccessor.MainWindow;
		if (mainWindow != null)
		{
			await dialog.ShowDialog(mainWindow);

			// A plugin switched on just before closing may still be starting, and the caller looks
			// at the running plugins next.
			await viewModel.Plugins.WhenAppliedAsync();
		}
	}

	public async Task<WorkSuggestionViewModel?> ShowSuggestionsDialogAsync(DateTime selectedDate)
	{
		using var scope = _scopeFactory.CreateScope();
		var orchestrator = scope.ServiceProvider.GetRequiredService<IWorkSuggestionOrchestrator>();
		var cache = scope.ServiceProvider.GetRequiredService<IWorkSuggestionCache>();
		var viewState = scope.ServiceProvider.GetRequiredService<ISuggestionsViewState>();
		var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
		using var viewModel = new SuggestionsViewModel(orchestrator, cache, viewState, timeProvider);

		var dialog = new SuggestionsWindow();
		dialog.BindViewModel(viewModel);

		// Show dialog immediately with loading indicator, load data in background.
		_ = viewModel.InitializeAsync(selectedDate)
			.SafeFireAndForgetAsync(ex => _logger.LogWarning(ex, "Suggestions initialization failed"));

		var mainWindow = GetVisibleMainWindow();
		if (mainWindow != null)
		{
			await dialog.ShowDialog(mainWindow);
		}
		else
		{
			// Main window hidden (e.g. minimized to tray) — show as standalone window
			var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
			dialog.Closed += (_, _) => tcs.TrySetResult(true);
			dialog.Show();
			dialog.Activate();
			await tcs.Task;
		}

		return dialog.SelectedSuggestion;
	}

	private Window? GetVisibleMainWindow()
	{
		return _mainWindowAccessor.MainWindow is { IsVisible: true } mainWindow ? mainWindow : null;
	}
}
