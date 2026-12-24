using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using WorkTracker.Application;
using WorkTracker.Application.Plugins;
using WorkTracker.Avalonia.Helpers;
using WorkTracker.Avalonia.Services;
using WorkTracker.Avalonia.Services.Linux;
using WorkTracker.Avalonia.ViewModels;
using WorkTracker.Avalonia.Views;
using WorkTracker.Infrastructure;
using WorkTracker.Infrastructure.Data;
using WorkTracker.Infrastructure.Plugins;
using WorkTracker.Avalonia;
using WorkTracker.Avalonia.Models;

namespace WorkTracker.Avalonia;

public partial class App : global::Avalonia.Application
{
	private IHost? _host;
	private IHotkeyService? _hotkeyService;
	private Task _pluginStartup = Task.CompletedTask;
	private IAppearanceService? _appearance;
	private LocalizationService? _localization;

	/// <summary>
	/// Set by <see cref="Program"/>. Tests and the designer run without one.
	/// </summary>
	internal SingleInstanceGuard? InstanceGuard { get; set; }

	public override void Initialize()
	{
		AvaloniaXamlLoader.Load(this);

		// Here rather than in OnFrameworkInitializationCompleted, so that everything that creates
		// the application, the tests and the designer included, gets a complete look.
		PlatformDesign.Load(this);
		_appearance = new AppearanceService(this);

		// Initialize localization early — XAML markup extensions need it before any window is created
		// Resolved before anything can overwrite CultureInfo.CurrentUICulture - the localization
		// service's CurrentCulture setter does exactly that.
		var systemCulture = LanguageCatalog.ResolveSystemCulture(
			PlatformSettings?.PreferredApplicationLanguage,
			CultureInfo.CurrentUICulture);
		_localization = new LocalizationService(systemCulture);
		LocalizationService.SetInstance(_localization);

		if (OperatingSystem.IsMacOS())
		{
			AttachApplicationMenu(_localization);
		}
	}

	/// <summary>
	/// Avalonia exports the menu of the application once, right after <see cref="Initialize"/>. It puts
	/// its own "About Avalonia" there when it finds none, and doesn't notice one set later. So the menu
	/// is there before the main window and the services are, and its items look for them when clicked.
	/// </summary>
	private void AttachApplicationMenu(LocalizationService localization)
	{
		MacOSMenuBar.AttachApplicationMenu(
			this,
			localization,
			about: () => RunFromApplicationMenu(new MainWindowAccessor().MainWindow, viewModel => viewModel.OpenAboutCommand),
			settings: () => RunFromApplicationMenu(new MainWindowAccessor().MainWindow, viewModel => viewModel.OpenSettingsCommand));
	}

	/// <summary>
	/// Does nothing until the main window has its view model: while the application starts, and when
	/// the start failed.
	/// </summary>
	internal static void RunFromApplicationMenu(Window? mainWindow, Func<MainViewModel, ICommand> command)
	{
		if (mainWindow?.DataContext is MainViewModel viewModel)
		{
			command(viewModel).Execute(null);
		}
	}

	public override void OnFrameworkInitializationCompleted()
	{
		var localization = _localization!;

		if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
		{
			// Read appearance, language and startMinimized directly from settings.json (fast, no DI needed)
			var earlySettings = EarlySettings.Read(WorkTrackerPaths.SettingsFilePath);
			var startMinimized = earlySettings.StartMinimized;
			// Before the first window is constructed - markup extensions resolve against this culture,
			// so applying it later would flash the previous language.
			localization.ApplyLanguage(earlySettings.Language);
			_appearance!.Apply(earlySettings.Appearance, earlySettings.AccentColor);

			if (!startMinimized)
			{
				// Show styled empty window immediately, then load data on background
				var mainWindow = new MainWindow();
				desktop.MainWindow = mainWindow;
				mainWindow.Show();
			}

			// Started minimized there is no window until the bootstrap creates it, and by then the
			// tray icon is there to open it.
			InstanceGuard?.Listen(() => Dispatcher.UIThread.Post(new MainWindowAccessor().BringForward));

			Dispatcher.UIThread.Post(async () =>
			{
				try
				{
					await InitializeAsync(desktop, localization, startMinimized);
				}
				catch (Exception ex)
				{
					LogErrorSafe(ex, "Background initialization failed");
				}
			}, DispatcherPriority.Background);
		}

		base.OnFrameworkInitializationCompleted();
	}

