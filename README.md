# WorkTracker

**English** | [Čeština](README.cs.md)

**A desktop time-tracking application with an extensible plugin system.**

[![Build](https://github.com/vesnicancz/work-tracker/actions/workflows/dotnet.yml/badge.svg)](https://github.com/vesnicancz/work-tracker/actions/workflows/dotnet.yml)
[![Release](https://img.shields.io/github/v/release/vesnicancz/work-tracker)](https://github.com/vesnicancz/work-tracker/releases/latest)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-purple)](https://dotnet.microsoft.com/)
![Platform](https://img.shields.io/badge/platform-Windows%20|%20Linux%20|%20macOS-lightgrey)

---

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/main-window-dark.png">
  <img alt="WorkTracker — main window on macOS" src="docs/images/main-window.png">
</picture>

## About

WorkTracker is a desktop application for tracking the time you spend on work items. There are two ways to use it:

- **GUI** — for Windows, Linux and macOS (Avalonia)
- **CLI** — a terminal client for quick use from the command line

Integration with other systems comes from [plugins](#plugins). The detailed documentation this page links to is in Czech only.

### Main features

- Start, stop, edit and delete work entries, with automatic detection of the Jira ticket
- Day overview with a timeline, totals per project and a daily goal
- Worklog upload to external systems for a day or a week, with a preview, editing before sending and a retry for the entries that failed
- Work suggestions from Jira issues and calendar events
- Resolution of overlapping entries
- Pomodoro with notifications and an optional indication on a Luxafor LED
- Favorites for a quick start
- An icon in the system tray or the menu bar, with a quick panel on Windows and macOS
- Control from a Stream Deck and by AI assistants over MCP
- Czech and English interface, update check

---

## Installation

1. From the [Releases](https://github.com/vesnicancz/work-tracker/releases/latest) page, download the package for your system (Windows x64/ARM64, Linux x64, macOS on Apple Silicon): `WorkTracker-{version}-{platform}.zip` (GUI, a `.dmg` on macOS) or `WorkTracker-CLI-{version}-{platform}.zip`.
2. Extract it and run it (on macOS, drag the application from the `.dmg` to Applications). You need the [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) installed.
3. Plugins are separate `WorkTracker-Plugin-*.zip` packages: extract them into the `plugins/` folder next to the executable (for the GUI on macOS, into `~/Library/Application Support/WorkTracker/plugins/`) and enable them in **Settings → Plugins**.

The macOS build is not signed with an Apple Developer ID certificate, so Gatekeeper blocks it on first launch. How to allow it, and other details, are in the [user guide](docs/user-guide.md#instalace).

## Getting started

Start WorkTracker, type `PROJ-123 What you are working on` into the **New work** field and press Enter. `Ctrl+Shift+W` opens the new entry dialog from anywhere. At the end of the day, click **Submit worklogs**. Everything else is in the [user guide](docs/user-guide.md).

---

## Plugins

| Plugin | Description | Documentation |
|--------|-------------|---------------|
| **Atlassian** | Worklog upload to Tempo and suggestions from Jira | [docs/plugins/atlassian.md](docs/plugins/atlassian.md) |
| **Office 365 Calendar** | Work suggestions from calendar events | [docs/plugins/office365-calendar.md](docs/plugins/office365-calendar.md) |
| **Goran G3** | Worklog upload to Goran G3 | [docs/plugins/goran-g3.md](docs/plugins/goran-g3.md) |
| **Luxafor** | Shows the Pomodoro phase on a Luxafor Bluetooth Pro LED | [docs/plugins/luxafor.md](docs/plugins/luxafor.md) |
| **MCP Server** | Lets AI assistants read and control tracking over MCP | [docs/plugins/mcp.md](docs/plugins/mcp.md) |
| **Stream Deck** | Controls tracking from a Stream Deck + controller | [docs/plugins/stream-deck.md](docs/plugins/stream-deck.md) |

There are four kinds of plugins: worklog upload, work suggestions, status indicators and remote control. How to write your own is in [docs/plugin-development.md](docs/plugin-development.md).

---

## CLI

```bash
WorkTracker.CLI start PROJ-123 "Bug fix" 09:00   # start work (the running entry is stopped)
WorkTracker.CLI stop                             # stop the running entry
WorkTracker.CLI list                             # today's entries
WorkTracker.CLI edit 5 --end=17:30               # edit an entry
WorkTracker.CLI send week                        # send the week's worklogs
```

The output of `list`, `status` and `providers` can also feed scripts: `--json` prints JSON and `--plain` prints one entry per line, with TAB-separated columns and no header. When stdout goes to a pipe or a file, the CLI switches to `--plain` by itself, so `WorkTracker.CLI list | grep PROJ-123` just works.

All commands are described in the [user guide](docs/user-guide.md#cli).

---

## Data and settings

The data (the SQLite database, `settings.json`, logs) is in `%LocalAppData%\WorkTracker\` (Windows), `~/.local/share/WorkTracker/` (Linux) or `~/Library/Application Support/WorkTracker/` (macOS). The database path can be changed in `appsettings.json`, see [Data location](docs/user-guide.md#umístění-dat) in the user guide.

Plugins are enabled and configured in the GUI (**Settings → Plugins**). The CLI uses the same settings; it only needs the plugins in its own `plugins/` folder too. API tokens and passwords are kept in the system credential store (Credential Manager, Keychain, libsecret), not in `settings.json`.

---

## Documentation

- **[User guide](docs/user-guide.md)** — installation, using the GUI and the CLI, troubleshooting
- **[Architecture](docs/architecture.md)** — layers, DI, Result pattern, Unit of Work
- **[Developer guide](docs/developer-guide.md)** — setup, build, tests, migrations, conventions
- **[Plugin development](docs/plugin-development.md)** — how to write your own plugin
- **[Plugins](docs/plugins/)** — configuration reference for the bundled plugins

The application is built on .NET 10 with Clean Architecture: the Avalonia GUI and the CLI on top of the Application and Domain layers, EF Core with SQLite in Infrastructure, and plugins loaded in isolation against the shared `Plugin.Abstractions` contract.

---

## Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and Git.

```bash
git clone https://github.com/vesnicancz/work-tracker.git
cd work-tracker

dotnet build
dotnet test

dotnet run --project src/WorkTracker.Avalonia      # GUI
dotnet run --project src/WorkTracker.CLI -- help   # CLI
```

A Debug build keeps its own data, separate from an installed copy; see [Spouštění aplikací](docs/developer-guide.md#spouštění-aplikací) in the developer guide.

## Contributing

1. Fork the repository
2. Create a feature branch (`git checkout -b feature/new-feature`)
3. Follow the coding standards ([docs/developer-guide.md](docs/developer-guide.md)) and add tests
4. Commit + push, then open a Pull Request against `master`

Report bugs in [GitHub Issues](https://github.com/vesnicancz/work-tracker/issues). Include the application and system version (the **About** page in Settings copies both; `WorkTracker.CLI version` prints the application version), the steps to reproduce and the latest log.

## License

[MIT](LICENSE)
