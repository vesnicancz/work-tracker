using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Spectre.Console;
using WorkTracker.Application;
using WorkTracker.Application.Plugins;
using WorkTracker.Application.Settings;
using WorkTracker.CLI.Commands;
using WorkTracker.CLI.Output;
using WorkTracker.Infrastructure;
using WorkTracker.Infrastructure.Data;
using WorkTracker.Infrastructure.Plugins;

#if DEBUG
// A Debug build must not share the installed application's data. Without this it writes to the
// same database, settings file and logs as the release install — and a development run with an
// empty plugins directory then saves its own emptiness over the real plugin configuration.
// Setting it here rather than in launchSettings.json covers every way a Debug build gets started:
// an IDE run configuration, dotnet run, or the built binary launched by hand. An explicit value
// still wins, so DOTNET_ENVIRONMENT=Production is how a Debug build is pointed at real data.
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")))
{
	Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Development");
}
#endif

var commandLineArgs = args;

args = CliArgumentParser.TakeSwitch(args, out var jsonOutput, "--json");
args = CliArgumentParser.TakeSwitch(args, out var plainOutput, "--plain");
args = CliArgumentParser.TakeSwitch(args, out var assumeYes, "--yes", "-y");
args = CliArgumentParser.TakeOption(args, out var providerId, "--provider");

// A pipe or a file gets one record per line instead of a table that wraps at 80 columns.
var outputFormat = jsonOutput ? OutputFormat.Json
	: plainOutput || Console.IsOutputRedirected ? OutputFormat.Plain
	: OutputFormat.Table;

// Parse command line arguments
if (args.Length == 0)
{
	ShowHelp();
	return 0;
}

var command = args[0].ToLower();

switch (command)
{
	case "version" or "--version" or "-v":
		return ShowVersion();
	case "help" or "--help" or "-h":
		return ShowHelp();
}

var requirements = CliCommandRequirements.Of(command);
if (requirements == null)
{
	return ShowUnknownCommand(command);
}

// Not the current directory, which is wherever the user happened to run the command from: the
// CLI is meant to be on PATH (typically as a symlink), and its appsettings.json ships next to
// the binary. The content root is what the default appsettings.json, appsettings.{Environment}
// .json, environment variable and command line sources resolve against.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
	Args = commandLineArgs,
	ContentRootPath = WorkTrackerPaths.AppContentDirectory,
});

// Logging
builder.Services.AddSerilog(loggerConfiguration =>
{
	loggerConfiguration
		.MinimumLevel.Information()
		.MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
		.MinimumLevel.Override("System", Serilog.Events.LogEventLevel.Warning)
		.WriteTo.Console(
			restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning,
			standardErrorFromLevel: Serilog.Events.LogEventLevel.Warning)
		.WriteTo.File(WorkTrackerPaths.CliLogFilePath,
			rollingInterval: RollingInterval.Day,
			retainedFileCountLimit: 14,
			outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}");
});