	/// <summary>
	/// Bootstraps the application, offering the user a retry when startup failed for a reason
	/// they can fix without restarting — most notably a database on a removable drive that has
	/// not been plugged in yet.
	/// </summary>
	private async Task InitializeAsync(IClassicDesktopStyleApplicationLifetime desktop, LocalizationService localization, bool startMinimized)
	{
		while (true)
		{
			try
			{
				await BootstrapAsync(desktop, localization, startMinimized);
				return;
			}
			catch (Exception ex)
			{
				LogErrorSafe(ex, "Initialization failed");

				// Release the half-built host before retrying — it still holds the Serilog file
				// lock and any SQLite handles that the next attempt needs.
				await DisposeFailedHostAsync();

				if (!await ShowStartupErrorAsync(desktop, localization, ex))
				{
					desktop.Shutdown();
					return;
				}
			}
		}
	}

	private async Task BootstrapAsync(IClassicDesktopStyleApplicationLifetime desktop, LocalizationService localization, bool startMinimized)
	{
		// Build host and bootstrap on a background thread (DI, DB migration, plugins)
		_host = await Task.Run(() =>
		{
			var host = Host.CreateDefaultBuilder()
				.ConfigureAppConfiguration((context, config) =>
				{
					// Not BaseDirectory: inside a macOS .app the shipped appsettings.json lives in
					// Contents/Resources, because Contents/MacOS may hold nothing but signed code.
					config.SetBasePath(WorkTrackerPaths.AppContentDirectory)
						.AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
						.AddJsonFile($"appsettings.{context.HostingEnvironment.EnvironmentName}.json", optional: true, reloadOnChange: false)
						.AddEnvironmentVariables();
				})
				.ConfigureServices((context, services) =>
					ConfigureAppServices(services, context.Configuration, localization, _appearance!))
				.UseSerilog((context, loggerConfiguration) =>
				{
					loggerConfiguration
						.MinimumLevel.Information()
						.MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
						.MinimumLevel.Override("System", Serilog.Events.LogEventLevel.Warning)
						.WriteTo.File(WorkTrackerPaths.LogFilePath,
							rollingInterval: RollingInterval.Day,
							retainedFileCountLimit: 14,
							outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}");
				})
				.Build();

			return host;
		});

		await _host.StartAsync();

		// DB migration + worklog state (needed before showing data)
		await DatabaseInitializer.InitializeAsync(_host.Services, CancellationToken.None);
		var worklogStateService = _host.Services.GetRequiredService<IWorklogStateService>();
		await worklogStateService.InitializeAsync();
		_host.Services.GetRequiredService<IExternalWorkChangeMonitor>().Start();

		// Wire up services to the window on the UI thread
		var viewModel = _host.Services.GetRequiredService<MainViewModel>();
		var trayIconService = _host.Services.GetRequiredService<ITrayIconService>();
		var settingsService = _host.Services.GetRequiredService<ISettingsService>();

		// Idempotent: re-apply from the fully deserialized settings, in case the early raw-JSON
		// read fell back to its defaults while the real load succeeded.
		_host.Services.GetRequiredService<ILocalizationService>().ApplyLanguage(settingsService.Settings.Language);
		_appearance!.Apply(settingsService.Settings.Appearance, settingsService.Settings.AccentColor);

		var mainWindow = desktop.MainWindow as MainWindow;
		if (mainWindow == null)
		{
			// startMinimized — the window was not created in OnFrameworkInitializationCompleted.
			// NOTE: assign MainWindow only from here (a background dispatcher post, i.e. after the
			// main loop started). ClassicDesktopStyleApplicationLifetime.Start() calls
			// MainWindow.Show() once, right after OnFrameworkInitializationCompleted returns.
			mainWindow = new MainWindow();
			desktop.MainWindow = mainWindow;

			if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
			{
				// Win32 RegisterHotKey needs an HWND, so show the window invisibly once to be sure
				// the handle is realized. Never do this on X11/Wayland: mapping and immediately
				// unmapping a toplevel leaves a stale entry in the KDE task manager for the rest of
				// the session, and the Linux and macOS hotkeys need no window at all.
				// TODO: the HWND already exists after construction, so this show/hide is probably
				// unnecessary — verify Ctrl+Shift+W with StartMinimized on Windows, then drop it.
				mainWindow.ShowInTaskbar = false;
				mainWindow.Opacity = 0;
				try
				{
					mainWindow.Show();
					mainWindow.Hide();
				}
				finally
				{
					mainWindow.ShowInTaskbar = true;
					mainWindow.Opacity = 1;
				}
			}
		}

		mainWindow.Initialize(viewModel, trayIconService, settingsService);

		// Initialize the global hotkeys: a new entry (Ctrl+Shift+W unless changed) and the main window
		_hotkeyService = _host.Services.GetRequiredService<IHotkeyService>();
		_hotkeyService.HotkeyPressed += OnHotkeyPressed;
		_hotkeyService.Register();

		// Register with the desktop environment (menu entry, icons) — non-blocking, best-effort
		var desktopIntegration = _host.Services.GetRequiredService<IDesktopIntegrationService>();
		var integrationLogger = _host.Services.GetRequiredService<ILoggerFactory>().CreateLogger<App>();
		_ = desktopIntegration.EnsureInstalledAsync()
			.SafeFireAndForgetAsync(ex => integrationLogger.LogWarning(ex, "Desktop integration failed"));

		// Check for updates (non-blocking, fire-and-forget)
		var updateCheckService = _host.Services.GetService<IUpdateCheckService>();
		if (updateCheckService != null)
		{
			var updateLogger = _host.Services.GetRequiredService<ILoggerFactory>().CreateLogger<App>();
			_ = updateCheckService.CheckForUpdateAsync()
				.SafeFireAndForgetAsync(ex => updateLogger.LogWarning(ex, "Update check failed"));
		}

		// Load plugins in the background — not needed for initial UI
		var pluginLogger = _host.Services.GetRequiredService<ILoggerFactory>().CreateLogger<App>();
		var actionFeedback = _host.Services.GetRequiredService<IActionFeedbackService>();
		_pluginStartup = Task.Run(async () =>
		{
			try
			{
				var plugins = await PluginStartup.StartAsync(
					_host.Services,
					settingsService.Settings.EnabledPlugins,
					settingsService.Settings.PluginConfigurations,
					_ => true,
					CancellationToken.None);
				await actionFeedback.ReportIncompatiblePluginsAsync(localization, plugins.Incompatible, CancellationToken.None);
				await actionFeedback.ReportPluginFailuresAsync(localization, plugins.Failed, CancellationToken.None);

				await _host.Services.GetRequiredService<IRemoteControlCoordinator>().SyncAsync(CancellationToken.None);

				// Refresh suggestions now that plugins are loaded
				await Dispatcher.UIThread.InvokeAsync(viewModel.NotifyPluginsLoaded);
			}
			catch (Exception pluginEx)
			{
				pluginLogger.LogError(pluginEx, "Plugin initialization failed");
				await actionFeedback.ReportFailureAsync($"Plugin initialization failed: {pluginEx.Message}", CancellationToken.None);
			}
		});
	}

