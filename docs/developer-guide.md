# Vývojářská příručka

Praktický průvodce pro vývojáře, kteří chtějí pracovat na samotném WorkTrackeru. Pokud tě zajímá, **jak je aplikace navržená**, začni v [architecture.md](architecture.md). Pokud píšeš plugin, jdi na [plugin-development.md](plugin-development.md).

---

## Obsah

1. [Prerekvizity](#prerekvizity)
2. [Naklonování a build](#naklonování-a-build)
3. [Struktura repozitáře](#struktura-repozitáře)
4. [Spouštění aplikací](#spouštění-aplikací)
5. [Testy](#testy)
6. [Migrace databáze](#migrace-databáze)
7. [Central Package Management](#central-package-management)
8. [Konvence kódu](#konvence-kódu)
9. [Unit of Work — kdy a jak](#unit-of-work--kdy-a-jak)
10. [Práce se secure storage](#práce-se-secure-storage)
11. [MSAL a interaktivní přihlášení](#msal-a-interaktivní-přihlášení)
12. [Lokalizace](#lokalizace)
13. [Vzhled podle platformy](#vzhled-podle-platformy)
14. [Logování](#logování)
15. [CI/CD](#cicd)
16. [Vydání](#vydání)
17. [Časté problémy při vývoji](#časté-problémy-při-vývoji)

---

## Prerekvizity

- **.NET 10 SDK**, aspoň 10.0.400 (`global.json`). C# 14 je jeho výchozí jazyk, `LangVersion` se nenastavuje.
- **IDE**, které otevře solution ve formátu `.slnx` (XML, ne `.sln`) — aktuální Rider nebo Visual Studio 2026 (starší Visual Studio .NET 10 SDK nepodporuje).
- **EF Core CLI** jen pro migrace: `dotnet tool install --global dotnet-ef`.
- **Node.js** jen pro `streamdeck-plugin/`; CI používá verzi 24.

---

## Naklonování a build

```bash
git clone https://github.com/vesnicancz/work-tracker.git
cd work-tracker

dotnet restore
dotnet build
dotnet test
```

Build musí projít **bez warningů**: `Directory.Build.props` má `TreatWarningsAsErrors = true` a `AnalysisLevel = latest`, takže warning překladače i vestavěných analyzérů shodí build lokálně i v CI.

Git hooky repo nemá, všechny kontroly běží až v CI. Před pushem si proto `dotnet build` a `dotnet test` pusť sám.

---

## Struktura repozitáře

Vrstvy v `src/` popisuje [architecture.md](architecture.md#vrstvy-a-závislosti), jednotlivé pluginy v `plugins/` [plugin-development.md](plugin-development.md#referenční-pluginy). Testy jsou v `tests/<Projekt>.Tests`; vlastní testovací projekt má každý projekt kromě `WorkTracker.Plugin.Abstractions`. Co z výpisu adresářů vidět není:

| Cesta | K čemu |
|---|---|
| `tests/WorkTracker.Architecture.Tests` | Hlídá povolené závislosti mezi projekty |
| `tests/WorkTracker.Tests.Common` | Sdílené pomůcky testů (`WorkEntryBuilder`, `MockPluginFactory`) |
| `tests/WorkTracker.Avalonia.MacOSProbe` | Sonda nativní položky v menu baru a nabídky aplikace, pouští ji test na macOS |
| `streamdeck-plugin/` | Doplněk pro aplikaci Stream Deck (TypeScript), protějšek `plugins/WorkTracker.Plugin.StreamDeck`; vlastní build přes `npm`, viz [README](../streamdeck-plugin/README.md) |
| `packages/` | Lokální NuGet feed s balíčkem `DotLuxafor` (viz [Central Package Management](#central-package-management)) |
| `build/macos/` | `Info.plist`, `entitlements.plist` a `make-app-bundle.sh` pro [macOS bundle](#macos-app-bundle) |
| `resources/` | Ikony aplikace; SVG zdroje a generátor (`render.py`) jsou v `icons/` |
| `Directory.Build.props` | Společné nastavení všech projektů: `net10.0`, nullable, warningy jako chyby, MinVer |
| `global.json` | Verze SDK a test runner (Microsoft.Testing.Platform) |

---

## Spouštění aplikací

```bash
dotnet run --project src/WorkTracker.Avalonia                          # GUI
dotnet run --project src/WorkTracker.CLI -- start PROJ-123 "Bug fix"   # CLI, jeho argumenty až za --
```

### Data Debug buildu

**Debug build běží automaticky v prostředí `Development`.** Oba entry pointy (`src/WorkTracker.Avalonia/Program.cs`, `src/WorkTracker.CLI/Program.cs`) nastaví `DOTNET_ENVIRONMENT=Development`, pokud proměnná není nastavená zvenčí — platí to pro IDE, `dotnet run` i ručně spuštěnou binárku. Debug běh tím dostane vlastní data a nemůže přepsat nic, co patří nainstalované aplikaci:

| | Debug (Development) | Release (Production) |
|---|---|---|
| Databáze | `bin/Debug/net10.0/worktracker-dev.db` | `Database:Path`, jinak `worktracker.db` v app data |
| Nastavení, logy, klíče | `…/WorkTracker_Development/` | `…/WorkTracker/` |
| Pluginy | `bin/Debug/.../plugins/` + `plugins/*/bin/Debug/net10.0/` | `plugins/` vedle binárky (v macOS `.app` `~/Library/Application Support/WorkTracker/plugins/`) |

Cesty pro Development definuje `appsettings.Development.json` (kopíruje se do outputu jen v Debug konfiguraci). Pustit debug build nad produkčními daty jde explicitním `DOTNET_ENVIRONMENT=Production`.

> **Proč to tak je:** debug build s prázdnou `plugins/` složkou dřív sdílel `settings.json` s nainstalovanou aplikací, a uložení nastavení z něj smazalo konfiguraci všech pluginů. Izolace prostředí je první obrana, `SettingsService` je druhá — viz `RestorePluginStateNobodySpokeFor`.

### Pluginy při vývoji

Pluginy se nikam publikovat nemusí: Development konfigurace (`appsettings.Development.json`, `Plugins:Directories`) načítá všech sedm pluginů včetně vývojového FileDumpu (CLI pět, bez Stream Decku a MCP) přímo z jejich `plugins/*/bin/Debug/net10.0`. Debug build aplikace (i CLI) sestaví tyhle pluginy s sebou, takže stačí spustit startup projekt z IDE a není potřeba sestavovat celé řešení. Nový plugin přidej do seznamu v `appsettings.Development.json` a mezi Debug reference v `.csproj` aplikace (`ReferenceOutputAssembly="false"`; určují jen pořadí buildu, do výstupu aplikace se z pluginu nic nekopíruje). `dotnet publish` pluginu do `bin/Debug/net10.0/plugins/` má smysl, jen když chceš vyzkoušet rozložení jako po instalaci.

---

## Testy

Projekt má přes 2 700 testů: xUnit v3 + Moq + FluentAssertions.

### Spuštění

```bash
# Vše
dotnet test

# Jeden projekt
dotnet test --project tests/WorkTracker.Application.Tests

# Jeden test (xUnit v3 filtry přes Microsoft.Testing.Platform)
dotnet test -- --filter-method "WorkTracker.Application.Tests.Services.WorkEntryServiceTests.StartWorkAsync_WithActiveEntry_ShouldAutoStopPrevious"

# Jen metoda/třída, filtr s wildcardem
dotnet test -- --filter-method "*OverlapResolution*"
```

> `dotnet test` běží od xUnit v3 4.0 v režimu Microsoft.Testing.Platform (opt-in v `global.json`, sekce `test`). Filtrování přes `--filter "FullyQualifiedName~..."` (VSTest) už není podporováno.

### Co kde je

- **Unit testy** jsou většina: závislosti mockuje Moq, `DbContext` v nich není. Mocky se tvoří ručně v konstruktoru testovací třídy, ne přes AutoMocker, aby byly závislosti testované třídy vidět. Vzor je `WorkEntryServiceTests`.
- **`Infrastructure.Tests`** jdou přes skutečný EF Core, většinou nad in‑memory SQLite (`SqliteInMemoryFixture` a `TestDbContextFactory` ve složce `Helpers`). Testy repozitáře používají EF InMemory provider a testy migrací soubor SQLite na disku.
- **`CLI.Tests`** používají `Spectre.Console.Testing`.
- **`Avalonia.Tests`** testují ViewModely a orchestrátory bez UI; složka `Smoke` jsou headless UI testy (`Avalonia.Headless`).
- Jak testovat plugin, popisuje [plugin-development.md](plugin-development.md#testování-pluginu).

### Konvence

- Třída `{TestovanáTřída}Tests`, metoda `{Metoda}_{Scénář}_{Očekávání}`, většinou ve tvaru `Should…`: `StartWorkAsync_WithoutTicketIdAndDescription_ShouldReturnFailure`.
- Aserce přes FluentAssertions: `result.IsSuccess.Should().BeTrue();`
- `CancellationToken` ber z `TestContext.Current.CancellationToken`; analyzátor xUnit v3 jinak hlásí varování a to je chyba buildu.

---

## Migrace databáze

EF Core migrace se generují s Infrastructure jako target projektem a Avalonia jako startup projektem (jen ta referencuje `Microsoft.EntityFrameworkCore.Design`, který EF Tools ve startup projektu vyžadují):

```bash
# Nová migrace
dotnet ef migrations add AddNewColumn \
  --project src/WorkTracker.Infrastructure \
  --startup-project src/WorkTracker.Avalonia

# Aplikovat čekající migrace
dotnet ef database update \
  --project src/WorkTracker.Infrastructure \
  --startup-project src/WorkTracker.Avalonia

# Zpět o jednu migraci
dotnet ef database update PreviousMigrationName \
  --project src/WorkTracker.Infrastructure \
  --startup-project src/WorkTracker.Avalonia

# Vygenerovat SQL script (užitečné pro review)
dotnet ef migrations script \
  --project src/WorkTracker.Infrastructure \
  --startup-project src/WorkTracker.Avalonia
```

**Runtime migrace** — aplikace při startu volá `DatabaseInitializer.InitializeAsync`, která nejdřív databázi zkopíruje vedle ní (`worktracker.db.before-<migrace>.bak`) a pak spustí `DbContext.Database.MigrateAsync()`. Když se kopie nepovede, migrace neběží a start skončí chybou (`DatabaseBackupFailedException`). Žádný ruční `dotnet ef database update` na produkci.

**Migrace a existující data** — uživatelé mají v databázi i to, co dnešní pravidla nepustí (překrývající se záznamy, záznam bez ticketu a popisu), a `MaxLength` SQLite nevynucuje. Migrace nesmí předpokládat, že jsou data platná, a nesmí mazat řádky. Každou migraci, která sahá na data, pokryj v `ExistingDatabaseMigrationTests`: staví databázi migracemi předchozí verze a jde přes `DatabaseInitializer.InitializeAsync` jako aplikace.

**Jiný startup projekt nejde** — s CLI příkaz selže hláškou „Your startup project 'WorkTracker.CLI' doesn't reference Microsoft.EntityFrameworkCore.Design“. `DbContext` pro EF Tools vytváří `WorkTrackerDbContextFactory` (`IDesignTimeDbContextFactory`) v Infrastructure. Míří na `worktracker.db` v datové složce, ne na `worktracker-dev.db` Debug buildu: `dotnet ef database update` tedy nezmění databázi, se kterou ladíš, ta se migruje sama při startu aplikace.

---

## Central Package Management

Verze NuGet balíčků jsou centralizované v `Directory.Packages.props`. V `.csproj` se uvádí **pouze** jméno balíčku, bez verze:

```xml
<!-- ✅ správně -->
<PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" />

<!-- ❌ špatně — verze je v Directory.Packages.props -->
<PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Version="10.0.0" />
```

Nový balíček tedy znamená `<PackageVersion Include="..." Version="..." />` v `Directory.Packages.props` a `<PackageReference Include="..." />` v `.csproj` projektu, který ho potřebuje. Verze se mění jen v `Directory.Packages.props`.

`nuget.config` mapuje balíčky na zdroje (`packageSourceMapping`): všechno jde z nuget.org, jen `DotLuxafor` z lokálního feedu `packages/`. Balíček odjinud potřebuje vlastní mapování, jinak ho restore nenajde.

---

## Konvence kódu

Pravidla stylu a pojmenování jsou v `.editorconfig` a hlídá je jen IDE — `EnforceCodeStyleInBuild` je vypnuté, takže je build nevynucuje:

- **Tabulátory** pro odsazení kódu; projektové soubory, XML, JSON a YAML mají dvě mezery.
- **`_camelCase`** pro privátní fieldy, `PascalCase` pro typy a členy, **`IName`** pro rozhraní.
- **Složené závorky vždy**, i u jednořádkového `if`/`else`/`for`/`foreach`/`while`.

### Async

- I/O metody jsou async a jejich název končí na `Async`. Synchronní zůstává například `ISecureStorage`, `AutostartManager` a rané čtení `settings.json` při startu (`EarlySettings`).
- `CancellationToken` je **poslední parametr**. V novém kódu bez výchozí hodnoty (`= default`), pokud volající opravdu má co předat. Starší API (`IWorkEntryService`, část Plugin.Abstractions) ji zatím mají.

### Chyby

- **Business chyby** → `Result<T>` / `Result`, nahoru se předávají bez výjimek (viz [Result pattern](architecture.md#result-pattern)).
- **Chyby infrastruktury** (I/O, HTTP, `DbException`) → výjimka; zachytí ji až hranice UI, která ji zaloguje, nebo handler CLI, který ji vypíše na stderr.
- **Programátorské chyby** (`null` tam, kde být nemá, porušený invariant) → `ArgumentNullException` / `InvalidOperationException`. Nepolykat.

### Žádné přehánění

Projekt odmítá:

- abstrakce „pro případ, že by to někdo chtěl“,
- zpětnou kompatibilitu pro věci, které nikdy nevyšly,
- feature flagy tam, kde stačí změnit kód,
- služby a `IXyzFactory` kolem trivialit jen kvůli testům — bez druhé implementace interface většinou existovat nemusí.

V pochybnostech vyhrává **menší, přímočařejší řešení**.

### Komentáře

- Jen tam, kde logika není samovysvětlující (proč, ne co).
- XML doc komentáře na **public API v Application a Plugin.Abstractions** — čtou je autoři pluginů a IntelliSense.

---

## Unit of Work — kdy a jak

Co Unit of Work je a proč ho projekt má, popisuje [architecture.md](architecture.md#unit-of-work). Při psaní kódu z toho plyne:

- **Každý zápis ve `WorkEntryService` jde přes `IUnitOfWork`, i když mění jediný záznam**, a kontroly, na kterých zápis závisí, běží uvnitř téže transakce. Kontrola před otevřením UoW chráněná není.
- `IWorkEntryRepository` existuje jen uvnitř UoW (`uow.WorkEntries`) a jeho zápisy se projeví až po `SaveChangesAsync`. Dispose bez `SaveChangesAsync` transakci **rollbackne**.
- Čtení mimo transakci jde přes injektovaný `IWorkEntryReader`; každé jeho volání si otevře vlastní `DbContext`.

Zjednodušeně podle `WorkEntryService.StartOpenEndedWorkAsync` — nový záznam bez konce uzavře všechno, co v okamžiku jeho začátku ještě běží:

```csharp
await using var uow = await _unitOfWorkFactory.CreateAsync(ct);

var overlapping = await uow.WorkEntries.GetOverlappingEntriesAsync(null, workEntry.StartTime, null, ct);

// 1) Kontrola uvnitř transakce; rozhoduje doména
var adjustments = OverlapResolver.ResolveOpenEndedStart(overlapping, workEntry.StartTime, roundedNow);
if (adjustments == null)
{
    return Result.Failure<WorkEntry>(WorkEntryErrors.Overlap);  // dispose → rollback
}

var applyResult = await ApplyAdjustmentsAsync(uow.WorkEntries, adjustments, roundedNow, ct);
if (applyResult.IsFailure)
{
    return Result.Failure<WorkEntry>(applyResult);
}

// 2) Nový záznam
var result = await uow.WorkEntries.AddAsync(workEntry, ct);

// 3) Commit — všechno, nebo nic
await uow.SaveChangesAsync(ct);

return Result.Success(result);
```

---

## Práce se secure storage

`ISecureStorage` (`Application/Services`) ukládá tajné hodnoty pluginů do úložiště OS. Implementace `CredentialStoreSecureStorage` jde přes `GitCredentialManager.ICredentialStore`, tedy Windows Credential Manager, macOS Keychain a Linux libsecret. V `settings.json` je místo tajemství jen zástupný text:

- `Protect(plainText, pluginId, fieldKey)` uloží hodnotu pod `worktracker://{pluginId}/{fieldKey}` a vrátí zástupný text `CS:{pluginId}:{fieldKey}`.
- `Unprotect` vrátí k zástupnému textu hodnotu. Cokoli jiného vrací beze změny, takže projde i hodnota uložená jako plaintext.
- `Remove(pluginId, fieldKey)` položku z úložiště smaže.

Volá se to jen při ukládání a při čtení konfigurace pluginu. Při ukládání konfigurace pluginu prožene `SettingsOrchestrator.ProtectSensitiveFields` pole typu `Password` přes `Protect`; prázdná hodnota položku smaže (`Remove`). Při čtení je `SettingsService` (GUI) a `PluginSettingsReader` (CLI) rozbalí přes `Unprotect`, takže plugin dostane v konfiguraci plaintext a o úložišti neví.

---

## MSAL a interaktivní přihlášení

Jak token provider používá plugin (volba `InteractiveAuthFlow`, redirect cesta, Entra registrace), popisuje [plugin-development.md](plugin-development.md#autentizace-itokenproviderfactory-a-interaktivní-přihlášení). Tady je hostitelská strana v `Infrastructure/Auth/`.

- **Registrace** — `MsalTokenProviderFactory` je singleton v `ServiceCollection` pluginů uvnitř `PluginManager`, ne v kontejneru aplikace. Pluginy ji dostanou jako `ITokenProviderFactory`.
- **`SystemBrowser`** (Office 365 Calendar i Goran G3) — authorization code flow s PKCE v systémovém prohlížeči. Vestavěný system browser flow v MSAL (`AcquireTokenInteractive` bez dalšího nastavení) v Avalonii deadlockuje: prohlížeč ukáže úspěch, ale `ExecuteAsync` se nevrátí. Proto `MsalTokenProvider` volá `AcquireTokenInteractive(...).WithCustomWebUi(new SystemBrowserWebUi(...))`. Redirect zachytí vlastní `HttpListener` na `http://localhost:<volný port>` a MSAL už jen vymění kód za token a uloží ho do cache.
- **Port se mění při každém přihlášení**, proto se pro něj pokaždé staví nová MSAL aplikace s jiným redirect URI; token cache sdílí s hlavní instancí.
- **Průběh** — `AcquireTokenInteractiveAsync` nejdřív zkusí token z cache (`AcquireTokenSilentAsync`). Když se prohlížeč nepodaří otevřít, pošle přes `progress` celou adresu k ručnímu otevření. Když redirect nepřijde do 5 minut, nebo přihlášení selže jinak, chyba se zaloguje a metoda vrátí `null`.
- **`DeviceCode`** — device code flow bez callbacku do aplikace. Žádný plugin v repu ho teď nepoužívá.

### Token cache

- Přes `Microsoft.Identity.Client.Extensions.Msal`: na Windows soubor `msal_{safeKey}.bin` v `%LocalAppData%\WorkTracker\keys\` šifrovaný **DPAPI**, na macOS **Keychain**, na Linuxu **libsecret**. `safeKey = Convert.ToHexString(SHA256(tenantId:clientId))`.
- Když šifrovaná cache není dostupná (headless Linux bez secret service), použije se nechráněný soubor `msal_{safeKey}_plain.bin` a `MsalTokenProviderFactory` zaloguje warning „Encrypted token cache not available, falling back to unprotected file“.

---

## Lokalizace

Texty UI jsou v `.resx` souborech v `src/WorkTracker.Avalonia/Resources/Localization/`:

- `Strings.resx` — výchozí (angličtina)
- `Strings.cs.resx` — čeština

Který jazyk se použije, řídí `LanguageCatalog` (`Avalonia/Models/`), jediné místo, které převádí uloženou hodnotu `ApplicationSettings.Language` na `CultureInfo`. Hodnota je `"system"` (podle OS, výchozí), nebo kód jazyka. Je to **string, ne enum**: neznámou hodnotu `LanguageCatalog.Normalize` vrátí na `"system"`, kdežto enum by shodil deserializaci a `SettingsService` by zahodil celý soubor nastavení.

`LocalizationService` si v konstruktoru zapamatuje kulturu OS (`SystemCulture`), protože přepnutí jazyka přepisuje `CultureInfo.CurrentUICulture` a původní hodnota by pak nebyla k dispozici. Volba `"system"` se vrací k ní.

### Přidání nového jazyka

1. Zkopíruj `Strings.resx` na `Strings.{culture}.resx` (např. `Strings.de.resx`).
2. Přelož hodnoty.
3. Přidej kód do `LanguageCatalog.SupportedLanguages` a nativní název do `LanguageCatalog.DisplayName`.
4. Build vygeneruje `.resources.dll` do `bin/{Debug|Release}/{culture}/`.

### Použití ve ViewModelech

Klíče jsou ploché (`Save`, `NoTicket`, …), bez prefixů. ViewModel dostane `ILocalizationService` přes konstruktor a sahá na indexer (`_localization["NoTicket"]`), pro texty s parametry na `GetFormattedString`.

V XAML se používá markup extension, která binduje na `LocalizationService.Instance` — `DataContext` nehraje roli:

```xml
<TextBlock Text="{markup:Localize Save}" />
```

### Přepínání jazyka za běhu

Změna jazyka v Nastavení se projeví okamžitě, bez restartu. Mechanismus má dvě poloviny a obě jsou nutné:

- **XAML** — `{markup:Localize Key}` vrací binding na indexer `LocalizationService.Instance[Key]`. Ten se obnoví, jen když `PropertyChanged` nese jméno **`"Item"`**, tedy CLR název indexeru. Prázdné jméno ani konvenční `"Item[]"` **nefungují** a text by zůstal ve starém jazyce. Hlídá to `LocalizeExtensionTests` a `LocalizationServiceTests.CurrentCulture_Changed_RaisesPropertyChangedForIndexer`.
- **C#** — co si přeložený text uloží do pole, se samo neobnoví. Takové místo se přihlásí k `ILocalizationService.PropertyChanged` a reaguje na **prázdné** jméno, které znamená změnu jazyka. Dnes to dělá `TrayIconServiceBase` (tooltip ikony, v `TrayIconService` i nativní položky menu) a `MainViewModel` (počítané texty a cache fáze v `PomodoroViewModel`).

Jazyk se načte v `EarlySettings.Read()` a hned použije přes `localization.ApplyLanguage(...)`, tedy před vytvořením prvního okna; jinak by při startu probliklo předchozí nastavení.

---

## Vzhled podle platformy

Views v `WorkTracker.Avalonia` jsou společné pro všechny systémy a odkazují jen na design tokeny (`{DynamicResource …}`) a na třídy stylů. Jak aplikace na kterém systému vypadá, určuje složka v `src/WorkTracker.Avalonia/Resources/Platforms/`:

| Složka | Obsah |
|---|---|
| `Windows/` | `Tokens.axaml` a `Styles.axaml` — vzhled Windows 11 |
| `MacOS/` | `Tokens.axaml` a `Styles.axaml` — vzhled macOS |
| `Linux/` | jen `Styles.axaml` — přepíše rámeček okna a to, co na něm závisí |

`PlatformDesign.Load` (volá ho `App` při startu) podle `PlatformDesign.Current` přidá tokeny platformy do zdrojů aplikace a její styly za sdílené `Resources/Styles/Styles.axaml`. Linux bere tokeny i styly Windows a za ně přidá své. Ze dvou stylů se stejnou vlastností vyhraje ten pozdější, takže sdílené styly jsou výchozí hodnota a styly platformy ji přepisují.

### Tokeny

- Barvy jsou jen v `ThemeDictionaries` (`Light` a `Dark`); světlou a tmavou variantu přepíná Avalonia sama přes `RequestedThemeVariant`. Rozměry, písma a zaoblení leží mimo ně.
- Oba soubory tokenů definují stejné klíče a obě varianty v nich také. Hlídá to `DesignTokensSmokeTests`, který navíc ověří, že každý klíč použitý přes `DynamicResource` ve views a v kódu existuje v obou variantách. Nový token tedy patří do obou souborů a do obou variant.
- `AppearanceService` nastaví variantu podle zvoleného režimu a z barvy zvýraznění (systémové nebo pevné z `AccentColorCatalog`) dopočítá `Accent`, `AccentForeground`, `AccentText`, `AccentTint` (průsvitný `Accent`, krytí podle platformy a varianty) a odstíny `SystemAccentColor*`, ze kterých kreslí své prvky Fluent téma. `AccentText` má na všech podkladech aplikace kontrast aspoň 4,5:1.

### Rozdíly platforem ve views

- **Jiná hodnota** (rozměr, barva, zaoblení, umístění): třída na prvku, výchozí hodnota ve sdíleném stylu a přepsání ve stylu platformy. Lokální hodnota na prvku přebije každý setter stylu, takže vlastnost, která se mezi platformami liší, nesmí být ve view zapsaná přímo.
- **Jiný prvek:** ve view jsou oba, s třídou `winOnly` nebo `macOnly`. Styly Windows (a tedy i Linuxu) skryjí `macOnly`, styly macOS `winOnly`. Prvek s vlastní vazbou na `IsVisible` musí ležet v obalu s třídou platformy, jinak jeho lokální vazba styl přebije.
- **Jiný text:** klíč s příponou `_MacOS` vedle běžného klíče v `Strings.resx` a `Strings.cs.resx`. `LocalizationService` na macOS hledá nejdřív `Klíč_MacOS` a pak `Klíč`, takže view i kód používají jen `Klíč`.
- **Jiné chování:** kód se ptá `PlatformDesign.Current` (např. `DialogService`, `TrayIconService`).

### Ikony

Ikony kreslí `wt:Icon` (`Controls/Icon.cs`) jako čáry z ikon Lucide. Nová ikona je cesta v `LucideIcons.PathData` (`Controls/LucideIcons.cs`) a logický název v registru v `Icon` (`Symbol="refresh"`). `IconSmokeTests` hlídá, že každý název zapsaný ve views, v kódu a v dodávaných pluginech v registru je. Neznámý název z cizího pluginu nakreslí skládačku.

### Dialogy

- Dialog je view, které `DialogHost` (`Controls/DialogHost.cs`) ukáže v hlavním okně; dokud je otevřený, drží v něm fokus. Jestli je to karta uprostřed okna (Windows), nebo list u horního okraje (macOS), určují styly platformy.
- Kde se který dialog ukáže, rozhoduje `DialogService`: záznam v `DialogHost`, odeslání worklogů na macOS taky a jinde ve vlastním okně, Nastavení vždy ve vlastním okně. ViewModel o tom neví.
- Hlášky jdou přes `ShowAlertAsync` s `Alert` (titulek, text, druh, tlačítka, volitelně podrobnosti). `DialogService` je ukáže v hlavním okně, a když je skryté nebo je nad ním modální okno, v samostatném `AlertWindow`. Texty skládá `Helpers/Alerts`: neúspěch operace (`Result`) má přeložený důvod jako text, neočekávaná výjimka obecný text a typ a zprávu výjimky v podrobnostech.
- Dialog nad otevřeným dialogem ukáže `ShowOverAsync`: ten pod ním počká a po zavření horního se vrátí i s fokusem. Tak se hláška nebo překryv časů ukáže nad formulářem záznamu a Zrušit vrátí do formuláře.
- Návrhy práce dialog nejsou: `SuggestionsPopover` je `Popup` hlavního okna pod tlačítkem se žárovkou. `DialogService` ho zavře, než otevře dialog v hlavním okně, a neotevře ho, dokud je nějaký dialog otevřený.

---

## Logování

Loguje se přes `ILogger<T>` z `Microsoft.Extensions.Logging`, pod ním je **Serilog**. Nastavuje ho kód: GUI v `Avalonia/App.axaml.cs`, CLI v `CLI/Program.cs`.

- Minimální úroveň je `Information`, pro `Microsoft` a `System` `Warning`. `LogDebug` se tedy do souboru nedostane.
- Soubor na každý den, drží se jich 14.
- CLI navíc píše `Warning` a výš na stderr.

| | Soubor |
|---|---|
| GUI | `%LocalAppData%\WorkTracker\logs\worktracker-YYYYMMDD.log` |
| CLI | `%LocalAppData%\WorkTracker\logs\worktracker-cli-YYYYMMDD.log` |

Debug build má logy ve složce `WorkTracker_Development` (viz [Spouštění aplikací](#spouštění-aplikací)).

Konvence: parametry do zprávy jako placeholdery, ne string interpolací (`_logger.LogInformation("Plugin {PluginId} loaded in {Elapsed} ms", pluginId, ms);`), a výjimka jako první argument `LogError`.

---

## CI/CD

### `.github/workflows/dotnet.yml`

Běží při pushi do `master` a při PR proti němu. Tři joby:

- **test** — `dotnet restore`, `dotnet build`, `dotnet test` na Linuxu, Windows i macOS (`ubuntu-latest`, `windows-latest`, `macos-latest`).
- **build** — jen ověří, že `test` prošel na všech platformách. Ruleset repa vyžaduje check jménem `build` a maticový job hlásí každou platformu pod jiným jménem.
- **streamdeck-plugin** — otestuje, sestaví a zvaliduje TypeScriptový plugin v `streamdeck-plugin/` (Node 24).

### `.github/workflows/release.yml`

Spouští ho push tagu `v*`. Joby:

1. **verify-tag** (ubuntu) — ověří, že tag je tříčíselná verze (`vX.Y.Z`, volitelně `-prerelease`). Jiný tag MinVer tiše ignoruje a release by vyšel pod číslem předchozího tagu.
2. **test** (ubuntu) — spustí celou test sadu před release.
3. **publish-cli** (matrix: win-x64, win-arm64, linux-x64, osx-arm64) — `dotnet publish` s `PublishSingleFile=true`, `SelfContained=false`, zip artifact.
4. **publish-avalonia** (matrix: win-x64, win-arm64, linux-x64, osx-arm64) — Avalonia pro všechny platformy. macOS varianta navíc projde krokem *Bundle and sign .app* a místo zipu se z ní balí `.dmg` (viz níže).

   Obě matice mají stejnou sadu RID: co dostane GUI, dostane i CLI. Intel Macy (`osx-x64`) se nebuildí — Macy s Apple Siliconem se prodávají od roku 2020 a `osx-arm64` build na Intel Macu neběží; jeho majitel si `osx-x64` sestaví ze zdrojů.
5. **publish-plugins** (matrix: Atlassian, Luxafor, GoranG3, Office365Calendar, Mcp, StreamDeck) — každý plugin samostatně. U StreamDecku navíc otestuje a sbalí `streamdeck-plugin/` do `.streamDeckPlugin` s verzí z tagu a přidá ho do kořene zipu vedle složky pluginu, obě části tak vycházejí společně.
6. **release** — stáhne artifacty a vytvoří rovnou publikovaný GitHub Release s automaticky vygenerovanými poznámkami (`generate_release_notes`). Tag s pomlčkou (`v1.2.3-beta.1`) vyjde jako prerelease, který se nestane Latest. Ten akce nechá jako draft a publikuje ho až další krok, protože do publikovaného immutable releasu už soubory nahrát nejdou.

Artifacty jsou framework‑dependent (bez runtime). Kdo chce self‑contained, buildí si sám.

Názvy assetů v releasu jsou psané pro uživatele, ne podle RID: obsahují verzi z tagu (bez `v`) a čitelnou platformu (`windows-x64`, `windows-arm64`, `linux-x64`, `macos-arm64`, mapuje ji pole `platform` v matici):

| Job | Asset |
|---|---|
| publish-avalonia | `WorkTracker-1.15.0-windows-x64.zip`, …, `WorkTracker-1.15.0-macos-arm64.dmg` |
| publish-cli | `WorkTracker-CLI-1.15.0-windows-x64.zip`, … |
| publish-plugins | `WorkTracker-Plugin-Atlassian-1.15.0.zip`, … (složka uvnitř zůstává `WorkTracker.Plugin.Atlassian`) |

Interní názvy Actions artifactů (`matrix.artifact`) se do releasu nepropisují.

#### macOS `.app` bundle

GUI pro macOS není holá binárka jako na ostatních platformách, ale `WorkTracker.app` (CLI pro macOS zůstává zip s binárkou). Bundle není kosmetika — bez něj Finder ani Dock nemají jméno a ikonu, tray ikona a notifikační backend (`UNUserNotificationCenter`) nemají bundle identifier, na který by se navázaly, a Apple Silicon nepodepsanou binárku odmítne spustit úplně.

Sestavuje ho `build/macos/make-app-bundle.sh` (běží jen na macOS runneru, potřebuje `sips`, `iconutil`, `plutil` a `codesign`):

```
WorkTracker.app/
└── Contents/
    ├── Info.plist              # z build/macos/Info.plist, @VERSION@ se nahradí z tagu
    ├── MacOS/                  # jen apphost a nativní knihovny (.dylib/.so)
    └── Resources/
        ├── appsettings.json    # zbytek publish outputu
        └── WorkTracker.icns    # vygenerováno z resources/app-ico-macos.png
```

**Do `Contents/MacOS/` patří výhradně kód.** `codesign` každý soubor v tomto adresáři pečetí jako vnořený code object, takže obyčejný datový soubor shodí `codesign --verify --strict` hláškou `code object is not signed at all / In subcomponent: …`. Skript proto publish output rozděluje: spustitelná binárka a nativní knihovny do `MacOS/`, všechno ostatní do `Resources/`.

Aplikace tomu jde naproti dvojicí cest ve `WorkTrackerPaths` — mimo bundle obě vracejí `AppContext.BaseDirectory`, uvnitř bundlu se rozejdou:

| Cesta | V bundlu | K čemu |
|---|---|---|
| `AppContentDirectory` | `Contents/Resources` | co se distribuuje s aplikací — `appsettings.json` |
| `WritableBaseDirectory` | `~/Library/Application Support/WorkTracker` | co aplikace zakládá — `plugins/`, relativní cesta k databázi |

Do podepsaného bundlu se nesmí zapisovat, a plugin adresář se při startu zakládá (`Directory.CreateDirectory`) — na macOS proto pluginy nepatří dovnitř `.app`, ale do `~/Library/Application Support/WorkTracker/plugins/`.

`CFBundleIdentifier` je `io.github.vesnicancz.WorkTracker`, tedy stejná identita jako `DesktopEntry.AppId` na Linuxu. `CFBundleShortVersionString` snese jen tři čísla oddělená tečkou, takže se z tagu odřízne prefix `v` i prerelease část (`v1.14.0-beta.1` → `1.14.0`).

Do releasu jde bundle jako disk image `WorkTracker-{verze}-macos-arm64.dmg` s aplikací a zástupcem `Applications`. Workflow nechá skript postavit bundle rovnou do `publish/dmg/`, přidá k němu symlink na `/Applications` a `hdiutil create -format UDZO` z té složky udělá svazek beze změny — symlinky a podpis bundlu přežijí. `hdiutil` na hostovaných runnerech občas selže s `Resource busy`, proto ho krok zkouší až třikrát.

**Podpis.** Bez secretů s certifikátem (fork) je podpis ad-hoc (`codesign --sign -`). Aplikace se na Apple Silicon spustí a nehlásí „is damaged". Release se podepisuje certifikátem ze secretů, zatím self‑signed. Ani jeden z podpisů **není průchod Gatekeeperem** — stažený build pořád chce jedno ruční povolení; postup je v [uživatelské příručce](user-guide.md), z Terminálu stačí `xattr -dr com.apple.quarantine /Applications/WorkTracker.app`.

Krok *Import the signing certificate* v `release.yml` naimportuje certifikát do dočasného keychainu runneru, self‑signed certifikátu na runneru nastaví důvěru pro podpis kódu (bez ní `codesign` řetěz nepostaví) a jméno identity předá skriptu v `CODESIGN_IDENTITY`. Self‑signed identitu skript podepíše bez hardened runtime a časového razítka, stejně jako ad‑hoc. Uživatelé certifikátu důvěřovat nemusí.

**Dotazy Klíčenky.** Po každé aktualizaci se macOS zeptá na heslo jednou za každé uložené tajemství (tokeny pluginů, MSAL cache) a **self‑signed certifikát tomu nezabrání**. Klíčenka totiž kromě podpisu kontroluje u položky i *partition list*: aplikaci s certifikátem vydaným Applem v něm vede pod týmem (`teamid:…`), každou jinou pod otiskem konkrétního buildu (`cdhash:…`), viz `partitionIdForProcess` v [`clientid.cpp`](https://github.com/apple-oss-distributions/Security/blob/main/securityd/src/clientid.cpp). „Povolit vždy" proto platí jen do další verze. Odstraní to až Developer ID.

**Certifikát v secretech.** `.p12` v base64 je v secretu `MACOS_CODESIGN_P12`, heslo k němu v `MACOS_CODESIGN_P12_PASSWORD`. Z PowerShellu předej hodnotu přes `gh secret set … --body`: roura přidá na konec CRLF a `base64` na macOS ho odmítne. Identitu `Developer ID Application: …` skript podepíše s hardened runtime a `build/macos/entitlements.plist`; notarizaci workflow zatím nedělá.

---

## Vydání

Verzi neurčuje žádný soubor v repu — počítá ji **MinVer** z git tagu (`MinVerTagPrefix` = `v` v `Directory.Build.props`). Nic se ručně nebumpuje.

1. **Ujisti se**, že commit, který chceš vydat, je na `master`.
2. **Vytvoř tag** — tříčíselný `vMAJOR.MINOR.PATCH`, volitelně s prerelease částí (`v1.2.3-beta.1`):

   ```bash
   git tag v1.2.3
   git push origin v1.2.3
   ```

3. **CI** spustí `release.yml` (viz [výše](#githubworkflowsreleaseyml)) a vznikne rovnou publikovaný GitHub Release s artifacty a automaticky vygenerovanými poznámkami. Ty jdou po vydání upravit ručně.

### Testovací vydání (prerelease)

Tag s prerelease částí projde stejným procesem jako ostré vydání, jen z něj vznikne GitHub prerelease. Ten se nestane Latest, takže ho kontrola aktualizací (`/releases/latest`) ani odkazy na poslední verzi neuvidí a uživatelům stabilní verze se nenabídne. Tag nemusí být na `master`, takže jde ověřit i větev před mergem, workflow se ale bere z otagovaného commitu.

```bash
git tag v1.2.3-beta.1
git push origin v1.2.3-beta.1
```

- **Přechod na finální verzi** — prerelease je nižší než finální verze se stejným číslem, takže `1.2.3-beta.1` nabídne `1.2.3`.
- **Ostrá data** — Release build prerelease používá stejnou databázi a nastavení jako běžná instalace. Migrace v něm proběhne na ostré databázi, cesta zpět vede jen přes zálohu `worktracker.db.before-<migrace>.bak`.
- **Test notifikace o aktualizaci** — prerelease s nižším číslem, než má Latest (např. `v1.16.9-beta.1` při Latest `1.17.0`), po spuštění nabídne Latest.
- **Úklid** — `gh release delete v1.2.3-beta.1 --cleanup-tag` smaže release i tag na GitHubu. Lokální tag smaž zvlášť (`git tag -d v1.2.3-beta.1`), jinak z něj MinVer dál počítá verzi lokálních buildů. Repo má zapnuté immutable releases, u kterých GitHub podle dokumentace název smazaného tagu znovu použít nedovolí, takže další pokus počítej s dalším číslem (`-beta.2`).

---

## Časté problémy při vývoji

### `file is locked` při buildu GUI projektu

Běží ještě instance aplikace, třeba jen v tray. Zavři ji a pusť build znovu.

### Plugin se po publishi neobjevuje

1. `.dll` musí být v plugin adresáři: výchozí `plugins/` vedle binárky (na macOS `~/Library/Application Support/WorkTracker/plugins/`), případně v adresářích z `Plugins:Directories`. Prohledávají se i podsložky.
2. Jméno souboru musí **začínat prefixem** `WorkTracker.Plugin.` — loader filtruje podle něj (`WorkTracker.Plugin.Abstractions.dll` přeskakuje).
3. DLL musí obsahovat **neabstraktní třídu implementující `IPlugin`** (v praxi jedno z `IWorklogUploadPlugin` / `IWorkSuggestionPlugin` / `IStatusIndicatorPlugin` / `IRemoteControlPlugin`).
4. V logu najdeš selhání načtení (`Failed to load plugin …`, `No plugin types found in …`) i úspěšně načtené pluginy (`Loaded plugin: …`). Jednotlivé pokusy (`Loading plugin from …`) jsou na úrovni Debug, takže se do logu nezapíšou.
5. Plugin sestavený proti jiné major verzi `WorkTracker.Plugin.Abstractions` se nenačte (v logu `Plugin … was built for version …`). Build bez git tagů má verzi 0.0.0, takže k němu patří plugin sestavený stejně.
6. Nově nalezený plugin je ve výchozím stavu **vypnutý** — zapni ho v Nastavení → Pluginy.

Jak hostitel pluginy hledá a načítá, popisuje [architecture.md](architecture.md#plugin-systém).

### Avalonia XAML: chyba typu v bindingu

Compiled bindings hlídají typy už při překladu XAML. Když část view potřebuje jiný `DataContext` než zbytek, vyčleň ji do samostatného `UserControl` s vlastním `x:DataType` — jinak si binding bere typ z rodiče a překlad selže.