// Services
IHost host;
try
{
	builder.Services.AddInfrastructure(builder.Configuration);
	// Note: IWorkEntryService and IWorklogSubmissionService are registered in Infrastructure layer
	builder.Services.AddTransient<CommandHandler>();

	host = builder.Build();

	if (requirements.Value.Database)
	{
		await DatabaseInitializer.InitializeAsync(host.Services, CancellationToken.None);
	}

	// Enabled state and configuration live in the user settings file the GUI writes — without them
	// every plugin stays disabled and "send" can never resolve a provider.
	if (requirements.Value.Plugins != CliPluginUse.None)
	{
		var pluginSettings = await host.Services
			.GetRequiredService<IPluginSettingsReader>()
			.ReadAsync();

		var pluginManager = host.Services.GetRequiredService<IPluginManager>();
		var plugins = await PluginStartup.StartAsync(
			host.Services,
			pluginSettings.EnabledPlugins,
			pluginSettings.PluginConfigurations,
			plugin => requirements.Value.ShouldStart(plugin, providerId, pluginManager.EnabledWorklogUploadPlugins.Count()),
			CancellationToken.None);

		foreach (var incompatible in plugins.Incompatible)
		{
			var advice = incompatible.NeedsNewerApplication
				? "it needs a newer version of WorkTracker, update WorkTracker"
				: "it is for an older version of WorkTracker, update the plugin";
			CliConsole.Error.MarkupLine($"[yellow]Warning:[/] Plugin {Markup.Escape(incompatible.Name)} was not loaded: {advice}");
		}

		foreach (var failed in plugins.Failed)
		{
			CliConsole.Error.MarkupLine($"[yellow]Warning:[/] Plugin {Markup.Escape(failed.Name)} could not start, see the log for details");
		}
	}
}
catch (DatabaseUnavailableException ex)
{
	// Unlike the GUI there is nothing to retry: a one-shot command cannot wait for the drive to appear.
	CliConsole.Error.MarkupLine($"[red]Error:[/] Database is not available: {Markup.Escape(ex.DatabasePath)}");
	CliConsole.Error.MarkupLine("If it is on a removable drive, connect the drive and run the command again.");
	return 1;
}
catch (DatabaseBackupFailedException ex)
{
	CliConsole.Error.MarkupLine($"[red]Error:[/] {Markup.Escape(ex.Message)}");
	return 1;
}

try
{
	using var scope = host.Services.CreateScope();
	var commandHandler = scope.ServiceProvider.GetRequiredService<CommandHandler>();

	return command switch
	{
		"start" => await HandleStartCommand(commandHandler, args),
		"stop" => await HandleStopCommand(commandHandler, args),
		"status" => await commandHandler.HandleStatusCommand(outputFormat),
		"list" => await HandleListCommand(commandHandler, args, outputFormat),
		"edit" => await HandleEditCommand(commandHandler, args),
		"delete" => await HandleDeleteCommand(commandHandler, args),
		"send" => await HandleSendCommand(commandHandler, args, assumeYes, providerId),
		"providers" => commandHandler.HandleProvidersCommand(outputFormat),
		_ => ShowUnknownCommand(command)
	};
}
catch (Exception ex)
{
	CliConsole.Error.WriteException(ex);
	return 1;
}
finally
{
	await ShutDownAsync(host);
}

// Disposing the host shuts the plugins down and flushes the log. It is bounded because a stuck plugin
// must not keep a finished command from exiting, and its result would change nothing by then.
static async Task ShutDownAsync(IHost host)
{
	try
	{
		await Task.Run(host.Dispose).WaitAsync(TimeSpan.FromSeconds(5));
	}
	catch (Exception ex) when (ex is TimeoutException or ObjectDisposedException or InvalidOperationException)
	{
		CliConsole.Error.MarkupLine($"[yellow]Warning:[/] Shutting down did not finish cleanly: {Markup.Escape(ex.Message)}");
	}
}

static async Task<int> HandleStartCommand(CommandHandler handler, string[] args)
{
	if (args.Length < 2)
	{
		CliConsole.Error.MarkupLine("[red]Error:[/] At least a ticket ID or description is required");
		CliConsole.Error.MarkupLine(Markup.Escape("Usage: WorkTracker.CLI start [ticket-id] [description] [start-time]"));
		CliConsole.Error.MarkupLine("       WorkTracker.CLI start PROJ-123 Working on authentication");
		CliConsole.Error.MarkupLine("       WorkTracker.CLI start \"Working on something\" 09:00");
		return 1;
	}

	// Parse input to extract Jira code, description, and start time
	var (ticketId, description, startTime) = CliArgumentParser.ParseStartCommandInput(args);

	if (string.IsNullOrWhiteSpace(ticketId) && string.IsNullOrWhiteSpace(description))
	{
		CliConsole.Error.MarkupLine("[red]Error:[/] At least a ticket ID or description is required");
		return 1;
	}

	return await handler.HandleStartCommand(ticketId, startTime, description);
}