	/// <summary>
	/// Reports a failed bootstrap. A <see cref="DatabaseUnavailableException"/> is recoverable —
	/// the user can connect the removable drive and try again — so it offers Retry/Quit;
	/// any other failure can only end the application. Returns <c>true</c> when the user chose Retry.
	/// </summary>
	private static async Task<bool> ShowStartupErrorAsync(
		IClassicDesktopStyleApplicationLifetime desktop, LocalizationService localization, Exception exception)
	{
		var canRetry = exception is DatabaseUnavailableException;

		var viewModel = new AlertViewModel(exception is DatabaseUnavailableException databaseException
			? Alerts.DatabaseUnavailable(databaseException.DatabasePath, localization)
			: Alerts.StartupFailure(exception, localization));
		var errorWindow = new AlertWindow(viewModel);

		if (desktop.MainWindow is { IsVisible: true } ownerWindow)
		{
			await errorWindow.ShowDialog(ownerWindow);
			return viewModel.DialogResult && canRetry;
		}

		// Started minimized — the error window is the only window on screen. The lifetime runs in
		// OnExplicitShutdown, so closing it for a retry cannot end the application.
		try
		{
			errorWindow.ShowInTaskbar = true;
			desktop.MainWindow = errorWindow;

			var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			errorWindow.Closed += (_, _) => closed.TrySetResult();
			errorWindow.Show();
			errorWindow.Activate();
			await closed.Task;

			return viewModel.DialogResult && canRetry;
		}
		finally
		{
			// The retry loop rebuilds the window only when MainWindow is null again.
			desktop.MainWindow = null;
		}
	}

	/// <summary>
	/// Tears down a host left over from a failed bootstrap so the next attempt starts from a
	/// clean container. Unlike <see cref="ShutdownCleanup"/> it resolves no services — they may
	/// never have been constructed.
	/// </summary>
	private async Task DisposeFailedHostAsync()
	{
		var host = _host;
		if (host == null)
		{
			return;
		}

		try
		{
			await host.StopAsync(TimeSpan.FromSeconds(5));
		}
		catch (Exception ex)
		{
			LogErrorSafe(ex, "Failed to stop host after initialization failure");
		}
		finally
		{
			host.Dispose();
			_host = null;
		}
	}

