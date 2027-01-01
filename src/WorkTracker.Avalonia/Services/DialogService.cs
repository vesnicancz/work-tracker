using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Domain.Entities;
using WorkTracker.Domain.Services;
using WorkTracker.Avalonia;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Models;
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

	// The message in a window of its own most recently opened. Only touched on the UI thread.
	private AlertWindow? _openAlertWindow;

	internal AlertWindow? OpenAlertWindow => _openAlertWindow;

	// The settings while they are a window of their own beside the main one (macOS)
	private SettingsWindow? _openSettings;

	internal SettingsWindow? OpenSettings => _openSettings;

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
		EventHandler settingsClosed = (_, _) => viewModel.NotifyPluginsLoaded();
		SettingsClosed += settingsClosed;
		try
		{
			mainWindow.CloseSuggestions();
			_mainWindowAccessor.BringForward();
			await host.ShowAsync(form);
		}
		finally
		{
			SettingsClosed -= settingsClosed;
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
	/// A modal window over the main one (settings, a question) keeps the main window
	/// disabled, and whoever asks for another dialog from outside it (the tray, a hotkey, a remote
	/// control) gets the open one instead.
	/// </summary>
	private bool ActivateOpenModal()
	{
		if (_mainWindowAccessor.MainWindow is not MainWindow mainWindow || !mainWindow.ActivateOpenModal())
		{
			return false;
		}

		_logger.LogDebug("A dialog was requested while another window is open, activated that one");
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
		if (ActivateOpenSettings() || ActivateOpenDialog(host))
		{
			return;
		}

		using var scope = _scopeFactory.CreateScope();
		var viewModel = scope.ServiceProvider.GetRequiredService<SubmitWorklogViewModel>();
		await viewModel.InitializeAsync(date, isWeek);

		// Another dialog may have opened while the preview loaded: it wins, the loaded one is dropped
		if (ActivateOpenSettings() || ActivateOpenDialog(host))
		{
			return;
		}

		mainWindow.CloseSuggestions();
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

	public async Task<bool> ShowOverlapResolutionAsync(OverlapNewEntry entry, OverlapResolutionPlan plan, DayOverview day, DateTime now)
	{
		if (_mainWindowAccessor.MainWindow is not MainWindow mainWindow)
		{
			_logger.LogWarning("Overlap dialog requested before the main window exists");
			return false;
		}

		// Over the form the entry is saved from, which comes back on Cancel. Without one it has the
		// window to itself, unless a modal window would hide it.
		var host = mainWindow.DialogHost;
		if (!host.IsOpen && ActivateOpenModal())
		{
			return false;
		}

		using var scope = _scopeFactory.CreateScope();
		var localization = scope.ServiceProvider.GetRequiredService<ILocalizationService>();
		var viewModel = new OverlapResolutionViewModel(entry, plan, day.CategoryIndexOf, now, localization);
		var view = new OverlapResolutionView { DataContext = viewModel };
		viewModel.CloseAction = () =>
		{
			if (ReferenceEquals(host.Content, view))
			{
				host.Close();
			}
		};

		mainWindow.CloseSuggestions();
		_mainWindowAccessor.BringForward();
		await host.ShowOverAsync(view);
		return viewModel.DialogResult;
	}

	/// <summary>
	/// Over the main window in its dialog host, over whatever dialog it has open. A window can't own
	/// a dialog while it is hidden, so with the application in the tray the message stands on its
	/// own; with a modal window open, which keeps the main window disabled, over that window.
	/// </summary>
	public async Task<bool> ShowAlertAsync(Alert alert)
	{
		var viewModel = new AlertViewModel(alert);
		var modal = _mainWindowAccessor.MainWindow?.OwnedWindows.FirstOrDefault(window => window.IsVisible);
		if (GetVisibleMainWindow() is MainWindow mainWindow && modal == null)
		{
			var host = mainWindow.DialogHost;
			var view = new AlertView { DataContext = viewModel };
			viewModel.CloseAction = () =>
			{
				if (ReferenceEquals(host.Content, view))
				{
					host.Close();
				}
			};

			mainWindow.CloseSuggestions();
			_mainWindowAccessor.BringForward();
			await host.ShowOverAsync(view);
			return viewModel.DialogResult;
		}

		var window = new AlertWindow(viewModel);
		_openAlertWindow = window;
		window.Closed += (_, _) => _openAlertWindow = null;

		if (modal != null)
		{
			await window.ShowDialog(modal);
			return viewModel.DialogResult;
		}

		window.ShowInTaskbar = true;
		var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		window.Closed += (_, _) => closed.TrySetResult();
		window.Show();
		window.Activate();
		await closed.Task;
		return viewModel.DialogResult;
	}

	/// <summary>
	/// On macOS the settings stay open beside the main window. They can replace a plugin, so sending
	/// worklogs waits until they are closed, as the settings wait for the submit sheet.
	/// </summary>
	private bool ActivateOpenSettings()
	{
		if (_openSettings is not { } settings)
		{
			return false;
		}

		_logger.LogDebug("The settings are open, activating them");
		settings.Activate();
		return true;
	}

	public event EventHandler? SettingsClosed;

	public Task ShowSettingsDialogAsync() => ShowSettingsAsync(null);

	public Task ShowAboutAsync() => ShowSettingsAsync(settings => settings.ShowAboutPage());

	public Task ShowNewTicketRuleAsync(string text, string ticketId) => ShowSettingsAsync(settings => settings.ShowNewTicketRule(text, ticketId));

	/// <param name="turnTo">Turns the settings to what was asked for, also the ones already open.</param>
	private async Task ShowSettingsAsync(Action<SettingsWindow>? turnTo)
	{
		if ((_openSettings ?? _mainWindowAccessor.MainWindow?.OwnedWindows.OfType<SettingsWindow>().FirstOrDefault()) is { } open)
		{
			turnTo?.Invoke(open);
		}

		if (ActivateOpenSettings() || ActivateOpenModal())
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
		turnTo?.Invoke(dialog);
		var mainWindow = _mainWindowAccessor.MainWindow;
		if (mainWindow == null)
		{
			return;
		}

		if (PlatformDesign.Current == DesignPlatform.MacOS)
		{
			await ShowBesideTheMainWindowAsync(dialog);
		}
		else
		{
			(mainWindow as MainWindow)?.CloseSuggestions();
			await dialog.ShowDialog(mainWindow);
		}

		// A plugin switched on just before closing may still be starting, and what follows looks
		// at the running plugins.
		await viewModel.Plugins.WhenAppliedAsync();
		SettingsClosed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// A settings window on macOS is a window of its own: it blocks nothing, and a window owned by
	/// the main one would be dragged along with it. Completes when it is closed.
	/// </summary>
	private async Task ShowBesideTheMainWindowAsync(SettingsWindow settings)
	{
		settings.WindowStartupLocation = WindowStartupLocation.CenterScreen;

		var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		settings.Closed += (_, _) =>
		{
			_openSettings = null;
			closed.TrySetResult();
		};

		_openSettings = settings;
		settings.Show();
		settings.Activate();
		await closed.Task;
	}

	/// <summary>
	/// The suggestions drop down from the toolbar of the main window, so they open only while it is
	/// shown and nothing is open over it; a dialog that opens later closes them. Each time they load
	/// afresh, through the short-lived cache of the suggestions.
	/// </summary>
	public async Task<WorkSuggestionViewModel?> ShowSuggestionsAsync(DateTime selectedDate, IReadOnlyList<DayOverviewCategory> projects)
	{
		if (GetVisibleMainWindow() is not MainWindow mainWindow)
		{
			_logger.LogWarning("Suggestions requested while the main window is not shown");
			return null;
		}

		if (mainWindow.IsSuggestionsOpen || ActivateOpenDialog(mainWindow.DialogHost))
		{
			return null;
		}

		using var scope = _scopeFactory.CreateScope();
		using var viewModel = scope.ServiceProvider.GetRequiredService<SuggestionsViewModel>();

		// Open at once with the loading state, the suggestions follow
		_ = viewModel.InitializeAsync(selectedDate, projects)
			.SafeFireAndForgetAsync(ex => _logger.LogWarning(ex, "Suggestions initialization failed"));

		return await mainWindow.ShowSuggestionsAsync(viewModel);
	}

	private Window? GetVisibleMainWindow()
	{
		return _mainWindowAccessor.MainWindow is { IsVisible: true } mainWindow ? mainWindow : null;
	}
}