static async Task<int> HandleStopCommand(CommandHandler handler, string[] args)
{
	DateTime? endTime = null;

	if (args.Length >= 2)
	{
		endTime = CliArgumentParser.ParseDateTime(args[1]);
		if (endTime == null)
		{
			CliConsole.Error.MarkupLine("[red]Error:[/] Invalid date/time format");
			CliConsole.Error.MarkupLine("Supported formats: HH:mm, HH:mm:ss, yyyy-MM-dd HH:mm");
			return 1;
		}
	}

	return await handler.HandleStopCommand(endTime);
}

static async Task<int> HandleListCommand(CommandHandler handler, string[] args, OutputFormat format)
{
	DateTime? date = null;

	if (args.Length >= 2)
	{
		if (DateTime.TryParse(args[1], out var parsedDate))
		{
			date = parsedDate;
		}
		else
		{
			CliConsole.Error.MarkupLine("[red]Error:[/] Invalid date format");
			return 1;
		}
	}

	return await handler.HandleListCommand(date, format);
}

static async Task<int> HandleEditCommand(CommandHandler handler, string[] args)
{
	if (args.Length < 2)
	{
		CliConsole.Error.MarkupLine("[red]Error:[/] Entry ID is required");
		CliConsole.Error.MarkupLine(Markup.Escape("Usage: WorkTracker.CLI edit <id> [--ticket=<ticket>] [--start=<time>] [--end=<time>] [--desc=<description>]"));
		return 1;
	}

	if (!int.TryParse(args[1], out var id))
	{
		CliConsole.Error.MarkupLine("[red]Error:[/] Invalid entry ID");
		return 1;
	}

	var options = CliArgumentParser.ParseEditOptions(args, out var invalidField);
	if (options == null)
	{
		CliConsole.Error.MarkupLine($"[red]Error:[/] Invalid {invalidField} time format");
		CliConsole.Error.MarkupLine("Supported formats: HH:mm, HH:mm:ss, yyyy-MM-dd HH:mm");
		return 1;
	}

	return await handler.HandleEditCommand(id, options.TicketId, options.StartTime, options.EndTime, options.Description);
}

static async Task<int> HandleDeleteCommand(CommandHandler handler, string[] args)
{
	if (args.Length < 2)
	{
		CliConsole.Error.MarkupLine("[red]Error:[/] Entry ID is required");
		CliConsole.Error.MarkupLine("Usage: WorkTracker.CLI delete <id>");
		return 1;
	}

	if (!int.TryParse(args[1], out var id))
	{
		CliConsole.Error.MarkupLine("[red]Error:[/] Invalid entry ID");
		return 1;
	}

	return await handler.HandleDeleteCommand(id);
}

static async Task<int> HandleSendCommand(CommandHandler handler, string[] args, bool assumeYes, string? providerId)
{
	if (!CliArgumentParser.TryParseSendArguments(args, out var date, out var isWeek))
	{
		if (isWeek)
		{
			CliConsole.Error.MarkupLine("[red]Error:[/] Invalid date format");
		}
		else
		{
			CliConsole.Error.MarkupLine("[red]Error:[/] Invalid date format or unknown parameter");
			CliConsole.Error.MarkupLine(Markup.Escape("Usage: WorkTracker.CLI send [week] [date]"));
		}

		return 1;
	}

	return await handler.HandleSendCommand(date, isWeek, assumeYes, providerId);
}

static int ShowVersion()
{
	CliConsole.Out.MarkupLine($"[bold]WorkTracker CLI[/] {WorkTracker.Application.AppInfo.Version}");
	return 0;
}