	/// <summary>
	/// Complete service registration for the Avalonia host. Internal so smoke tests can
	/// build and validate the exact same container the app uses at runtime.
	/// </summary>
	internal static void ConfigureAppServices(IServiceCollection services, IConfiguration configuration, LocalizationService localization, IAppearanceService appearance)
	{
		services.AddInfrastructure(configuration);
		services.AddPresentationServices();

		services.AddSingleton(localization);
		services.AddSingleton<ILocalizationService>(localization);

		services.AddSingleton<ISettingsService, SettingsService>();
		services.AddSingleton<IWorklogStateService, WorklogStateService>();

		services.AddSingleton<IMainWindowAccessor, MainWindowAccessor>();
		services.AddSingleton<IDialogService, DialogService>();
		services.AddSingleton<INotificationService, NotificationService>();
		services.AddSingleton(typeof(ITrayIconService), TrayIconServiceType(PlatformDesign.Current));
		services.AddSingleton<ISystemNotificationService, SystemNotificationService>();
		services.AddSingleton<IAutostartManager, AutostartManager>();
		services.AddSingleton(appearance);
		services.AddSingleton<IDesktopIntegrationService, LinuxDesktopIntegrationService>();
		services.AddSingleton<IHotkeyService, HotkeyService>();
		services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
		services.AddSingleton<IClipboardService, ClipboardService>();
		services.AddSingleton<IFileManagerService, FileManagerService>();

		services.AddSingleton<MainViewModel>();
		services.AddTransient<WorkEntryEditViewModel>();
		services.AddTransient<SubmitWorklogViewModel>();
		services.AddTransient<SettingsViewModel>();
		services.AddTransient<SuggestionsViewModel>();
	}

	/// <summary>
	/// macOS gets its own item in the menu bar, which opens the panel below it; Windows and Linux
	/// keep Avalonia's tray icon.
	/// </summary>
	internal static Type TrayIconServiceType(DesignPlatform platform)
	{
		return platform == DesignPlatform.MacOS ? typeof(MenuBarIconService) : typeof(TrayIconService);
	}

	private async void OnHotkeyPressed(object? sender, GlobalShortcutAction action)
	{
		try
		{
			await Dispatcher.UIThread.InvokeAsync(async () =>
			{
				switch (action)
				{
					case GlobalShortcutAction.NewWorkEntry:
						await _host!.Services.GetRequiredService<IDialogService>().ShowNewWorkEntryDialogAsync();
						break;
					case GlobalShortcutAction.ShowMainWindow:
						_host!.Services.GetRequiredService<IMainWindowAccessor>().BringForward();
						break;
				}
			});
		}
		catch (Exception ex)
		{
			LogErrorSafe(ex, $"Failed to handle the {action} hotkey");
		}
	}

	/// <summary>
	/// Tears down services and the host after the Avalonia main loop has exited
	/// (called from Program.Main). Runs on the former UI thread with no Dispatcher
	/// pumping, so the async host teardown is bounded by <paramref name="timeout"/> —
	/// a stuck plugin must not keep the process alive and block OS shutdown.
	/// </summary>
	internal void ShutdownCleanup(TimeSpan timeout)
	{
		try
		{
			_hotkeyService?.Unregister();

			if (_host == null)
			{
				return;
			}

			_host.Services.GetRequiredService<MainViewModel>().Dispose();

			var pomodoro = _host.Services.GetRequiredService<IPomodoroService>();
			var pluginManager = _host.Services.GetRequiredService<IPluginManager>();
			var host = _host;
			var pluginStartup = _pluginStartup;
			var teardown = Task.Run(async () =>
			{
				await StopPomodoroAndPluginsAsync(pluginStartup, pomodoro, pluginManager);
				await host.StopAsync();
			});

			if (teardown.Wait(timeout))
			{
				_host.Dispose();
			}
			else
			{
				// Skip Dispose — it could block indefinitely too, and the process is exiting anyway
				LogErrorSafe(new TimeoutException($"Host teardown did not finish within {timeout.TotalSeconds:0} s"),
					"Host teardown timed out");
			}

			_host = null;
		}
		catch (Exception ex)
		{
			LogErrorSafe(ex, "Failed to shut down host");
		}
	}

	/// <summary>
	/// Disposing plugins that are still starting would leave them half set up. The Pomodoro goes before
	/// the plugins: its timer must not reach an indicator that is shutting down, and once the plugins are
	/// gone it has no indicator left to turn off.
	/// </summary>
	internal static async Task StopPomodoroAndPluginsAsync(Task pluginStartup, IPomodoroService pomodoro, IPluginManager pluginManager)
	{
		await pluginStartup;
		await pomodoro.DisposeAsync();
		await pluginManager.DisposeAsync();
	}

	private void LogErrorSafe(Exception ex, string message)
	{
		try
		{
			var logger = _host?.Services.GetService<ILogger<App>>();
			if (logger != null)
			{
				logger.LogError(ex, message);
				return;
			}
		}
		catch
		{
			// Logger resolution failed (host disposed/unavailable) — fall through to Console.Error.
		}

		Console.Error.WriteLine($"{message}: {ex}");
	}
}
