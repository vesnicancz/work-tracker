# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build & Test Commands

```bash
dotnet build                    # Build entire solution
dotnet test                     # Run all tests (~2700 tests, xUnit v3 + Moq + FluentAssertions)
dotnet test -- --filter-method "*MethodName*"     # Run single test (MTP runner, xUnit v3 filters)
dotnet test --project tests/WorkTracker.Domain.Tests   # Run one test project
```

**EF Core migrations** (use Avalonia as startup project — it is the only one referencing `Microsoft.EntityFrameworkCore.Design`):
```bash
dotnet ef migrations add MigrationName --project src/WorkTracker.Infrastructure --startup-project src/WorkTracker.Avalonia
dotnet ef database update --project src/WorkTracker.Infrastructure --startup-project src/WorkTracker.Avalonia
```

**Publish:**
```bash
dotnet publish src/WorkTracker.Avalonia -c Release -r win-x64
dotnet publish src/WorkTracker.CLI -c Release -r win-x64
```

## Architecture

Clean Architecture with 4 layers + plugin system. Dependencies flow inward only.

```
Avalonia (GUI: views, ViewModels, Orchestrators, Services)
  └─ Application (use cases, IWorkEntryService, Result<T>, DTOs)
       └─ Domain (WorkEntry entity, repository interfaces, business rules)

CLI ─> Application
Avalonia, CLI ─> Infrastructure (bootstrap only: AddInfrastructure, DB + plugin init)

Plugin.Abstractions (IPlugin, IWorklogUploadPlugin, IWorkSuggestionPlugin, IStatusIndicatorPlugin, IRemoteControlPlugin)
  └─ Referenced by: Application (Infrastructure transitively), individual plugin projects
```

**Key layers:**
- **Domain** — Pure business rules, no dependencies. Defines `IWorkEntryReader` and `IWorkEntryRepository`.
- **Application** — Orchestrates use cases. Uses `Result<T>` for error handling (no exceptions for business logic). Registers services via `DependencyInjection.AddApplication()`.
- **Infrastructure** — EF Core/SQLite, `PluginManager`, repository implementations. Registers everything via `DependencyInjection.AddInfrastructure()` (which calls `AddApplication()` internally).
- **Presentation** — Avalonia (cross-platform GUI: views, ViewModels on CommunityToolkit.Mvvm, Orchestrators that coordinate services, `ILocalizationService`, `ISettingsService`) and CLI (Spectre.Console, goes straight to Application). Each has its own DI setup in `Program.cs` / `App.axaml.cs`.

## Plugin System