static int ShowHelp()
{
	var panel = new Panel(
		new Markup(@"[bold]WorkTracker CLI[/] - Time tracking for developers

[yellow]COMMANDS:[/]

  [cyan]start[/] [[ticket-id]] [[description]] [[start-time]]
    Start working on a task (with optional Jira ticket code and description)
    Jira code format: PROJECT-123 (automatically detected at the beginning)
    Example: WorkTracker.CLI start PROJ-123
    Example: WorkTracker.CLI start PROJ-123 Working on authentication
    Example: WorkTracker.CLI start PROJ-123 Bug fix 09:00
    Example: WorkTracker.CLI start ""Working on documentation""
    Example: WorkTracker.CLI start ""Writing docs"" ""2025-10-30 09:00""

  [cyan]stop[/] [[end-time]]
    Stop the active work entry
    Example: WorkTracker.CLI stop
    Example: WorkTracker.CLI stop 17:30
    Example: WorkTracker.CLI stop ""2025-10-30 17:30""

  [cyan]status[/] [[--json]]
    Show the currently active work entry
    Example: WorkTracker.CLI status
    Example: WorkTracker.CLI status --json

  [cyan]list[/] [[date]] [[--json]]
    List work entries for a specific date (default: today)
    Example: WorkTracker.CLI list
    Example: WorkTracker.CLI list 2025-10-30
    Example: WorkTracker.CLI list --json

  [cyan]edit[/] <id> [[options]]
    Edit an existing work entry
    Options:
      --ticket=<ticket>      Change Jira ticket ID (optional)
      --start=<time>         Change start time
      --end=<time>           Change end time
      --desc=<description>   Set or update description
    Example: WorkTracker.CLI edit 5 --ticket=PROJ-124 --end=17:30
    Example: WorkTracker.CLI edit 5 --desc=""Updated description""
    Example: WorkTracker.CLI edit 5 --start=""2025-10-30 09:00""
                                    --end=""2025-10-30 17:30""

  [cyan]delete[/] <id>
    Delete a work entry
    Example: WorkTracker.CLI delete 5

  [cyan]providers[/]
    List installed worklog upload plugins and whether they are enabled
    Example: WorkTracker.CLI providers
    Example: WorkTracker.CLI providers --json

  [cyan]send[/] [[week]] [[date]] [[--yes]] [[--provider=<id>]]
    Send work entries to the enabled worklog plugin (default: today)
    With several plugins enabled, --provider is required
    Example: WorkTracker.CLI send                 Send today's entries
    Example: WorkTracker.CLI send 2025-10-30      Send specific day
    Example: WorkTracker.CLI send week            Send current week
    Example: WorkTracker.CLI send week 2025-10-30 Send week containing date
    Example: WorkTracker.CLI send week --yes      Skip the confirmation
    Example: WorkTracker.CLI send --provider=tempo.worklog
                                                  Send via a provider

  [cyan]help[/]
    Show this help message

[yellow]SCRIPTING:[/]

    --json          Print JSON on stdout (list, status, providers)
    --plain         One record per line, tab-separated, no header
                    (list, status, providers); automatic when stdout
                    is piped or redirected
    --yes/-y        Skip the confirmation prompt (send)
    --provider=<id> Pick a worklog provider (see: WorkTracker.CLI providers)

    Plain columns (missing value is -, durations in whole minutes):
      list, status  id ticket description start end minutes state
      providers     id name enabled|disabled

    Example: WorkTracker.CLI list | grep PROJ-123

    Results go to stdout, errors and warnings to stderr; exit code is 0 on
    success and 1 on failure.
"))
	{
		Header = new PanelHeader("[green]WorkTracker Help[/]"),
		Border = BoxBorder.Rounded
	};

	CliConsole.Out.Write(panel);
	return 0;
}

static int ShowUnknownCommand(string command)
{
	CliConsole.Error.MarkupLine($"[red]Unknown command:[/] {Markup.Escape(command)}");
	CliConsole.Error.MarkupLine("Run [cyan]WorkTracker.CLI help[/] to see available commands");
	return 1;
}