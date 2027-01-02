# Architektura

WorkTracker je postavený na **Clean Architecture** se čtyřmi vrstvami a plugin systémem. Tento dokument popisuje, jak jsou vrstvy uspořádané, jak komunikují a jaké vzory projekt používá.

Pokud tě zajímá **jak napsat vlastní plugin**, jdi rovnou na [plugin-development.md](plugin-development.md). Pokud hledáš **setup, build a testy**, viz [developer-guide.md](developer-guide.md).

---

## Obsah

1. [Vrstvy a závislosti](#vrstvy-a-závislosti)
2. [Prezentační vrstva: GUI a CLI](#prezentační-vrstva-gui-a-cli)
3. [Plugin systém](#plugin-systém)
4. [Klíčové vzory](#klíčové-vzory)
5. [Datový tok: odeslání worklogů z GUI](#datový-tok-odeslání-worklogů-z-gui)

---

## Vrstvy a závislosti

Závislosti jdou **dovnitř**, nikdy ven:

```
Avalonia, CLI ──> Application ──> Domain
Avalonia, CLI ──> Infrastructure ──> Application, Domain     (jen bootstrap)
                  Application ──> Plugin.Abstractions <── pluginy
```

| Projekt | Za co odpovídá | Smí referencovat |
|---------|----------------|------------------|
| `WorkTracker.Domain` | Entita `WorkEntry`, business pravidla, interface pro čtení a zápis záznamů | nic |
| `WorkTracker.Plugin.Abstractions` | Kontrakt mezi aplikací a pluginy | nic |
| `WorkTracker.Application` | Use cases (`IWorkEntryService`, `IWorklogSubmissionService`), `Result<T>`, DTO a interface toho, co implementuje Infrastructure (`IUnitOfWork`, `ISecureStorage`, `IPluginManager`) | Domain, Plugin.Abstractions |
| `WorkTracker.Infrastructure` | EF Core + SQLite, repository a Unit of Work, úložiště tajemství nad credential storem systému, načítání a běh pluginů, MSAL | Application, Domain |
| `WorkTracker.Avalonia` | GUI pro Windows, Linux a macOS | Application, Infrastructure |
| `WorkTracker.CLI` | Příkazová řádka | Application, Infrastructure |
| `WorkTracker.Plugin.*` (složka `plugins/`) | Jednotlivé pluginy | Plugin.Abstractions |

Co z toho plyne:

- **Domain nezná EF Core, pluginy, DI ani UI**, takže ji jde testovat izolovaně bez mockování. `WorkEntry` má privátní settery, vzniká přes `WorkEntry.Create(...)` a mění se jen svými metodami. Pravidla drží `WorkEntry.IsValid()` (ticket nebo popis je povinný, konec nesmí být před začátkem) a `OverlapResolver`, který spočítá plán úprav kolidujících záznamů. Samotnou kontrolu překryvů proti databázi dělá `WorkEntryService` přes repository.
- **Application nezná EF Core.** `WorkEntryService` používá `IWorkEntryReader` a `IWorkEntryRepository`, ne `DbContext`. Co potřebuje od okolního světa, popisuje vlastním interface a implementaci dostane z Infrastructure.
- **Infrastructure je pro GUI a CLI jen bootstrap.** Oba zavolají `AddInfrastructure(configuration)`, která sama zavolá `AddApplication()` a je jediným vstupem pro registraci služeb mimo UI. Start pak obstarají `DatabaseInitializer` a `PluginStartup`. Dál frontendy pracují jen s interface z Application.
- **GUI ani CLI neznají implementace pluginů.** Mluví s `IWorklogSubmissionService` a `IPluginManager` a používají jen typy z Plugin.Abstractions. Na projekty pluginů odkazují s `ReferenceOutputAssembly="false"`, tedy jen kvůli pořadí buildu.
- **Plugin vidí aplikaci jen přes Plugin.Abstractions**, aby nemusel referencovat Application. Kompatibilitu hlídá major verze kontraktu (viz [Hledání pluginů](#hledání-pluginů)).

### Co pravidla hlídá

Pravidla hlídá `WorkTracker.Architecture.Tests`. Čte soubory projektů, ne přeložené assembly, protože nepoužitou referenci překladač z metadat vynechá a právě ta má být vidět. Testy kontrolují, že:

- každý projekt ze `src/` a `plugins/` referencuje jen to, co mu povoluje tabulka výše; nový projekt mimo pluginy test shodí, dokud mu někdo povolené reference neurčí; nový plugin smí jen na Plugin.Abstractions,
- Domain, Plugin.Abstractions a Application nepoužívají balíčky Avalonia, Entity Framework Core ani Spectre.Console,
- složky `ViewModels/`, `Orchestrators/`, `Models/` a `Helpers/` v projektu Avalonia nepoužívají Avalonii ani `App`,
- orchestrátory nepoužívají ViewModely (berou a vrací obyčejná data, aby ViewModel jednoho view neskončil sdílený v cache nebo u pluginu),
- `ApplicationLifetime` používá jen `App.axaml.cs` a `MainWindowAccessor`; všichni ostatní jdou k hlavnímu oknu přes něj.

---

## Prezentační vrstva: GUI a CLI

Nad stejnou Application stojí dva nezávislé frontendy: **Avalonia** jako desktopové GUI a **CLI** pro skripty a automatizaci. Sdílejí databázi i uživatelské nastavení (povolené pluginy a jejich konfiguraci zapisuje GUI, CLI je jen čte) a můžou běžet zároveň. Proto zápisy chrání transakce, viz [Unit of Work](#unit-of-work).

### GUI (`src/WorkTracker.Avalonia`)

`App` nejdřív ukáže prázdné nastylované hlavní okno (při startu do oznamovací oblasti žádné) a teprve potom sestaví DI host, zmigruje databázi a spustí pluginy, aby start působil rychle. Sestavení hostu a start pluginů běží na pozadí.

ViewModely žijí v projektu `WorkTracker.Avalonia` ve složce `ViewModels/`, ale Avalonii ani `App` nepoužívají. Totéž platí pro `Orchestrators/`, `Models/` a `Helpers/`. Vlákna řeší přes `IUiDispatcher` a barvy styly v XAML. Protože to všechno leží v jednom projektu s okny, nehlídá to překladač, ale test v `WorkTracker.Architecture.Tests`. Platformní služby ve složce `Services/` Avalonii používat smějí.

ViewModely stojí na `ObservableObject` z `CommunityToolkit.Mvvm` a jsou tenké: akci předají [orchestrátoru](#orchestrátory) nebo přímo službě z Application.

Views jsou pro Windows, macOS i Linux společné a odkazují jen na design tokeny a třídy stylů. Tokeny a styly každé platformy leží v `Resources/Platforms/` a při startu je vybere `PlatformDesign`; podrobnosti jsou v [developer-guide.md](developer-guide.md#vzhled-podle-platformy).

### CLI (`src/WorkTracker.CLI`)

Jeden proces na jeden příkaz. Příkazy rozděluje `Program.cs` ručně a provádí je `CommandHandler`, tabulky a hlášky jdou přes Spectre.Console, výstup pro skripty (`--json`, `--plain`) rovnou na stdout.

Co se má před příkazem nastartovat, říká `CliCommandRequirements`: migrace databáze ani přihlašování pluginů nemají stát v cestě příkazu, který je nepotřebuje. Spuštění pluginu má navíc účinky mimo proces (upload plugin se připojí k serveru, status indikátor by převzal LED, kterou právě používá běžící GUI). Proto CLI spustí jediný plugin, a to upload plugin, do kterého posílá `send`; `providers` načtené pluginy jen vypíše a žádný nespouští.

---

## Plugin systém

Tady je pohled ze strany aplikace: jak se pluginy načítají, izolují a spouštějí. Jak plugin napsat, popisuje [plugin-development.md](plugin-development.md).

Kontrakt je v samostatné knihovně `WorkTracker.Plugin.Abstractions`. Plugin implementuje `IPlugin` a jeden ze čtyř druhů:

- **`IWorklogUploadPlugin`** — odesílá worklogy (např. Tempo),
- **`IWorkSuggestionPlugin`** — navrhuje práci (např. Jira issues, události z kalendáře),
- **`IStatusIndicatorPlugin`** — ovládá fyzický indikátor stavu (např. Luxafor LED),
- **`IRemoteControlPlugin`** — externí ovladač běžícího GUI (např. Stream Deck, MCP server).

Na straně aplikace stojí `PluginManager` (registr, povolení, životní cyklus) a `PluginLoader` (hledání souborů, načtení assembly, vytvoření instance). Zbytek aplikace je zná jen jako `IPluginManager`.

### Hledání pluginů

`PluginLoader` rekurzivně prohledá adresáře z `Plugins:Directories` (výchozí je složka `plugins/` vedle aplikace, uvnitř macOS `.app` v datové složce) a hledá soubory `WorkTracker.Plugin.*.dll`, kromě samotné `WorkTracker.Plugin.Abstractions.dll`.

Před načtením každého souboru přečte z jeho metadat, bez spuštění kódu pluginu, referenci na `WorkTracker.Plugin.Abstractions`. MinVer dává `AssemblyVersion` ve tvaru `{major}.0.0.0`, takže se porovnává jen major verze. **Nekompatibilní změna kontraktu proto patří jen do nové major verze aplikace.** Plugin s jinou major verzí se nenačte a skončí v `PluginManager.IncompatiblePlugins`; `PluginStartup` ho vrátí volajícímu, GUI ho oznámí a CLI vypíše. Id takového pluginu není známé, takže se pojmenuje podle souboru a hlásí se i vypnutý. Jeho uložené nastavení zůstává beze změny.

### Izolace: AssemblyLoadContext

Každá plugin assembly se načítá do vlastního `PluginLoadContext` (dědí `AssemblyLoadContext(isCollectible: true)`):

- **Sdílené assembly** — pro každou assembly, která už je načtená v Default contextu (typicky `WorkTracker.Plugin.Abstractions`, `Microsoft.Extensions.*`, runtime), vrátí override `Load` → `null` a použije se hostitelova kopie. Porovnává se jen jméno (`AssemblyName.ReferenceMatchesDefinition`), ne verze; major verzi kontraktu hlídá už [hledání pluginů](#hledání-pluginů). Pevný seznam neexistuje — sdílí se cokoli, co hostitel v tu chvíli načetl.
- **Ostatní závislosti** plugin nese vedle sebe ve své výstupní složce a `AssemblyDependencyResolver` je řeší lokálně.
- Kontext je **collectible** → lze ho unloadnout přes `PluginManager.UnloadPluginAsync`. Aplikace to dnes dělá jen při ukončení (`UnloadAllPluginsAsync`); vypnutí pluginu v Nastavení ukončí jeho běžící instanci, ale assembly zůstane načtená a výměna DLL vyžaduje restart.

Důsledek: plugin může mít vlastní verzi závislosti, kterou hostitel nenačetl. U assembly, kterou už hostitel načetl, dostane vždy hostitelovu verzi.

### DI pro pluginy

`PluginManager` staví pro pluginy vlastní `ServiceCollection`, oddělenou od služeb aplikace. Obsahuje jen `ILoggerFactory` / `ILogger<T>`, `IHttpClientFactory` a `ITokenProviderFactory` (MSAL, implementace v `Infrastructure/Auth/`). Služby aplikace ani databázi tak plugin z DI nedostane.

Jeden `ServiceProvider` sdílejí všechny pluginy. Instance vzniká přes `ActivatorUtilities.CreateInstance`, takže konstruktor může brát libovolnou kombinaci těchto služeb.

### Životní cyklus

```
Discover → Kontrola major verze kontraktu
        → Load assembly do PluginLoadContext
        → Instantiate(DI)               (neinicializovaná instance, jen jako IPluginDescriptor)
        → Register in _plugins

Start (jen povolené pluginy; nový plugin je vypnutý):
        → Nová instance (DI)
        → InitializeAsync(config, ct)
            └ ValidateConfigurationAsync
            └ OnInitializeAsync (hook)
        → Běžící instance, PluginStarted

Změna konfigurace:
        → Start nové instance, výměna, ShutdownAsync staré
          (když nová selže, stará běží dál; status indikátor drží zařízení, takže se stará zastaví nejdřív)

Vypnutí pluginu:
        → ShutdownAsync běžící instance
            └ OnShutdownAsync (hook)
            └ DisposeAsync

Unload:
        → ShutdownAsync běžící instance i descriptoru
        → Remove from _plugins
        → PluginLoadContext.Unload()  (jen když kontext nesdílí jiný plugin)
```

**Jedna instance, jedna konfigurace.** `InitializeAsync` proběhne na instanci nejvýš jednou. Od každého pluginu drží `PluginManager` jednu neinicializovanou instanci jako `IPluginDescriptor` (metadata, pole konfigurace, validace) a vedle ní tu běžící. `WorklogUploadPlugins`, `GetPlugin` a podobné vrací jen běžící instance, `LoadedPlugins` a `EnabledWorklogUploadPlugins` descriptory. Po startu instance vyvolá `PluginManager` událost `PluginStarted`; Pomodoro podle ní nové instanci indikátoru nastaví aktuální fázi.

Instance tak běží na jedné konfiguraci po celý život. Co volající dostane přes `WorklogUploadPlugins` nebo `GetPlugin`, si konfiguraci pod rukama nezmění, a plugin nemusí řešit výměnu klientů ani návrat k předchozímu stavu. Spouštění a zastavování se v `PluginManager` střídá přes jeden zámek, takže uložení Nastavení během startu aplikace nespustí jeden plugin dvakrát. Výměna na běžící volání nečeká, takže volání na staré instanci může selhat. V praxi se to týká jen návrhů, které selhání hlásí po pluginech; odeslání a Nastavení nejdou otevřít zároveň.

Dvě věci do schématu nepatří:

- **Konfigurace.** Odkud se bere, určuje jediné místo, `PluginConfigurationSource`: uložená v uživatelském nastavení platí celá, sekce `Plugins:<id>` z configu dává jen počáteční hodnoty. Používá ji start i dialog Nastavení.
- **Remote control.** `IRemoteControlPlugin` nedostane svůj `IRemoteControlHost` z DI, ale v `AttachAsync`, protože implementace hosta žije v projektu Avalonia. Běžící pluginy připojuje `IRemoteControlCoordinator`. CLI to nedělá nikdy, takže tam tyhle pluginy nic neovládají.

---

## Klíčové vzory

### Result pattern

Use cases nevyhazují výjimky pro business chyby, vrací `Result` nebo `Result<T>`. Volající (ViewModel, orchestrátor, `CommandHandler`) zkontroluje `IsSuccess` / `IsFailure` a chybu ukáže. Chyba může nést `ResultError` s kódem, podle kterého ji GUI přeloží. Stejně se chovají pluginy: vrací `PluginResult<T>` s kategorií chyby; u odesílání worklogů ho Application převádí na `Result<T>`.

**Výjimky** jsou vyhrazeny pro:
- programátorské chyby (`ArgumentNullException`, invarianty)
- skutečná selhání infrastruktury (I/O, `DbException`) — ty probublají až k handlerům; GUI je loguje, CLI je vypíše na stderr

### Unit of Work

`IUnitOfWork` obaluje zápisy a kontroly, na kterých závisí, do jedné EF Core transakce (`IDbContextTransaction`). Jde přes něj každý zápis ve `WorkEntryService`: SQLite transakce si bere zámek pro zápis hned na začátku (`BEGIN IMMEDIATE`), takže se GUI a CLI nemůžou dostat mezi kontrolu a zápis. Pojistkou je unikátní index `IX_WorkEntries_IsActive` s filtrem `IsActive = 1`, který druhý běžící záznam odmítne i na úrovni databáze.

Typicky se v jedné transakci mění víc záznamů: start nového záznamu zároveň zastaví ten běžící a vytvoření nebo úprava s překryvem zároveň ořízne, smaže nebo rozdělí kolidující záznamy.

Bez zavolání `SaveChangesAsync` se transakce při uvolnění UoW vrátí zpět. Mimo UoW se jen čte, přes `WorkEntryReader`, kde si každá operace sama otevře `DbContext` z factory.

Jak Unit of Work použít v kódu, ukazuje [developer-guide.md](developer-guide.md#unit-of-work--kdy-a-jak).

### Factory místo scoped DbContext

WorkTracker nepoužívá scoped `DbContext` jako ASP.NET Core, protože aplikace není request‑driven: v dlouho běžícím GUI by jeden kontext žil příliš dlouho a sdílelo by ho víc souběžných operací. V DI je proto `IDbContextFactory<WorkTrackerDbContext>` a každá operace (`WorkEntryReader`) nebo transakce (`UnitOfWork`) si z něj vezme vlastní krátce žijící kontext.

### Databáze na vyměnitelném disku

Databáze může ležet i na vyměnitelném disku. Proto se při startu vynucuje `journal_mode=DELETE` místo WAL, volitelné `Database:Pooling = false` (výchozí `true`) zavírá soubor po každé operaci a nedosažitelnou databázi hlásí `DatabaseInitializer` jako `DatabaseUnavailableException`, po které GUI nabídne zkusit start znovu. Před čekající migrací se databáze zkopíruje vedle sebe (`DatabaseMigrationBackup`); když se to nepovede, migrace neběží.

### Orchestrátory

Orchestrátor (složka `Orchestrators/` projektu Avalonia) skrývá před ViewModelem workflow, které:

- má dialog (orchestrátor ho smí vyvolat jen přes `IDialogService`, samotný dialog otevírá `DialogService`),
- kombinuje víc služeb (sestav náhled → odešli),
- má retry nebo recovery logiku.

Bez něj by to všechno skončilo ve ViewModelu a orchestrace by se míchala s prezentační logikou. Většina orchestrátorů je bez stavu, výjimkou je `CachedWorkSuggestionOrchestrator`, který drží cache návrhů.

### Šablonová metoda v pluginech

`PluginBase` implementuje `InitializeAsync`, `ShutdownAsync` a validaci konfigurace jako šablonové metody: pořadí kroků a stav drží base class a autor pluginu přepisuje jen hooks (`OnInitializeAsync`, `OnShutdownAsync`, `OnValidateConfigurationAsync`, `OnDisposeAsync`). Po úspěšné inicializaci vyhodí další volání `InitializeAsync` na téže instanci `InvalidOperationException`. Podrobnosti jsou v [plugin-development.md](plugin-development.md#životní-cyklus).

---

## Datový tok: odeslání worklogů z GUI

Jako ilustraci vezmeme odeslání záznamů jednoho dne z GUI do Tempa:

1. **ViewModel** — `MainViewModel` na příkaz **Odeslat worklogy** zavolá `IDialogService.ShowSubmitWorklogDialogAsync`. `DialogService` vytvoří `SubmitWorklogViewModel` a ukáže dialog.
2. **Náhled** — `SubmitWorklogViewModel` si přes `WorklogSubmissionOrchestrator.LoadPreviewAsync` řekne o `IWorklogSubmissionService.PreviewAsync(period, mode, ct)`. Služba načte záznamy období přes `IWorkEntryService`, ponechá jen dokončené, převede je na `WorklogDto` a v módu **Aggregated** je po dnech sečte podle ticketu a popisu. Vrátí jeden `WorklogSubmissionDto` na každý den.
3. **Volba pluginu a módu** — nabídku dává `GetAvailableProviders`: `ProviderInfo` z descriptorů povolených upload pluginů, včetně podporovaných módů (`SupportedModes`) a povinných polí (`RequiredFields`). Dialog tak ví, co plugin umí a kterému řádku něco chybí, aniž by sáhl na běžící instanci.
4. **Odeslání** — ViewModel převede zaškrtnuté řádky zpět na `WorklogDto` a orchestrátor je předá `IWorklogSubmissionService.SubmitCustomWorklogsAsync(worklogs, providerId, mode, ct)`.
5. **Application** — `PluginBasedWorklogSubmissionService` si od `IPluginManager` vezme běžící instanci pluginu a ověří, že mód podporuje. Řádky, které neprojdou `IWorklogValidator` nebo jim chybí povinné pole pluginu, vyřadí. Zbytek převede na `PluginWorklogEntry` a zavolá `plugin.UploadWorklogsAsync(entries, mode, ct)`.
6. **Plugin** — `TempoWorklogPlugin` pošle záznamy do Tempo REST API a vrátí `PluginResult<WorklogSubmissionResult>` s počty a chybami. Chyba nese `WorklogIndex`, pozici záznamu v seznamu, který plugin dostal.
7. **Zpět v Application** — služba převede výsledek na `Result<SubmissionResult>`, pozice chyb přepočítá na seznam, který poslal volající (vyřazené řádky plugin nedostal), a vyřazené řádky přidá jako neúspěšné.
8. **Zpět v GUI** — orchestrátor vrátí `SubmissionOutcome` se stavovou zprávou a chybami podle pozice, `SubmitWorklogViewModel` označí chybné řádky a nabídne odeslat znovu jen ty.

CLI `send` jde kratší cestou: `CommandHandler` volá `IWorklogSubmissionService.SubmitAsync(period, providerId, ct)`, která záznamy načte stejně jako náhled, projde stejnou validací a odešle je v módu Timed.

Na toku je vidět:

- **Vrstvy**: ViewModel → orchestrátor → služba z Application → plugin (přes abstrakci).
- **Oddělení**: Application nezná HTTP ani Tempo API, jen `IWorklogUploadPlugin`.
- **Result pattern**: na každé hranici se chyby předávají jako data, ne jako výjimky.
- **Izolace pluginu**: implementace Tempa leží ve `WorkTracker.Plugin.Atlassian.dll` ve složce `plugins/` a aplikace na ni v kódu neodkazuje.
