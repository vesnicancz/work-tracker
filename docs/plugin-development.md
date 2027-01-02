# Vývoj pluginů

Průvodce pro autory pluginů. Pokud tě zajímá **jak plugin systém funguje interně** (AssemblyLoadContext, DI, lifecycle), viz [architecture.md § Plugin systém](architecture.md#plugin-systém).

---

## Obsah

1. [Co je plugin](#co-je-plugin)
2. [Čtyři typy pluginů](#čtyři-typy-pluginů)
3. [Quick start: minimální plugin](#quick-start-minimální-plugin)
4. [PluginBase a base classes](#pluginbase-a-base-classes)
5. [Životní cyklus](#životní-cyklus)
6. [Metadata](#metadata)
7. [Konfigurace](#konfigurace)
8. [ITestablePlugin a test connection](#itestableplugin-a-test-connection)
9. [Plugin result a kategorizace chyb](#plugin-result-a-kategorizace-chyb)
10. [Autentizace: ITokenProviderFactory a interaktivní přihlášení](#autentizace-itokenproviderfactory-a-interaktivní-přihlášení)
11. [Dependency injection v pluginech](#dependency-injection-v-pluginech)
12. [Balení a deployment](#balení-a-deployment)
13. [Testování pluginu](#testování-pluginu)
14. [Referenční pluginy](#referenční-pluginy)

---

## Co je plugin

Plugin je samostatná .NET knihovna (`.dll`), která implementuje jedno nebo více rozhraní z `WorkTracker.Plugin.Abstractions` a přidává do aplikace nové schopnosti:

- Odesílání worklogů do externího systému (Tempo, Goran G3, jiný ERP)
- Návrhy práce z externího zdroje (Jira, kalendář, ticketing systém)
- Ovládání fyzických indikátorů (LED, status tabule)
- Ovládání běžící aplikace z externího zařízení nebo programu (Stream Deck, MCP)

Plugin žije ve své vlastní izolované assembly a nese si své závislosti, takže jde vydávat nezávisle na aplikaci. Aplikace ho načte při startu z adresáře pluginů (viz [§ Balení a deployment](#balení-a-deployment)); výměna DLL proto vyžaduje restart.

Nově nalezený plugin je **ve výchozím stavu vypnutý** — uživatel ho musí povolit v **Nastavení → Pluginy**.

---

## Čtyři typy pluginů

| Typ | Rozhraní | Base class | Kdy použít |
|-----|----------|------------|------------|
| **Worklog Upload** | `IWorklogUploadPlugin` | `WorklogUploadPluginBase` | Chceš odesílat worklogy do externího systému. |
| **Work Suggestion** | `IWorkSuggestionPlugin` | `WorkSuggestionPluginBase` | Chceš aplikaci dodat návrhy práce do panelu návrhů. |
| **Status Indicator** | `IStatusIndicatorPlugin` | `StatusIndicatorPluginBase` | Chceš reagovat na Pomodoro fáze ovládáním externího zařízení. |
| **Remote Control** | `IRemoteControlPlugin` | `RemoteControlPluginBase` | Chceš běžící aplikaci číst a ovládat z externího zařízení. |

Jedna třída může implementovat **víc** rozhraní (např. Luxafor: `StatusIndicatorPluginBase` + `ITestablePlugin`) a jedna DLL může obsahovat **víc** pluginových tříd — loader instanciuje každou neabstraktní třídu implementující `IPlugin`. Každá je pak samostatný plugin s vlastním `Id` (např. `Plugin.Atlassian` obsahuje `TempoWorklogPlugin` a `JiraSuggestionsPlugin`, které používají společnou třídu `JiraClient`).

---

## Quick start: minimální plugin

Vytvoříme jednoduchý worklog upload plugin, který „odešle“ záznamy do souboru na disku. Hotový je v repu jako `plugins/WorkTracker.Plugin.FileDump` a hodí se i k vyzkoušení odeslání bez skutečného cílového systému; v Debug buildu ho aplikace načítá, s vydáním se nedodává.

### 1. Projekt

```bash
dotnet new classlib -n WorkTracker.Plugin.FileDump -o plugins/WorkTracker.Plugin.FileDump
```

V `.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <!-- Zkopíruje NuGet závislosti do výstupu buildu, takže plugin jde načíst přímo z bin/ -->
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
  </PropertyGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\WorkTracker.Plugin.Abstractions\WorkTracker.Plugin.Abstractions.csproj" />
  </ItemGroup>

</Project>
```

Tenhle základ mají csproj všech referenčních pluginů, některé k němu přidávají vlastní závislosti a `InternalsVisibleTo`. `TargetFramework` (`net10.0`), `Nullable` a `ImplicitUsings` dodá v repu `Directory.Build.props`, verze balíčků `Directory.Packages.props`; mimo repo si je doplň sám. `Microsoft.Extensions.Logging.Abstractions` přijde tranzitivně přes `WorkTracker.Plugin.Abstractions`.

> **Kopie `WorkTracker.Plugin.Abstractions.dll` vedle pluginu nevadí.** Loader ji při hledání pluginů přeskočí a plugin vždy dostane tu, kterou má načtenou aplikace (viz [§ Balení a deployment](#balení-a-deployment)). `<Private>false</Private>` na referenci by jen zmenšilo balíček.

### 2. Třída pluginu

```csharp
using System.Text.Json;
using Microsoft.Extensions.Logging;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Plugin.FileDump;

/// <summary>
/// Appends submitted worklogs to a file, one JSON object per line. It stands in for a real target
/// system when trying out a submission, and is the example of the plugin guide.
/// </summary>
public sealed class FileDumpWorklogPlugin(ILogger<FileDumpWorklogPlugin> logger) : WorklogUploadPluginBase(logger)
{
    private const string OutputPathKey = "OutputPath";

    public override PluginMetadata Metadata => new()
    {
        Id = "filedump.worklog",
        Name = "File Dump",
        Version = new Version(1, 0, 0),
        Author = "WorkTracker Team",
        Description = "Appends worklogs to a file, one JSON object per line. For trying out a submission without a real target system.",
        IconName = "file-json",
        IconColor = "#8E8E93",
        Tags = ["file", "export", "worklog"]
    };

    public override WorklogSubmissionMode SupportedModes =>
        WorklogSubmissionMode.Timed | WorklogSubmissionMode.Aggregated;

    public override IReadOnlyList<PluginConfigurationField> GetConfigurationFields() =>
    [
        new()
        {
            Key = OutputPathKey,
            Label = "Output file",
            Description = "The file the worklogs are appended to. Its directory has to exist.",
            Type = PluginConfigurationFieldType.Text,
            IsRequired = true,
            Placeholder = "worklogs.ndjson"
        }
    ];

    public override async Task<PluginResult<bool>> TestConnectionAsync(IProgress<string>? progress, CancellationToken cancellationToken)
    {
        var path = GetRequiredConfigValue(OutputPathKey);
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!Directory.Exists(directory))
            {
                return PluginResult<bool>.Failure($"The directory {directory} does not exist.", PluginErrorCategory.Validation);
            }

            // Opening for writing shows whether the file can be written; nothing is added to it
            await using (File.Open(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite))
            {
            }

            return PluginResult<bool>.Success(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Logger.LogError(ex, "The output file {Path} cannot be written", path);
            return PluginResult<bool>.Failure(ex.Message, PluginErrorCategory.Internal);
        }
    }

    public override async Task<PluginResult<bool>> UploadWorklogAsync(PluginWorklogEntry worklog, CancellationToken cancellationToken)
    {
        var path = GetRequiredConfigValue(OutputPathKey);
        try
        {
            // One object per line, so appending keeps the file valid
            var line = JsonSerializer.Serialize(worklog) + Environment.NewLine;
            await File.AppendAllTextAsync(path, line, cancellationToken);
            return PluginResult<bool>.Success(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.LogError(ex, "Writing the worklog for ticket {Ticket} failed", worklog.TicketId);
            return PluginResult<bool>.Failure(ex.Message, PluginErrorCategory.Internal);
        }
    }
}
```

### 3. Build a nasazení

V Debug buildu načítá Avalonia pluginy z adresářů v `src/WorkTracker.Avalonia/appsettings.Development.json` (`Plugins:Directories`); CLI má vlastní seznam v `src/WorkTracker.CLI/appsettings.Development.json`. Přidej tam výstup nového pluginu (File Dump tam už je; aby se plugin sestavoval s aplikací, viz [developer-guide.md](developer-guide.md#pluginy-při-vývoji)) a stačí ho buildnout:

```json
"../../../../../plugins/WorkTracker.Plugin.FileDump/bin/Debug/net10.0"
```

```bash
dotnet build plugins/WorkTracker.Plugin.FileDump
```

Druhá možnost, místo záznamu v `appsettings.Development.json` (dvě kopie se stejným `Id` se perou a načte se jen první), je publikovat plugin do `plugins/` vedle binárky aplikace:

```bash
dotnet publish plugins/WorkTracker.Plugin.FileDump -c Debug \
  -o src/WorkTracker.Avalonia/bin/Debug/net10.0/plugins/WorkTracker.Plugin.FileDump
```

Spusť Avalonia aplikaci — plugin se objeví v **Nastavení → Pluginy** jako „File Dump“, zatím vypnutý. Otevři ho, zapni jeho přepínač, zadej cestu k souboru, klikni na **Otestovat připojení** (test běží s neuloženými hodnotami z formuláře) a pak na **Použít**. Pak v hlavním okně klikni na **Odeslat worklogy**, vyber „File Dump“ a odešli.

Při ladění z IDE nastav Avalonia jako startup projekt. Plugin se načítá z `bin/Debug` i s `.pdb`, takže breakpointy v něm fungují.

---

## PluginBase a base classes

Neimplementuj `IPlugin` přímo. Použij **base class** — ušetří ti práci s validací, stavem, disposením a loggingem.

### `PluginBase`

Abstraktní třída pro **všechny** pluginy. `IPlugin` dědí `IAsyncDisposable` a `PluginBase` ho implementuje za tebe, vlastní úklid patří do `OnDisposeAsync`. Klíčové členy:

```csharp
public abstract class PluginBase(ILogger logger) : IPlugin
{
    protected ILogger Logger { get; }
    protected IDictionary<string, string> Configuration { get; }
    protected bool IsInitialized { get; }

    // Override:
    public abstract PluginMetadata Metadata { get; }
    public abstract IReadOnlyList<PluginConfigurationField> GetConfigurationFields();

    // Hooks — přepiš jen to, co potřebuješ:
    protected virtual Task<bool> OnInitializeAsync(
        IDictionary<string, string> configuration,
        CancellationToken cancellationToken) => Task.FromResult(true);
    protected virtual Task OnShutdownAsync() => Task.CompletedTask;
    protected virtual Task<PluginValidationResult> OnValidateConfigurationAsync(
        IDictionary<string, string> configuration,
        CancellationToken cancellationToken) => Task.FromResult(PluginValidationResult.Success());
    protected virtual ValueTask OnDisposeAsync() => ValueTask.CompletedTask;

    // Helpery:
    protected string? GetConfigValue(string key);
    protected string GetRequiredConfigValue(string key);  // throws if missing
    protected void EnsureInitialized();  // throws if not
}
```

`GetConfigValue` a `GetRequiredConfigValue` čtou z `Configuration`, tedy ze stejného slovníku, jaký dostane `OnInitializeAsync` parametrem. Co a kdy se validuje, popisuje [§ Konfigurace](#konfigurace), pořadí volání hooků [§ Životní cyklus](#životní-cyklus).

### `WorklogUploadPluginBase`

Dědí `PluginBase` a implementuje `IWorklogUploadPlugin`. Definuje abstraktní metody:

- `TestConnectionAsync(IProgress<string>?, CancellationToken)`
- `UploadWorklogAsync(PluginWorklogEntry, CancellationToken)`

Virtuální metoda `UploadWorklogsAsync(IEnumerable<PluginWorklogEntry>, WorklogSubmissionMode, CancellationToken)` má **výchozí implementaci**, která prochází záznamy jeden po druhém, volá `UploadWorklogAsync` a sbírá chyby do `WorklogSubmissionResult`. Stačí přepsat, jen pokud chceš hromadné API nebo potřebuješ jiný payload podle módu (např. Tempo v Aggregated vynechává `startTime`). Přepsaná metoda hlásí selhání přes `WorklogSubmissionError.WorklogIndex`, tedy pozici záznamu v předaném seznamu. Podle ní aplikace označí správný řádek, i když vypadají dva záznamy stejně.

#### `SupportedModes`

Virtuální property `WorklogSubmissionMode SupportedModes` říká, které módy odeslání plugin umí. **Výchozí hodnota je `Timed`**; plugin, který zvládá i agregované záznamy (seskupené podle kódu a popisu za den, bez reálného intervalu), ji přepíše na `Timed | Aggregated` jako v [quick startu](#quick-start-minimální-plugin).

V **Aggregated** módu plugin dostává `PluginWorklogEntry`, kde:
- `StartTime` je reprezentativní timestamp (nejstarší start skupiny), ne reálný interval.
- `EndTime == StartTime` (není smysluplný).
- `DurationMinutes` = součet trvání všech záznamů ve skupině (autoritativní zdroj pravdy pro čas).

Mód, který plugin nepodporuje, do něj nedoteče: dialog odesílání ho u vybraného provideru zakáže a výchozí `UploadWorklogsAsync` ho odmítne. Předaný `mode` je vždy právě jedna hodnota, nikdy kombinace flagů.

#### `RequiredFields`

Virtuální property `WorklogFields RequiredFields` říká, která pole musí mít každý worklog, aby ho cílový systém přijal. `WorklogFields` je `[Flags]` výčet, dnes s jedinou hodnotou `Ticket`. **Výchozí hodnota je `None`**; plugin, jehož systém worklog bez ticketu odmítne, ji přepíše (tak to dělá Tempo, Goran G3 ne):

```csharp
public override WorklogFields RequiredFields => WorklogFields.Ticket;
```

Worklog, kterému povinné pole chybí (ticket je `null` nebo jen mezery), aplikace pluginu nepošle a vrátí ho jako neúspěšný; ostatní worklogy dávky odejdou. Platí to pro každou cestu odeslání (GUI, CLI i MCP). Vlastní kontrolu si plugin může a má nechat, aplikace ji jen předbíhá.

### `WorkSuggestionPluginBase`

Pro pluginy s návrhy práce:

- `TestConnectionAsync(...)`
- `GetSuggestionsAsync(DateTime date, CancellationToken)` — vrať návrhy pro daný den
- `virtual bool SupportsSearch => false` — přepiš na `true`, pokud plugin zvládá textové vyhledávání
- `virtual SearchAsync(string query, CancellationToken)` — výchozí vrací failure; přepiš, pokud `SupportsSearch => true`

V `WorkSuggestion` jsou povinné `Title`, `Source` a `SourceId`. `SourceId` je identifikátor v rámci zdroje, podle kontraktu určený k deduplikaci. Aplikace ho zatím nevyhodnocuje. `TicketId`, `Description`, `StartTime`, `EndTime` a `SourceUrl` jsou volitelné.

### `StatusIndicatorPluginBase`

Pro fyzické indikátory:

- `abstract SetStateAsync(StatusIndicatorState state, CancellationToken)` — nastav LED/displej podle fáze

`StatusIndicatorState` je enum: `Idle`, `Work`, `ShortBreak`, `LongBreak`.

`SetStateAsync` volá Pomodoro při každém přechodu fáze a při zastavení. `StatusIndicatorPluginBase` test připojení nevyžaduje, ale plugin si `ITestablePlugin` může přidat sám (tak to dělá Luxafor) a v Nastavení se pak objeví **Otestovat připojení**. Zařízení drží vždy jen jedna instance, viz [§ Životní cyklus](#životní-cyklus).

### `RemoteControlPluginBase`

Pro ovladače běžící aplikace:

- `abstract AttachAsync(IRemoteControlHost host, CancellationToken)` — připoj se k aplikaci

Pravidla, která z typů nevyčteš:

- **`IRemoteControlHost` nepřijde z DI, ale až v `AttachAsync`.** Volá ho jen GUI na běžících instancích; CLI plugin načte, ale nepřipojí. Plugin proto nesmí začít poslouchat už v `OnInitializeAsync`.
- **`AttachAsync` musí být idempotentní** — volá se znovu při každém uložení nastavení kteréhokoli pluginu. Odpojení patří do `OnShutdownAsync`. Změna konfigurace pluginu znamená novou instanci a tím i nové spojení, klient se proto musí umět znovu připojit.
- **Výjimku z `AttachAsync`** aplikace zaloguje a její text ukáže uživateli, takže má být srozumitelný (např. obsazený port).
- **Vlákna řešit nemusíš.** Metody hostitele jde volat z libovolného vlákna, na UI vlákno si je hostitel převede sám. `StateChanged` ale může přijít také z libovolného vlákna.
- **Výsledek příkazu oznamuje uživateli hostitel** (potvrzení nebo chybu), plugin vlastní notifikace nezobrazuje. Text chyb hostitele je lokalizovaný, plugin ho proto nemá vyhodnocovat; k tomu slouží `PluginErrorCategory`.
- **Hostitel nehlídá, co klient smí.** Co plugin nemá nabízet, musí vynechat sám (MCP plugin podle přepínačů v konfiguraci nástroj do seznamu vůbec nedá).

Co hostitel nabízí (stav a událost `StateChanged`, práci se záznamy, odpracovaný čas, odesílání worklogů, návrhy, oblíbené položky, pravidla ticketů, dialog nového záznamu a Pomodoro), najdeš v `IRemoteControlHost.cs`.

Plugin, ke kterému se připojují jiné programy, může navíc implementovat `IConnectionDetailsProvider`. Nastavení pak ukáže údaje pro připojení (adresa, hlavička s tokenem) ke zkopírování. `GetConnectionDetails` se volá při každé úpravě formuláře na neinicializované instanci, takže pracuje jen s předanou konfigurací, musí být rychlá a nesmí vyhazovat výjimky.

---

## Životní cyklus

Instance běží na jedné konfiguraci po celý život. Z toho plynou pravidla:

- **`InitializeAsync` proběhne na instanci nejvýš jednou**; po úspěšné inicializaci vyhodí další volání `InvalidOperationException`. Když se po uložení Nastavení změní konfigurace, aplikace spustí novou instanci a starou ukončí, a když se plugin vypne, ukončí ji taky. Při stejné konfiguraci nechá běžící instanci být. `OnInitializeAsync` proto nemusí řešit výměnu klientů ani návrat k předchozímu stavu.
- **Konstruktor se nesmí nikam připojovat.** Aplikace drží jednu instanci, kterou nikdy neinicializuje, jen kvůli metadatům, polím konfigurace a validaci. `Metadata`, `GetConfigurationFields` a `OnValidateConfigurationAsync` tedy běží i na ní: nesmí spoléhat na stav z `OnInitializeAsync` a validace pracuje s konfigurací z parametru, ne s `Configuration`.
- **Inicializace:** `InitializeAsync` uloží konfiguraci, spustí validaci a až po úspěšné zavolá `OnInitializeAsync`. `IsInitialized` je `true` teprve po jeho úspěchu.
- **Neúspěšná inicializace** (`false` nebo výjimka): aplikace to oznámí uživateli, instanci ukončí a při dalším uložení to zkusí znovu. `OnShutdownAsync` a `OnDisposeAsync` tedy musí zvládnout i nedokončenou inicializaci. Dokud se nová konfigurace nepovede spustit, běží dál instance se starou.
- **Ukončení:** `ShutdownAsync` zavolá `OnShutdownAsync`, nastaví `IsInitialized = false` a zavolá `DisposeAsync`, který spustí `OnDisposeAsync`. `OnDisposeAsync` může proběhnout víckrát, musí být idempotentní.
- **Test připojení běží na samostatné instanci** inicializované s neuloženými hodnotami z formuláře, kterou aplikace po testu ukončí. Běžícího pluginu se nedotkne, takže stav mezi instancemi sdílej jen přes `ITokenProviderFactory` (token z přihlášení při testu tak může použít i běžící instance).
- **Status indicator je výjimka**, protože zařízení může držet jen jedna instance. Při změně konfigurace aplikace starou instanci ukončí dřív, než spustí novou. Na dobu testu připojení běžící instanci taky ukončí a pak spustí novou na uložené konfiguraci, takže LED krátce problikne a Pomodoro jí znovu nastaví aktuální fázi.

---

## Metadata

Každý plugin musí vystavit `PluginMetadata`:

```csharp
public override PluginMetadata Metadata => new()
{
    Id = "author.pluginname",             // povinné; unikátní, formát [a-z0-9.-] je konvence, nevaliduje se
    Name = "Display Name",                 // povinné; jméno v GUI
    Version = new Version(1, 2, 3),        // povinné
    Author = "Tvé jméno nebo tým",         // povinné
    Description = "Krátký popis.",
    Website = "https://github.com/user/repo",
    IconName = "calendar",                 // ikona na dlaždici pluginu
    IconColor = "#E8590C",                 // barva dlaždice, "#RRGGBB" nebo "#RGB"
    Tags = ["tag1", "tag2"],
};
```

**`Id` je kritický** — používá se pro persistenci konfigurace, enabled state, reference z UI. Jakmile plugin vydáš, **nezměň Id** — uživatelé by ztratili konfiguraci. Plugin s `Id`, které už má jiný načtený plugin, aplikace přeskočí. Vhodná konvence: `{doména}.{funkce}`, např. `tempo.worklog`, `jira.suggestions`.

**`IconName`** a **`IconColor`** dávají pluginu dlaždici v **Nastavení → Pluginy**: bílou ikonu na barevném čtverci. `IconName` je název z registru ikon GUI (`src/WorkTracker.Avalonia/Controls/Icon.cs`), u dodávaných pluginů přímo název ikony [Lucide](https://lucide.dev) (`calendar`, `file-json`, `lightbulb`…). Registr zná jen ikony, které aplikace přibalí; neznámý nebo chybějící název nakreslí skládačku. `IconColor` je neprůhledná barva `#RRGGBB` nebo `#RGB`; chybějící, pojmenovaná nebo průhledná barva dá šedou dlaždici. Suggestion pluginy mají `IconName` i na své záložce v panelu Návrhy (bez něj žárovka).

---

## Konfigurace

Plugin popisuje svou konfiguraci deklarativně přes `PluginConfigurationField` (povinné jsou `Key` a `Label`). Nastavení z toho vygeneruje formulář a `PluginBase` podle toho hodnoty validuje.

### Typy polí

Textové pole má v Nastavení popisek (`Label`) a placeholder (`Placeholder`), checkbox jen popisek. Pod oběma je šedý text s `Description`, pokud ho vyplníš. `Type` určuje ovládací prvek a validaci:

| Typ | V Nastavení | Validace vyplněné hodnoty |
|-----|-------------|---------------------------|
| `Text` | Textbox | — (výchozí typ) |
| `Password` | Maskovaný textbox s tlačítkem pro zobrazení | — ; hodnota se ukládá do secure storage |
| `Url` | Textbox | Absolutní `http`/`https` URL |
| `Number` | Textbox | Číslo (`decimal`, invariantní kultura); celé číslo nebo rozsah hlídej regexem či v `OnValidateConfigurationAsync` |
| `Email` | Textbox | E‑mailová adresa (`MailAddress.TryCreate`) |
| `MultilineText` | Víceřádkový textbox (Enter = nový řádek, zalamuje) | — |
| `Checkbox` | Checkbox | `true` / `false`; ukládá se jako `"true"` / `"false"` |

### Výchozí validace

`ValidateConfigurationAsync` běží při každé `InitializeAsync`, před uložením Nastavení (u povolených pluginů) a před testem připojení. Prochází všechna pole:

- povinné pole (`IsRequired = true`) musí mít neprázdnou hodnotu,
- prázdné nepovinné pole se dál nekontroluje,
- vyplněná hodnota musí odpovídat typu pole (tabulka výš),
- pokud má pole `ValidationPattern`, vyplněná hodnota mu musí odpovídat (regex s timeoutem 1 s); chybová hláška je z `ValidationMessage`.

Nastavení s chybou neuloží a chyby ukáže na kartě pluginu, test připojení je vypíše místo výsledku. `DefaultValue` jen předvyplní formulář; s prázdnou hodnotou nepovinného pole musí plugin počítat dál.

### Příklad: konfigurace ve stylu Jira pluginu

Klíče jsou zjednodušené; skutečný Atlassian plugin má pole v `JiraConfigFields.cs`.

```csharp
public override IReadOnlyList<PluginConfigurationField> GetConfigurationFields() =>
[
    new PluginConfigurationField
    {
        Key = "BaseUrl",
        Label = "Jira Base URL",
        Type = PluginConfigurationFieldType.Url,
        IsRequired = true,
        Placeholder = "https://vase-firma.atlassian.net",
        ValidationPattern = @"^https://.*",    // typ Url pustí i http://, regex trvá na HTTPS
        ValidationMessage = "Zadej HTTPS URL.",
    },
    new PluginConfigurationField
    {
        Key = "ApiToken",
        Label = "API Token",
        Type = PluginConfigurationFieldType.Password,  // secure storage
        IsRequired = true,
        Placeholder = "Token z id.atlassian.com → Security → API tokens",
    },
    new PluginConfigurationField
    {
        Key = "MaxResults",
        Label = "Maximum výsledků",
        Type = PluginConfigurationFieldType.Number,
        IsRequired = false,
        DefaultValue = "20",
        ValidationPattern = @"^\d+$",          // kontroluje se, jen když je pole vyplněné
    },
];
```

### Načítání hodnot v pluginu

```csharp
protected override Task<bool> OnInitializeAsync(
    IDictionary<string, string> configuration,
    CancellationToken cancellationToken)
{
    var baseUrl = GetRequiredConfigValue("BaseUrl");       // throws, pokud chybí nebo je prázdná
    var token = GetRequiredConfigValue("ApiToken");        // typ Password: už rozbalený plaintext
    // Nepovinné pole: GetConfigValue vrátí null nebo prázdný řetězec, když není vyplněné
    var maxResults = int.TryParse(GetConfigValue("MaxResults"), out var parsed) ? parsed : 20;

    // …použij je k inicializaci HTTP klienta…
    return Task.FromResult(true);
}
```

> **Plugin nevidí secure storage.** Hodnoty typu `Password` ukládá aplikace šifrovaně a do `Configuration` je předá už rozbalené. Plugin se o šifrování nestará.

### Vlastní validace

Pravidlo, které typ pole ani regex nevyjádří (rozsah čísla, závislost mezi poli), patří do `OnValidateConfigurationAsync`. Volá se až po úspěšné výchozí validaci, a to i na neinicializované instanci (viz [§ Životní cyklus](#životní-cyklus)), proto pracuj jen s konfigurací z parametru:

```csharp
protected override Task<PluginValidationResult> OnValidateConfigurationAsync(
    IDictionary<string, string> config, CancellationToken ct)
{
    var errors = new List<string>();

    if (config.TryGetValue("MaxResults", out var maxResults)
        && !string.IsNullOrWhiteSpace(maxResults)
        && (!int.TryParse(maxResults, out var parsed) || parsed <= 0))
    {
        errors.Add("Maximum výsledků musí být kladné celé číslo.");
    }

    return Task.FromResult(errors.Count == 0
        ? PluginValidationResult.Success()
        : PluginValidationResult.Failure(errors.ToArray()));
}
```

---

## ITestablePlugin a test connection

`IWorklogUploadPlugin` a `IWorkSuggestionPlugin` dědí `ITestablePlugin`, který vyžaduje:

```csharp
Task<PluginResult<bool>> TestConnectionAsync(
    IProgress<string>? progress, CancellationToken ct);
```

Pravidla:

- Volá se **ručně** z UI (tlačítko **Otestovat připojení** v Nastavení → Pluginy), na samostatné instanci s neuloženými hodnotami z formuláře (viz [§ Životní cyklus](#životní-cyklus)).
- Má **pravdivě ověřit**, že se plugin dokáže připojit k externímu systému s danou konfigurací — ne jen „plugin je nainstalovaný“.
- U OAuth pluginů je to místo, kde se **spouští interaktivní přihlášení** (pokud není platný token v cache). Běžná volání API ho spouštět nemají.
- Do **`IProgress<string>`** hlas uživateli, na co se čeká; u interaktivního přihlášení ho předej token provideru. `progress` může být `null`.
- Nastavení dnes předává `CancellationToken.None`, takže uživatel test zrušit nemůže.

Jednoduchý test je v [quick startu](#quick-start-minimální-plugin), test s interaktivním přihlášením v [§ Autentizace](#autentizace-itokenproviderfactory-a-interaktivní-přihlášení).

---

## Plugin result a kategorizace chyb

`PluginResult<T>` je Result pattern pro pluginy. Dědí negenerický `PluginResult`, který slouží pro operace bez návratové hodnoty:

```csharp
public class PluginResult
{
    public bool IsSuccess { get; init; }
    public bool IsFailure => !IsSuccess;
    public string? Error { get; init; }
    public PluginErrorCategory? ErrorCategory { get; init; }   // jen u failure

    public static PluginResult Success();
    public static PluginResult Failure(string error, PluginErrorCategory category = PluginErrorCategory.Internal);
}

public class PluginResult<T> : PluginResult
{
    public T? Value { get; init; }

    public static PluginResult<T> Success(T value);
    public static new PluginResult<T> Failure(string error, PluginErrorCategory category = PluginErrorCategory.Internal);
}
```

### `PluginErrorCategory`

| Kategorie | Kdy použít |
|-----------|------------|
| `Validation` | Nevalidní konfigurace, nevalidní vstupní data |
| `Network` | HTTP chyba, timeout, connection refused, retryable 5xx |
| `Authentication` | 401/403, expirovaný token, selhání OAuth |
| `NotFound` | 404, entita neexistuje |
| `Internal` | Ostatní / neurčené (výchozí) |

Aplikace zatím `ErrorCategory` nevyhodnocuje — v Nastavení i při odesílání zobrazí jen text z `Error`. Kategorie je i tak součástí kontraktu a testy některých pluginů (např. Luxafor) ji ověřují, takže ji nastavuj správně a nespoléhej na default `Internal`.

---

## Autentizace: ITokenProviderFactory a interaktivní přihlášení

Pluginy pro Microsoft Entra ID (Office 365, Goran G3, vlastní M365/Azure AD integrace) **musí** používat `ITokenProviderFactory` injektovaný z DI. Nevolej MSAL přímo — factory už řeší token cache, interaktivní přihlášení a cross‑platform šifrování (když úložiště OS není dostupné, spadne na nešifrovaný soubor).

Při vytváření token provideru plugin zvolí `InteractiveAuthFlow`:

| Hodnota | Flow | Kdo ho používá |
|---------|------|----------------|
| `SystemBrowser` | Authorization code flow s PKCE v systémovém prohlížeči, redirect na loopback `http://localhost:<port>` | Office 365 Calendar, Goran G3 — **doporučeno pro nové pluginy** |
| `DeviceCode` | Device code flow (uživatel zadává kód na `microsoft.com/devicelogin`) | — |

Microsoft doporučuje device code flow v tenantech blokovat přes Conditional Access, proto ho nevol pro nové pluginy.

Když má Entra registrace redirect URI s cestou (Goran G3: `http://localhost/callback`), předej ji jako poslední parametr `CreateAsync(..., InteractiveAuthFlow.SystemBrowser, "/callback")`. Bez něj se použije `http://localhost:<port>` bez cesty.

### Ukázka

Token provider vzniká v `OnInitializeAsync`, interaktivní přihlášení spouští jen test připojení. Zkráceno podle `Office365CalendarPlugin`; `Metadata`, `GetConfigurationFields` a `GetSuggestionsAsync` jsou vynechané:

```csharp
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;
using WorkTracker.Plugin.Abstractions;

public sealed class MyPlugin(
    ILogger<MyPlugin> logger,
    IHttpClientFactory httpClientFactory,
    ITokenProviderFactory tokenProviderFactory)
    : WorkSuggestionPluginBase(logger)
{
    private static readonly string[] Scopes = ["Calendars.Read", "User.Read"];

    private ITokenProvider? _tokenProvider;
    private HttpClient? _httpClient;

    protected override async Task<bool> OnInitializeAsync(
        IDictionary<string, string> configuration, CancellationToken cancellationToken)
    {
        var tenantId = GetRequiredConfigValue("TenantId");
        var clientId = GetRequiredConfigValue("ClientId");

        _tokenProvider = await tokenProviderFactory.CreateAsync(tenantId, clientId, Scopes, InteractiveAuthFlow.SystemBrowser);

        _httpClient = httpClientFactory.CreateClient();
        _httpClient.Timeout = TimeSpan.FromSeconds(30);
        return true;
    }

    protected override ValueTask OnDisposeAsync()
    {
        _httpClient?.Dispose();
        return ValueTask.CompletedTask;
    }

    public override async Task<PluginResult<bool>> TestConnectionAsync(
        IProgress<string>? progress, CancellationToken cancellationToken)
    {
        EnsureInitialized();
        try
        {
            // Zkusí nejdřív token z cache; interaktivní přihlášení spustí, jen když tam není
            var token = await _tokenProvider!.AcquireTokenInteractiveAsync(progress, cancellationToken);
            if (token is null)
            {
                return PluginResult<bool>.Failure("Získání tokenu selhalo.", PluginErrorCategory.Authentication);
            }

            progress?.Report("Testuji volání API…");
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://graph.microsoft.com/v1.0/me");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await _httpClient!.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode
                ? PluginResult<bool>.Success(true)
                : PluginResult<bool>.Failure($"API vrátilo {(int)response.StatusCode}.", PluginErrorCategory.Network);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            Logger.LogError(ex, "Test connection failed");
            return PluginResult<bool>.Failure(ex.Message, PluginErrorCategory.Network);
        }
    }
}
```

Chování token provideru:

- **`AcquireTokenInteractiveAsync`** nejdřív zkusí token z cache a přihlášení spustí, jen když tam není. Průběh hlásí do `progress`: u `SystemBrowser` výzvu k dokončení přihlášení v prohlížeči (a celou adresu k ručnímu otevření, když se prohlížeč otevřít nepodaří), u `DeviceCode` kód a adresu, kam ho zadat. Na přihlášení v prohlížeči čeká nejdéle 5 minut.
- **`AcquireTokenSilentAsync`** přihlášení nikdy nespustí. Volej ho tam, kde interaktivní přihlášení spustit nechceš (běžná volání API mimo test připojení); když vrátí `null`, vrať chybu kategorie `Authentication`.
- Obě metody chyby ani zrušení **nevyhazují** — zalogují je a vrátí `null`.

### Entra registrace

Aplikační registrace v Entra (Azure Portal → App registrations) musí:

- Mít nakonfigurované **scopes** (delegated permissions), které plugin požaduje — a uděleny user nebo admin consentem.
- Nepoužívat client secret (public client).
- Pro `SystemBrowser`: mít platformu **Mobile and desktop applications** s redirect URI `http://localhost`, případně s cestou, kterou plugin předá do `CreateAsync`.
- Pro `DeviceCode`: mít povolené **„Allow public client flows“** → **Yes**.

---

## Dependency injection v pluginech

Plugin vytváří aplikace přes `ActivatorUtilities.CreateInstance` z kontejneru vyhrazeného pluginům, odděleného od DI hlavní aplikace. **Konstruktor může brát libovolnou kombinaci** následujících služeb:

| Služba | Popis |
|--------|-------|
| `ILogger<T>` | Typed logger pro plugin třídu |
| `ILoggerFactory` | Když potřebuješ loggery pro podkomponenty |
| `IHttpClientFactory` | HTTP klienti s poolovanými `HttpMessageHandler`y. Plugin, který ji používá, potřebuje `PackageReference` na `Microsoft.Extensions.Http`. |
| `ITokenProviderFactory` | Token provider pro Microsoft Entra ID, viz [§ Autentizace](#autentizace-itokenproviderfactory-a-interaktivní-přihlášení) |

Jiné služby plugin nedostane a vlastní do kontejneru registrovat nemůže. Třídu, jejíž konstruktor chce parametr bez výchozí hodnoty, který kontejner nezná, aplikace nenačte (chyba je v logu). Bezparametrický konstruktor technicky funguje, ale přijdeš o logger.

`HttpClient` ber z `IHttpClientFactory`. Vlastní `new HttpClient(handler, disposeHandler: false)` s ručně spravovanou životností má smysl jen ve speciálních případech (custom `DelegatingHandler`, knihovna, která přijímá `HttpClient` konstruktorem) — viz `GoranG3WorklogPlugin`.

---

## Balení a deployment

### Adresářová struktura

Aplikace hledá pluginy v adresářích z `Plugins:Directories` (`appsettings.json`). Výchozí je `plugins/` vedle binárky hlavní aplikace; uvnitř macOS `.app` bundlu je to `~/Library/Application Support/WorkTracker/plugins/`, protože do podepsaného bundlu se nezapisuje. Výstup `dotnet publish` pluginu patří do vlastní podsložky — release zipy pluginů obsahují přesně takovou:

```
<install-dir>/
├── WorkTracker.Avalonia.exe                 (single-file, obsahuje i WorkTracker.Plugin.Abstractions)
└── plugins/
    ├── WorkTracker.Plugin.FileDump/
    │   ├── WorkTracker.Plugin.FileDump.dll
    │   └── (tvé závislosti .dll, NuGety, …)
    └── WorkTracker.Plugin.Atlassian/
        ├── WorkTracker.Plugin.Atlassian.dll
        └── (závislosti pluginu)
```

Každý plugin **ve vlastní podsložce**. `PluginLoader` projde plugin adresáře rekurzivně a hledá soubory `WorkTracker.Plugin.*.dll` (kromě `WorkTracker.Plugin.Abstractions.dll`) a každý takový zkusí načíst.

Ještě před načtením ověří, že plugin byl sestavený proti stejné **major** verzi `WorkTracker.Plugin.Abstractions`, jakou má aplikace. Jiný nenačte a uživateli oznámí, že má aktualizovat plugin (nebo aplikaci, když je plugin novější). S novou major verzí aplikace je proto potřeba plugin znovu sestavit a vydat. Build bez git tagů má verzi 0.0.0, takže k němu patří plugin sestavený také bez tagů.

### Jmenné konvence

- DLL **musí** začínat `WorkTracker.Plugin.` — jinak ji loader přeskočí.
- Jmenný prostor třídy není omezený, ale konvence je `WorkTracker.Plugin.{Name}`.
- Třída pluginu **nesmí být abstraktní** a musí implementovat `IPlugin` (v praxi přes některou z base class).

### Závislosti

Plugin nese **všechny své závislosti** vedle sebe (`CopyLocalLockFileAssemblies`). Při načítání ale platí: má‑li hostitel už načtenou assembly **stejného jména**, plugin dostane tu hostitelovu. Sdílí se tak `WorkTracker.Plugin.Abstractions` a `Microsoft.Extensions.*`. Lokální kopie se použije jen pro assembly, které hostitel nenačetl. Co je „načtené v hostiteli“, závisí na tom, co aplikace stihla načíst do okamžiku načtení pluginu — pevný seznam neexistuje.

Kromě major verze `WorkTracker.Plugin.Abstractions` (viz [Adresářová struktura](#adresářová-struktura)) se verze neporovnávají, takže plugin **nemůže přebít** verzi závislosti, kterou má načtenou i hostitel — dostane hostitelovu. Vlastní verzi si plugin může přinést jen u závislostí, které hostitel nemá (HID knihovna, MCP klient, …).

I v rámci stejné major verze dostane plugin `WorkTracker.Plugin.Abstractions` aplikace. Když použije člen, který starší aplikace ještě nemá (např. `PluginMetadata.IconColor`), selže v ní už čtení jeho metadat.

---

## Testování pluginu

Plugin testy jsou samostatný projekt v `tests/`, například `tests/WorkTracker.Plugin.MujPlugin.Tests/`. Šablona `dotnet new xunit` se nehodí: vytvoří projekt pro xUnit v2 s verzemi přímo v `PackageReference`, zatímco repo používá xUnit v3 přes Microsoft.Testing.Platform (`global.json`) a Central Package Management. Zkopíruj radši csproj existujícího testovacího projektu (např. `tests/WorkTracker.Plugin.FileDump.Tests`) a uprav v něm `ProjectReference` na svůj plugin.

Projekt přidej do solution (`dotnet sln WorkTracker.slnx add tests/WorkTracker.Plugin.MujPlugin.Tests`) a spusť `dotnet test --project tests/WorkTracker.Plugin.MujPlugin.Tests`.

Interní typy pluginu zpřístupníš testům přes `<InternalsVisibleTo Include="WorkTracker.Plugin.MujPlugin.Tests" />` v csproj pluginu.

### Příklad testu

Zkráceno z `tests/WorkTracker.Plugin.FileDump.Tests/FileDumpWorklogPluginTests.cs`:

```csharp
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WorkTracker.Plugin.Abstractions;

namespace WorkTracker.Plugin.FileDump.Tests;

public sealed class FileDumpWorklogPluginTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("filedump-tests").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private async Task<FileDumpWorklogPlugin> StartAsync(string outputPath)
    {
        var plugin = new FileDumpWorklogPlugin(NullLogger<FileDumpWorklogPlugin>.Instance);
        var initialized = await plugin.InitializeAsync(
            new Dictionary<string, string> { ["OutputPath"] = outputPath }, TestContext.Current.CancellationToken);
        initialized.Should().BeTrue();
        return plugin;
    }

    private static PluginWorklogEntry Worklog(string? ticket, int minutes) => new()
    {
        TicketId = ticket,
        Description = "Work",
        StartTime = new DateTime(2025, 1, 15, 9, 0, 0),
        EndTime = new DateTime(2025, 1, 15, 9, 0, 0).AddMinutes(minutes),
        DurationMinutes = minutes
    };

    [Fact]
    public async Task UploadWorklogsAsync_AppendsOneJsonObjectPerWorklog()
    {
        var path = Path.Combine(_directory, "worklogs.ndjson");
        await using var plugin = await StartAsync(path);
        await plugin.UploadWorklogAsync(Worklog("PROJ-1", 30), TestContext.Current.CancellationToken);

        var result = await plugin.UploadWorklogsAsync(
            [Worklog("PROJ-2", 45), Worklog(null, 15)], WorklogSubmissionMode.Aggregated, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.SuccessfulEntries.Should().Be(2);
        var written = (await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken))
            .Select(line => JsonSerializer.Deserialize<PluginWorklogEntry>(line)!)
            .ToList();
        written.Select(w => (w.TicketId, w.DurationMinutes)).Should().Equal(("PROJ-1", 30), ("PROJ-2", 45), (null, 15));
    }
}
```

`CancellationToken` ber z `TestContext.Current.CancellationToken`: analyzátor xUnit v3 jinak hlásí varování a to je v repu chyba buildu (`TreatWarningsAsErrors`).

### Co testovat

- **Validace konfigurace** — scénáře s chybějícími nebo neplatnými poli.
- **Happy path upload/suggestions** — s mock `HttpMessageHandler` nebo in‑memory úložištěm.
- **Chybové stavy a jejich kategorie** — 401, 404, 500, síťové chyby; že plugin vrací správný `PluginErrorCategory`.
- **Životní cyklus** — `ShutdownAsync` po neúspěšné inicializaci a opakovaný `DisposeAsync` nesmí spadnout.
- **Retry logika** (pokud máš) — že se opakování opravdu provede a po limitu skončí.

---

## Referenční pluginy

Nejjistější zdroj inspirace jsou **existující pluginy v adresáři `plugins/`**. Každý ukazuje jinou část API:

| Plugin | Čti ho jako ukázku | Nastavení pro uživatele |
|--------|--------------------|-------------------------|
| `WorkTracker.Plugin.FileDump` | Nejmenší úplný worklog plugin z [quick startu](#quick-start-minimální-plugin) a jeho testy. Jen pro vývoj, s vydáním se nedodává. | — |
| `WorkTracker.Plugin.Atlassian` | Dvě třídy pluginů v jedné DLL se společným `JiraClient`. Tempo: `RequiredFields`, přepsaný `UploadWorklogsAsync` s payloadem podle módu, retry jen tam, kde je opakování bezpečné. Jira: `SupportsSearch` a `SearchAsync`. | [atlassian.md](plugins/atlassian.md) |
| `WorkTracker.Plugin.Office365Calendar` | `ITokenProviderFactory` s přihlášením v systémovém prohlížeči, `IHttpClientFactory`, checkbox v konfiguraci. | [office365-calendar.md](plugins/office365-calendar.md) |
| `WorkTracker.Plugin.GoranG3` | Redirect URI s cestou, vlastní `DelegatingHandler` (`TokenInjectingHandler`), který do requestů vkládá token ze silent přihlášení, ručně spravovaný `HttpClient`, protokol MCP místo RESTu. | [goran-g3.md](plugins/goran-g3.md) |
| `WorkTracker.Plugin.Luxafor` | Status indicator s vlastním `ITestablePlugin`. Ovládání hardwaru: zařízení otevírané až při prvním použití, znovuotevření po odpojení, `SemaphoreSlim` kolem stavu zařízení, nepovinná pole s `ValidationPattern`. | [luxafor.md](plugins/luxafor.md) |
| `WorkTracker.Plugin.StreamDeck` | Remote control plugin: idempotentní `AttachAsync`, server na named pipe. Doplněk pro aplikaci Stream Deck je TypeScript projekt ve [`streamdeck-plugin/`](../streamdeck-plugin/README.md). | [stream-deck.md](plugins/stream-deck.md) |
| `WorkTracker.Plugin.Mcp` | Remote control plugin s `IConnectionDetailsProvider`. HTTP server na `HttpListener`, protože ASP.NET Core si plugin přinést nemůže; nástroje nabízené podle konfigurace. | [mcp.md](plugins/mcp.md) |