Plugins load in isolated `AssemblyLoadContext` from the `Plugins:Directories` config (default `plugins/` next to the executable; inside a macOS `.app` the app-data directory; Development adds the plugins' `bin/Debug` (in the CLI without MCP and Stream Deck)). Four plugin interfaces extend `IPlugin : IAsyncDisposable` (upload and suggestion via `ITestablePlugin`):

- **`IWorklogUploadPlugin`** — Upload worklogs (e.g., Tempo)
- **`IWorkSuggestionPlugin`** — Suggest work items (e.g., Jira issues)
- **`IStatusIndicatorPlugin`** — Physical status indicators (e.g., Luxafor LED)
- **`IRemoteControlPlugin`** — External controllers driving the running GUI (e.g., Stream Deck, MCP). Gets its `IRemoteControlHost` from `AttachAsync`, not from DI, because the implementation lives in the Avalonia project. `IRemoteControlCoordinator` attaches the running ones; the CLI never does, so these plugins are inert there.

**Plugin DI & lifecycle:**
- Plugins are instantiated via `ActivatorUtilities.CreateInstance` from a plugin-scoped `ServiceCollection` (built in `PluginManager`).
- Constructor injection provides: `ILogger<T>`, `IHttpClientFactory`, `ITokenProviderFactory`. No `Activator.CreateInstance`; by convention no parameterless constructors either.
- `PluginBase(ILogger)` is the abstract base — provides configuration management, validation (regex), lifecycle hooks (`OnInitializeAsync`, `OnShutdownAsync`, `OnDisposeAsync`).
- `ShutdownAsync()` calls `OnShutdownAsync()` → `DisposeAsync()` (→ `OnDisposeAsync()`) automatically.
- **One instance, one configuration.** `InitializeAsync` runs at most once per instance. `PluginManager` keeps one uninitialized instance per plugin as its `IPluginDescriptor` (metadata, fields, validation) and runs another: a changed configuration starts a new instance and replaces the old one, disabling shuts it down. `WorklogUploadPlugins` and the like return only running instances, `EnabledWorklogUploadPlugins` and `LoadedPlugins` return descriptors. A status indicator holds a device, so its old instance stops first, and `PluginStarted` lets Pomodoro repaint the new one.
- `PluginResult<T>` includes `PluginErrorCategory` enum (`Validation`, `Network`, `Authentication`, `NotFound`, `Internal`).
- `ITestablePlugin.TestConnectionAsync(IProgress<string>?, CancellationToken)` — single method with optional progress.

**Infrastructure:**
- `PluginLoader` — discovers plugin DLLs, loads assemblies, instantiates via DI.
- `PluginManager` — registration, enabled/disabled state, lifecycle, filtering by type.
- `MsalTokenProviderFactory` / `MsalTokenProvider` — shared MSAL auth (cross-platform encrypted token cache via `Microsoft.Identity.Client.Extensions.Msal`, device code or system browser flow chosen per plugin via `InteractiveAuthFlow`) for plugins needing Azure AD. Lives in `Infrastructure/Auth/`.

**Plugin configuration** is primarily persisted in the user settings file, with `appsettings.json` (under the `Plugins` section) used only as an initial fallback.

Existing plugins: `Plugin.Atlassian` (Tempo + Jira), `Plugin.Office365Calendar`, `Plugin.GoranG3`, `Plugin.Luxafor`, `Plugin.FileDump` (worklogs into a file, for development only, not released), `Plugin.Mcp` (MCP server on localhost inside the GUI), `Plugin.StreamDeck` (its Stream Deck app counterpart is the TypeScript project in `streamdeck-plugin/`, connected over a named pipe).

## Conventions

- **.NET 10 / C# 14** (compiler default, no `LangVersion` set), nullable reference types enabled, `TreatWarningsAsErrors = true`
- **Central Package Management** via `Directory.Packages.props` — use `<PackageReference Include="..." />` without Version in `.csproj` files
- **Naming**: interfaces `IName`, private fields `_camelCase`, types `PascalCase` (configured in `.editorconfig`; IDE-only — `EnforceCodeStyleInBuild` is off, so the build does not enforce them)
- **ViewModels stay free of the UI framework** — `ViewModels/`, `Orchestrators/`, `Models/` and `Helpers/` in the Avalonia project don't use Avalonia or `App` (checked by `WorkTracker.Architecture.Tests`), so they can be tested without a UI. Threads go through `IUiDispatcher`, the clipboard through `IClipboardService`, colors through styles.
- **Look per platform** — the views are shared and refer only to design tokens. `PlatformDesign` loads the tokens and styles of the running system from `Resources/Platforms/` (Linux takes the Windows ones with an opaque window and the desktop's title bar); both token files define the same keys, light and dark. `AppearanceService` sets the light/dark variant and derives the accent brushes.
- **DI registration** is centralized: `Application/DependencyInjection.cs` and `Infrastructure/DependencyInjection.cs`; orchestrators and some services register through `AddPresentationServices()` in `Avalonia/PresentationServices.cs`, the rest and all platform services in `App.ConfigureAppServices`. Infrastructure's `AddInfrastructure()` is the single entry point for non-UI services.
- **Database** uses `IDbContextFactory<WorkTrackerDbContext>` (not scoped DbContext). SQLite stored in `%LocalAppData%\WorkTracker\` (Debug builds: `worktracker-dev.db` next to the binary).
- **Unit of Work** (`IUnitOfWork` / `IUnitOfWorkFactory` in `Application/Interfaces/`) wraps every write of `WorkEntryService` and the checks it depends on in an explicit `IDbContextTransaction`, which takes the SQLite write lock up front so the GUI and the CLI can't both pass a check. `IUnitOfWorkFactory.CreateAsync` opens the transaction; `IUnitOfWork.SaveChangesAsync` flushes changes and commits; disposing without calling `SaveChangesAsync` triggers a transaction rollback. `IWorkEntryRepository` exists only inside a UoW, which owns its context and the commit. Reads outside of one go through the transient `IWorkEntryReader`, each opening its own context. Before pending migrations run, `DatabaseMigrationBackup` copies the database next to itself; migrations must cope with existing rows that today's rules wouldn't let in, and any that touch data get a case in `ExistingDatabaseMigrationTests`.
- **Secure storage** for API tokens via `ISecureStorage` (OS credential manager).

## CI/CD

GitHub Actions: `dotnet.yml` (build + test on push/PR to master, including `streamdeck-plugin/`), `release.yml` (multi-platform publish on `v*` tag push). Build and test run on Linux, Windows and macOS for every push and PR; the release job tests on ubuntu-latest and publishes Avalonia on Windows, Linux and macOS.
