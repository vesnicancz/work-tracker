# Uživatelská příručka

Průvodce ovládáním WorkTrackeru od prvního spuštění až po pokročilé funkce. Pokud hledáš stručný přehled, začni v [README.cs.md](../README.cs.md).

---

## Obsah

1. [Instalace](#instalace)
2. [První spuštění](#první-spuštění)
3. [Umístění dat](#umístění-dat)
4. [CLI](#cli)
5. [Avalonia GUI](#avalonia-gui)
6. [Konfigurace pluginů](#konfigurace-pluginů)
7. [Work Suggestions](#work-suggestions)
8. [Odesílání worklogů](#odesílání-worklogů)
9. [Pomodoro](#pomodoro)
10. [Oblíbené položky](#oblíbené-položky)
11. [System tray a notifikace](#system-tray-a-notifikace)
12. [Lokalizace a vzhled](#lokalizace-a-vzhled)
13. [Automatické aktualizace](#automatické-aktualizace)
14. [Řešení problémů](#řešení-problémů)

---

## Instalace

### Z GitHub Releases (doporučeno)

Na stránce [Releases](https://github.com/vesnicancz/work-tracker/releases/latest) jsou k dispozici předem připravené balíčky pro všechny podporované platformy:

| Balíček | Obsah | Platformy |
|---------|-------|-----------|
| `WorkTracker-{verze}-{platforma}.zip` / `.dmg` | GUI aplikace (na macOS jako `.dmg`) | `windows-x64`, `windows-arm64`, `linux-x64`, `macos-arm64` |
| `WorkTracker-CLI-{verze}-{platforma}.zip` | Konzolová aplikace | `windows-x64`, `windows-arm64`, `linux-x64`, `macos-arm64` |
| `WorkTracker-Plugin-{Name}-{verze}.zip` | Platformně neutrální pluginy (Atlassian, GoranG3, Luxafor, Mcp, Office365Calendar, StreamDeck). StreamDeck obsahuje i doplněk do aplikace Stream Deck, viz [plugins/stream-deck.md](plugins/stream-deck.md) | — |

`macos-arm64` je build pro Macy s Apple Siliconem (M1 a novější).

**Postup (Windows, Linux):**

1. Stáhni si balíček pro svůj operační systém a architekturu.
2. Rozbal do libovolné složky.
3. Chceš‑li pluginy, rozbal je do podsložky `plugins/` vedle spustitelného souboru.
4. Spusť aplikaci — databáze se vytvoří automaticky při prvním startu, `settings.json` při prvním uložení.

**Postup (macOS):**

1. Stáhni `WorkTracker-{verze}-macos-arm64.dmg` a otevři ho.
2. V okně, které se objeví, přetáhni **WorkTracker** na zástupce **Applications**. Pak můžeš disk vysunout a `.dmg` smazat.
3. Při prvním spuštění tě zastaví Gatekeeper — build není podepsaný certifikátem Apple Developer ID. Povol ho jednou:
   - **macOS 15 (Sequoia) a novější:** spusť WorkTracker, v dialogu „WorkTracker nebyl otevřen“ klikni na **Hotovo**. Pak otevři **Nastavení systému → Soukromí a zabezpečení**, sjeď dolů k hlášce o WorkTrackeru, klikni na **Přesto otevřít** a potvrď heslem. Pravý klik → Otevřít tu už nefunguje, Apple tuhle zkratku v macOS 15 zrušil.
   - **macOS 14 a starší:** ve Finderu na aplikaci klikni pravým tlačítkem → **Otevřít** a v dialogu znovu **Otevřít**.
   - **Z Terminálu (kterákoli verze):** `xattr -dr com.apple.quarantine /Applications/WorkTracker.app`

   Potom už aplikace startuje normálně. Každá nově stažená verze ale potřebuje povolení znovu.

   Jakmile máš v pluginech uložené tokeny, zeptá se macOS po každé aktualizaci na heslo ke Klíčence, jednou za každý z nich. Zvol **Povolit vždy**, jinak se bude ptát při každém spuštění.
4. Pluginy rozbal do `~/Library/Application Support/WorkTracker/plugins/` — do podepsaného bundlu `WorkTracker.app` se nezapisuje.

Balíčky jsou framework‑dependent (není zahrnutý .NET runtime). Je potřeba mít nainstalovaný **.NET 10 Runtime**.

### Build ze zdrojových kódů

```bash
git clone https://github.com/vesnicancz/work-tracker.git
cd work-tracker

dotnet publish src/WorkTracker.Avalonia -c Release -r win-x64 --self-contained false
dotnet publish src/WorkTracker.CLI      -c Release -r win-x64 --self-contained false
```

Publikované soubory najdeš v `src/<Projekt>/bin/Release/net10.0/<rid>/publish/`.

RID (runtime identifier) si zvol podle své platformy: `win-x64`, `win-arm64`, `linux-x64`, `osx-arm64`. Na Intel Macu si můžeš z těchto zdrojů vybuildit `osx-x64` sám, releasy ho nenabízejí.

---

## První spuštění

Při prvním startu aplikace:

1. Vytvoří se adresář s uživatelskými daty (`%LocalAppData%\WorkTracker\` na Windows).
2. Proběhne migrace SQLite databáze (`worktracker.db`).
3. Načtou se pluginy ze složky `plugins/` vedle spustitelného souboru (typicky `{AppContext.BaseDirectory}/plugins`; uvnitř macOS `.app` z `~/Library/Application Support/WorkTracker/plugins`).
4. Nově nalezený plugin je ve výchozím stavu vypnutý — zapneš ho v **Nastavení → Pluginy**. Když se zapnutý plugin nepodaří inicializovat (např. chybí konfigurace), zapíše se to jen do logu.

Doporučený postup pro nového uživatele:

1. Spusť Avalonia GUI.
2. Otevři **Nastavení** (tlačítko vlevo dole v postranním panelu).
3. Nakonfiguruj pluginy, které chceš používat — viz [Konfigurace pluginů](#konfigurace-pluginů).
4. Nastav Pomodoro, vzhled (režim aplikace a barvu zvýraznění) a jazyk podle chuti.
5. Vytvoř si první záznam (tlačítko **Spustit práci** nebo `Ctrl+Shift+W`).

---

## Umístění dat

WorkTracker v Release buildu používá pro všechna perzistentní data jednu složku podle OS:

| OS | Cesta |
|----|-------|
| Windows | `%LocalAppData%\WorkTracker\` (např. `C:\Users\Pepa\AppData\Local\WorkTracker\`) |
| Linux | `$XDG_DATA_HOME/WorkTracker/` nebo `~/.local/share/WorkTracker/` |
| macOS | `~/Library/Application Support/WorkTracker/` |

> **Environment suffix:** V non‑Production prostředí (proměnná `DOTNET_ENVIRONMENT` nebo `ASPNETCORE_ENVIRONMENT` != `Production`) se k názvu složky přidá suffix, takže místo `WorkTracker` může být `WorkTracker_Development`. Debug build (tedy i běžný `dotnet run` z vývojového stromu) nastaví `Development` sám, pokud proměnnou nenastavíš, takže reálná cesta je např. `%LocalAppData%\WorkTracker_Development\`. Databáze je v Debug buildu `worktracker-dev.db` vedle spustitelného souboru. Release build bez přepisu env proměnné používá čisté `WorkTracker`. Pokud nevíš, jaká cesta se použije, zkontroluj `logs/` — najdeš je ve správné složce podle aktuálního prostředí.

Obsah:

```
WorkTracker/
├── worktracker.db              SQLite databáze (automaticky migrovaná)
├── worktracker.db.before-*.bak Kopie databáze z doby před migrací (po ověření můžeš smazat)
├── settings.json               Uživatelské nastavení (pluginy, vzhled, Pomodoro…)
├── settings.json.bak           Předchozí verze nastavení
├── settings.json.unreadable-*.bak Nastavení, které se nepodařilo načíst (jen když se to stane)
├── logs/
│   ├── worktracker-YYYYMMDD.log     Logy GUI aplikace
│   └── worktracker-cli-YYYYMMDD.log Logy CLI
└── keys/                       MSAL token cache (standardně šifrovaná OS keystoreem; na některých Linux instalacích může spadnout na nešifrovanou cache — viz warning v logu)
```

Logy se rotují denně, uchovává se posledních **14 souborů**. Citlivá data (API tokeny) v `settings.json` **nejsou** v plaintextu — jsou nahrazena placeholderem `CS:{pluginId}:{fieldKey}` a skutečná hodnota je v systémovém credential storu.

Pokud potřebuješ data přenést na jiný stroj, obvykle stačí zkopírovat `worktracker.db`, `settings.json` a případně `logs/`. Pozor na dvě věci, které **se přenést nedají**:

- **Tokeny v OS credential storu** (šifrovaná pole z `settings.json`) — leží mimo tuto složku a bude nutné je na cílovém stroji znovu zadat v Nastavení.
- **MSAL cache v `keys/`** — je vázaná na konkrétní OS účet a stroj přes DPAPI (Windows), Keychain (macOS) nebo libsecret (Linux), takže po zkopírování jinam typicky nebude čitelná. Na některých Linux instalacích navíc může být uložená méně chráněně. Při migraci je bezpečnější `keys/` **nekopírovat** a na cílovém stroji se znovu přihlásit přes **Otestovat připojení**.

### Přepis cesty k databázi

Cestu k databázi lze přepsat v `appsettings.json` (soubor vedle spustitelného souboru aplikace — platí pro GUI i CLI; na macOS je uvnitř `WorkTracker.app/Contents/Resources/` a jeho úprava naruší podpis bundlu):

```json
{
  "Database": {
    "Path": "D:\\zaloha\\worktracker.db",
    "Pooling": true
  }
}
```

Relativní cesta se vyhodnocuje vůči adresáři aplikace (uvnitř macOS `.app` vůči `~/Library/Application Support/WorkTracker/`). Pokud nakonfigurovaný adresář není dostupný (např. odpojený disk), CLI skončí s chybou a GUI nabídne opakování — záměrně nespadne zpět na výchozí umístění, aby se data tiše nerozdělila do dvou databází.

### Sdílení databáze mezi OS (dual boot, flash disk)

Databázi lze umístit na sdílené úložiště (např. flash disk s exFAT) a používat střídavě z Windows i Linuxu. Doporučené nastavení:

```json
{
  "Database": {
    "Path": "E:\\WorkTracker\\worktracker.db",
    "Pooling": false
  }
}
```

Na Linuxu bude v `appsettings.json` u tamní instalace cesta odpovídat mount pointu, např. `/mnt/flash/WorkTracker/worktracker.db` — každý OS má vlastní instalaci aplikace, a tedy vlastní `appsettings.json`.

Co je pro removable média zajištěno:

- **`"Pooling": false`** — bez poolingu se soubor databáze zavírá po každé operaci, takže disk jde bezpečně vysunout i za běhu aplikace (jen ne uprostřed zápisu). S výchozím `"Pooling": true` drží aplikace soubor otevřený po celou dobu běhu a vysunutí by Windows blokovaly.
- **Journal mode `DELETE`** — aplikace při startu vynucuje rollback journal místo WAL. WAL nechává na disku pomocné soubory `-wal`/`-shm` a na exFAT (bez žurnálování souborového systému) je při náhlém odpojení rizikový.
- **Opakování pokusu při startu** — když disk při spuštění GUI není připojený, aplikace neskončí, ale zobrazí dialog **Databázi se nepodařilo otevřít** s cestou k databázi a tlačítky **Zkusit znovu** / **Ukončit**. Připoj disk a klikni na *Zkusit znovu* — aplikace zopakuje celý start (DI kontejner, migrace, pluginy) bez nutnosti spouštět ji ručně znovu. CLI retry nenabízí — jednorázový příkaz nemá na co čekat — ale vypíše stejnou informaci jako chybovou hlášku a skončí s exit code 1.

Omezení:

- **Nespouštěj aplikaci na obou OS zároveň** (dual boot to přirozeně vylučuje) ani nenechávej běžet druhou instanci nad stejným souborem přes síťové sdílení — SQLite locking na exFAT/síti není spolehlivý.
- Sdílí se jen databáze. `settings.json`, tokeny v OS credential storu a MSAL cache zůstávají per-OS (viz výše) — pluginy je potřeba nakonfigurovat na každém OS zvlášť.
- Disk vysunuj/odpojuj ideálně po ukončení aplikace, nebo alespoň v klidu (bez běžícího záznamu, který se právě ukládá).

---

## CLI

CLI klient se jmenuje `WorkTracker.CLI` (při vývoji spouštěn jako `dotnet run --project src/WorkTracker.CLI --`).

CLI a GUI pracují se stejnou databází. Běžící GUI změny provedené přes CLI samo načte, nejpozději do několika sekund.

Každý příkaz načte jen to, co potřebuje: `help` a `version` fungují i bez dostupné databáze, `providers` pluginy jen vypíše, nikam se nepřipojuje, a `send` spustí jen worklog plugin, do kterého se odesílá. LED Luxafor ani jiné pluginy běžícího GUI se tak CLI nedotkne.

> **Poznámka k zápisu příkazů:** Příklady v této kapitole píšou jen `WorkTracker.CLI` pro čitelnost. Podle platformy a nastavení `PATH` potřebuješ:
>
> - **Windows** (PowerShell/CMD): `WorkTracker.CLI.exe …`, nebo `.\WorkTracker.CLI.exe …` z lokální složky.
> - **Linux / macOS**: `./WorkTracker.CLI …` z lokální složky, nebo `WorkTracker.CLI …` pokud binárku přidáš do `PATH` (`export PATH=$PATH:/cesta/k/worktracker`).

### Přehled příkazů

```
WorkTracker.CLI <command> [args]

start [ticket-id] [popis] [čas]    Začít nový záznam
stop  [čas]                        Ukončit aktivní záznam
status                             Zobrazit aktivní záznam
list  [datum]                      Výpis záznamů za den
edit  <id> [options]               Upravit existující záznam
delete <id>                        Smazat záznam
send  [week] [datum]               Odeslat worklog do externího systému
providers                          Výpis worklog pluginů a jejich stavu
version, --version, -v             Verze aplikace
help, --help, -h                   Tato nápověda (vypíše se i bez argumentů)

--json                             JSON výstup (list, status, providers)
--plain                            Řádkový výstup pro pipe (list, status, providers)
--yes, -y                          Přeskočit potvrzení (send)
--provider=<id>                    Vybrat worklog plugin (send)
```

### Parsování `start`

Příkaz `start` je volnější — akceptuje různé kombinace:

```bash
WorkTracker.CLI start PROJ-123
WorkTracker.CLI start PROJ-123 "Bug fix v autentizaci"
WorkTracker.CLI start PROJ-123 "Bug fix" 09:00
WorkTracker.CLI start "Standup meeting"
WorkTracker.CLI start "Standup meeting" "2026-04-09 09:00"
```

Logika:

- Pokud začátek vstupu odpovídá regex vzoru `^([a-zA-Z0-9]+-[0-9]+)` (z `JiraPatterns.TicketId()`), považuje se za **ticket ID**. Vzor nemá hranici slova, takže z `PROJ-123abc` vznikne ticket `PROJ-123` a popis `abc`. Prefix může mít písmena i číslice, je case‑insensitive, ale **nepovoluje underscore** — `PROJ-123` i `proj-123` fungují, `WORK_TRACKER-42` ne.
- Kód projektu (část ticketu před první pomlčkou) se uloží velkými písmeny, z `proj-123` vznikne `PROJ-123`. Platí to pro každé uložení záznamu v CLI i v GUI; dřív uložené záznamy zůstanou, jak jsou.
- Nejdřív se zkusí poslední dva tokeny jako datum + čas, pak poslední token jako čas. Parsuje se podle aktuální kultury (`DateTime.TryParse`), typicky `HH:mm`, `HH:mm:ss` nebo `yyyy-MM-dd HH:mm`. Pokud to vyjde, je to `start time`, jinak je token součástí popisu.
- Zbytek je popis práce.
- Validace: **musí být zadán alespoň ticket ID nebo popis.**

Pokud je aktivní jiný záznam, automaticky se zastaví na začátku nového (v rámci jedné transakce).

### `stop`

```bash
WorkTracker.CLI stop             # konec = teď
WorkTracker.CLI stop 17:30       # konec = dnes 17:30
WorkTracker.CLI stop "2026-04-09 17:30"
```

Když mezitím začal jiný záznam, třeba schůzka zadaná dopředu, skončí práce na jeho začátku, viz [Běžící práce a schůzky](#běžící-práce-a-schůzky).

Pokud žádný záznam není aktivní, vypíše upozornění a vrátí exit code `1` (stejný kód vrací i jiné chyby, například neplatný formát času; důvod je na stderr).

### `status`

Zobrazí tabulku s ID, ticketem, popisem, startem a doposud uběhlou dobou aktuálně běžícího záznamu:

```bash
WorkTracker.CLI status
```

### `list`

```bash
WorkTracker.CLI list              # dnes
WorkTracker.CLI list 2026-04-08   # konkrétní den
```

Vrací tabulku se záznamy za daný den včetně celkového času.

### `edit`

```bash
WorkTracker.CLI edit 5 --ticket=PROJ-456
WorkTracker.CLI edit 5 --start=09:00 --end=17:30
WorkTracker.CLI edit 5 --desc="Nový popis"
WorkTracker.CLI edit 5 --start="2026-04-09 09:00" --end="2026-04-09 17:30"
```

> **Pozor:** Samotný čas znamená dnešek, ne den původního záznamu. U staršího záznamu proto uveď celé datum.

Nezadané parametry zůstávají nezměněny. Pokud by se nové časy překrývaly s jiným existujícím záznamem, CLI úpravu odmítne s chybou a vrátí exit code `1` — kolizi vyřeš ručně, nebo v GUI, které nabídne ořez, posun, rozdělení či smazání kolidujícího záznamu.

### `delete`

```bash
WorkTracker.CLI delete 5
```

### `send`

```bash
WorkTracker.CLI send                    # dnes
WorkTracker.CLI send 2026-04-08         # konkrétní den
WorkTracker.CLI send week               # aktuální týden
WorkTracker.CLI send week 2026-04-08    # týden obsahující dané datum
```

Postup (předpokládá, že je alespoň jeden worklog plugin povolený):

1. Aplikace načte záznamy z databáze pro zvolený rozsah.
2. Ukáže náhled v tabulce (ticket, start, konec, délka).
3. Požádá o potvrzení `[y/n]` — výchozí je **ano**, takže Enter odešle.
4. Zavolá povolený `IWorklogUploadPlugin`. Pokud máš více worklog pluginů povolených, příkaz bez `--provider=<id>` skončí chybou a vypíše je, aby worklogy neodešly do jiného systému, než jsi chtěl. Plugin vybereš přes `--provider=<id>` (s rovnítkem, varianta s mezerou nefunguje), jeho id vypíše `providers`. Ten ukazuje i vypnuté pluginy, a ty odeslání odmítnou, protože nejsou inicializované.
5. U týdenního odesílání se při částečném úspěchu vypíše seznam selhaných dnů a důvody.

Odesílají se jen dokončené záznamy (s koncem). Neplatné záznamy (např. delší než 24 h) a záznamy bez ticketu u pluginu, který ticket vyžaduje (Tempo), aplikace pluginu nepošle: vypíše je mezi neúspěšnými i s důvodem (`No ticket, which the provider requires`), ostatní odešle a `send` skončí s exit kódem `1`.

> **Pozor — konfigurace pluginů:** CLI pluginy načítá a povoluje podle `settings.json`, který zapisuje GUI. Zapnout a nastavit plugin proto jde jen v GUI; dokud tam žádný worklog plugin povolený není, skončí `send` po náhledu a potvrzení chybou `No worklog upload plugin available`. Když není co odeslat, vypíše jen `No completed entries to send` a vrátí `0`. Aktuální stav ukáže `WorkTracker.CLI providers`.

### Výstup pro skripty a pipe

Příkazy `list`, `status` a `providers` mají kromě tabulky ještě dva formáty pro skripty:

- **`--json`**: JSON se stabilní strukturou. Pole se jen přidávají, nikdy se nepřejmenovávají ani neodebírají.
- **`--plain`**: jeden záznam na řádek, sloupce oddělené TABem, bez hlavičky, barev a rámečků. Chybějící hodnota je `-`, délky jsou v celých minutách.

Když stdout nesměřuje do terminálu (pipe, přesměrování do souboru), CLI přepne na `--plain` **samo**. V terminálu ho vynutíš přepínačem. Pokud je zadaný `--json`, má přednost.

| Příkaz | Sloupce |
|--------|---------|
| `list` | id, ticket, popis, start, konec, minuty, `active`/`completed` |
| `status` | totéž jako `list`, minuty jsou doposud uběhlá doba. Bez aktivního záznamu je výstup prázdný. |
| `providers` | id, název, `enabled`/`disabled` |

```bash
WorkTracker.CLI list | grep PROJ-123                                       # záznamy jednoho ticketu
WorkTracker.CLI list 2026-04-08 | awk -F'\t' '$6!="-"{s+=$6} END{print s}'  # součet minut za den
WorkTracker.CLI list | wc -l                                               # počet záznamů
WorkTracker.CLI providers | cut -f1                                        # jen id pluginů
```

Chyby jdou vždy na stderr; v režimu `--plain` a `--json` i upozornění, takže se do dat nepřimíchají.

---

## Avalonia GUI

Cross‑platform desktopová aplikace. Hlavní okno je rozdělené na **levý postranní panel** s rychlými akcemi a **pravou hlavní plochu** se seznamem záznamů.

### Hlavní okno

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/main-window-dark.png">
  <img alt="Hlavní okno WorkTrackeru na macOS, v angličtině" src="images/main-window.png">
</picture>

**Levý postranní panel** (shora dolů):

- **Karta běžící práce** (jen když běží záznam nebo probíhá schůzka) — odznak „Běží od 16:30“, uběhlý čas (`H:MM:SS`), ticket, popis a tlačítko **Zastavit práci**. U schůzky je pod časem i její konec („do 11:00“) a tlačítko ji ukončí teď. Když během práce začne záznam s pevným časem, třeba schůzka zadaná dopředu, aplikace práci sama ukončí na jeho začátku, viz [Běžící práce a schůzky](#běžící-práce-a-schůzky).
- **Karta „Nic neběží“** (když neběží nic) — kdy běžela naposledy dokončená práce za posledních 7 dní („Naposledy včera 16:30–17:45“), její ticket a popis a tlačítko **Pokračovat**, které ji spustí znovu. Bez takové práce karta jen radí začít psát do pole Nová práce.
- **Nová práce** — jednořádkové pole s nápovědou `PROJ-123 Na čem pracuješ?` a na Windows a Linuxu tlačítko **Spustit práci**; na macOS práci spustí Enter. Stejné rozpoznání ticketu jako v CLI `start` (čas na konci se ale nerozpoznává a zůstane v popisu): pokud text začíná Jira kódem (`^([a-zA-Z0-9]+-[0-9]+)` — písmena/číslice, bez underscore), rozpozná se jako ticket; zbytek je popis. Pokud už jiný záznam běží, automaticky se na začátku nového zastaví.
- **Pomodoro** (jen když je zapnuté v **Nastavení → Pomodoro**) — kroužek s průběhem fáze. V klidu tlačítko ▶ **Spustit Pomodoro**; když běží, fáze, zbývající čas, počet pomodor a ikony **Přeskočit** a **Zastavit**.
- **Oblíbené** (jen když nějaké máš v **Nastavení → Oblíbené**) — klik na položku s hvězdou hned spustí práci, klik na šablonu (ikona dokumentu s tužkou) otevře dialog nového záznamu s předvyplněnými hodnotami. Stejné položky nabízí i menu ikony v oznamovací oblasti.
- **Spodní sekce**:
  - **Odeslat worklogy** — otevře dialog s náhledem worklogu a výběrem pluginu pro odeslání.
  - **Nastavení** — otevře Settings okno. Na macOS totéž udělá `⌘,` a položka **Nastavení…** v nabídce aplikace v řádku nabídek; **O aplikaci WorkTracker** tamtéž otevře Nastavení na stránce O aplikaci. Řádek nabídek má na macOS i nabídky **Úpravy** (Zpět, Znovu, Vyjmout, Kopírovat, Vložit, Vybrat vše) a **Okno** (Minimalizovat, Zavřít okno `⌘W`).

**Pravá plocha — Záznamy práce:**

- **Záhlaví**: titulek **Záznamy práce** a pod ním zvolený den slovy („Středa 9. prosince 2026“). Vpravo navigace datem a akce:
  - `‹` předchozí den, `›` následující den, **Dnes** skočí na dnešek. Datum vybereš na Windows a Linuxu v poli mezi šipkami, na macOS v kalendáři, který otevře ikona kalendáře.
  - ↻ **Obnovit** — znovu načte záznamy za zvolený den.
  - 💡 **Návrhy** (žárovka; vidět jen se zapnutým pluginem návrhů) — otevře pod tlačítkem panel s návrhy (viz [Work Suggestions](#work-suggestions)).
  - **+ Nový záznam** — otevře dialog pro ruční vytvoření záznamu s plnými poli (ticket, popis, začátek, konec).
- **Přehled dne**: celkový čas za zvolený den, pod ním součty podle projektu (prefix ticketu před pomlčkou, např. `DEMO`; záznamy bez ticketu zvlášť) a časová osa. Osa ukazuje 8–18 h (rozsah se mění v **Nastavení → Obecné → Časová osa dne**) a rozšíří se na celé hodiny, když záznamy začínají dřív nebo končí později. Každý záznam je na ní blok v barvě svého projektu, běžící záznam je zelený (probíhající schůzka nebo jiný záznam s pevným koncem celý, dokud probíhá) a u dneška svislá čára v červené značí aktuální čas. Barvu zvýraznění má projekt s nejvíc časem za den, druhý je fialový, další berou barvy z pevné palety.
  - **Denní cíl** (z **Nastavení → Obecné → Denní cíl**): vedle celkového času je „z 8 h“. Dokud cíl splněný není, ukazuje lišta, kolik z něj máš, a text „zbývá **18 min**“; když dnes něco běží (i probíhající schůzka nebo jiný záznam s pevným koncem), přibude „· cíl kolem 17:30“ (teď plus zbývající čas). U minulého dne je místo toho „chybělo …“, pokud v něm už nic neběží; záznam běžící přes půlnoc ukazuje u předchozího dne dál „zbývá …“, jen bez odhadu. Splněný cíl ukáže štítek „Splněno v 17:30“ — kdy součet záznamů dne cíl dosáhl — a čas navíc „+25 min přesčas“. Oba časy jsou zaokrouhlené na celé minuty.
  - Na ose je cíl svislou čarou v barvě zvýraznění s popiskem „cíl 8 h“, v čase splnění, nebo u dneška s běžící prací v odhadovaném čase; mezi čarou aktuálního času a čárou cíle je pak přerušovanými čarami nahoře a dole naznačená práce, která zbývá. Popisek se vynechá, když by zasahoval do legendy nad osou. Část záznamů za čárou cíle (přesčas) je oranžová. Když cíl splněný není a nic neběží, nebo by odhad vyšel až na další den, čára ani popisek nejsou. Osa se kvůli čáře cíle rozšíří stejně jako kvůli záznamům.
  - Den bez záznamů a budoucí dny cíl neukazují; u dneška se záznamy je pak vedle celkového času „dnes“. Do odpracovaného času se počítá i běžící záznam a záznamy bez ticketu, záznamy, které se překrývají, se sčítají jako v celkovém čase. Záznamy dneška, které ještě neproběhly (třeba schůzka z kalendáře na odpoledne), se do cíle počítají až v čase, kdy probíhají; dokud nějaký takový je, stojí vedle celkového času odpracováno do teď, např. „2 h 00 min z 8 h“. Zobrazení cíle vypíná přepínač **Zobrazovat denní cíl**.
- **Seznam záznamů** se sloupci:
  - **Ticket** — Jira kód záznamu (bez ticketu `—`), v barvě svého projektu z přehledu dne
  - **Popis**
  - **Začátek** — čas startu (`H:mm`)
  - **Konec** — čas ukončení (`H:mm`, u běžícího záznamu „běží“)
  - **Trvání** — `30 min`, `1 h 45 min`; u běžícího záznamu běžící čas `H:MM:SS`
  - Akce na řádku pod myší a na vybraném řádku:
    - ▶ **Restartovat práci na tomto ticketu** — spustí nový záznam se stejným ticketem a popisem (rychlý restart z historie). U běžícího záznamu se toto tlačítko nezobrazuje.
    - ✎ **Upravit** — otevře dialog editace záznamu.
    - 🗑 **Smazat** — po potvrzení v dialogu **Smazat záznam …?** záznam odstraní. Výchozí tlačítko (Enter i Esc) je **Zrušit**.
  - Běžící záznam poznáš podle zelené tečky u ticketu a tučného popisu.
- **Den bez záznamů**: místo seznamu je uprostřed, co s tím. Dnes „Na dnešek zatím nic“ s radou, jak začít, a tlačítky **Přidat záznam…** (nový záznam pro zobrazený den) a **Návrhy** (jen s pluginem návrhů). Minulý den „Na tento den nejsou žádné záznamy“ jen s **Přidat záznam…**, budoucí den „Tento den ještě nenastal“ bez tlačítek. Celkový čas „0 min“ je šedý.
- **Spodní řádek**: počet záznamů („8 záznamů · 1 běží“, bez záznamů „Žádné záznamy“) a celkový čas za den.
- **Načítání**: když start nebo načtení dne trvá déle než 300 ms (třeba databáze na pomalém disku), jsou místo přehledu dne a seznamu (při startu i místo karty práce) šedé tvary bez animace a spodní řádek říká „Načítání…“. Rychlé načtení je nikdy neukáže, takže okno neproblikne.

Dvojklik na řádek otevře dialog editace záznamu.

**Zkratky hlavního okna** jsou pevné, jak je zvykem v aplikacích každého systému. Na Windows a Linuxu je ukazují tooltipy tlačítek („Nový záznam (Ctrl+N)“), na macOS nabídky **Soubor** a **Zobrazení** v menu baru (tam je jde změnit v *Nastavení systému → Klávesnice → Klávesové zkratky → Zkratky aplikací*). Dokud je otevřený dialog, nedělají nic.

| Akce | Windows a Linux | macOS |
|---|---|---|
| Nový záznam | `Ctrl+N` | `⌘N` |
| Zastavit práci | `Ctrl+.` | `⇧⌘.` |
| Návrhy | `Ctrl+L` | `⌘L` |
| Předchozí / následující den | `Alt+←` / `Alt+→` | `⌘[` / `⌘]` |
| Dnes | `Ctrl+T` | `⌘T` |
| Odeslat worklogy | `Ctrl+Shift+S` | `⇧⌘S` |
| Nastavení | `Ctrl+,` | `⌘,` |

**Globální zkratky:** fungují, i když je aplikace na pozadí nebo schovaná v oznamovací oblasti či menu baru. `Ctrl+Shift+W` vytvoří nový work item. Druhá zkratka ukáže hlavní okno; ve výchozím stavu žádné klávesy nemá, nastavíš si je v Nastavení. Na Windows a macOS je změníš v Nastavení → Obecné, řádky **Zobrazit okno odkudkoli** a **Nový záznam odkudkoli**. Na Linuxu je registruje desktop, viz [Globální zkratka na Linuxu](#globální-zkratka-na-linuxu). Na macOS je to **Control**+Shift+W, viz [Globální zkratka na macOS](#globální-zkratka-na-macos).

### Globální zkratka na macOS

Na macOS si zkratku registruje aplikace sama přes systémové API pro globální zkratky (Carbon `RegisterEventHotKey`). Nepotřebuje k tomu žádné oprávnění v Soukromí a zabezpečení (ani Accessibility, ani Input Monitoring) a stisk zachytí jen pro sebe, do aktivní aplikace se nedostane.

- Výchozí zkratka je **Control+Shift+W**, tedy stejné klávesy jako na Windows a Linuxu. Command+Shift+W to není schválně: tu má Finder, Safari i většina ostatních aplikací pro zavření okna a globální zkratka by ji vzala všem.
- Klávesa se bere podle polohy na klávesnici (místo, kde je W v rozložení US), ne podle znaku.
- Když má stejnou kombinaci zabranou jiná aplikace, macOS registraci odmítne; do logu se zapíše varování a WorkTracker běží dál bez zkratky. Při změně v Nastavení to macOS hlásí jen někdy, proto nová zkratka nemusí fungovat, i když ji Nastavení přijalo.

### Globální zkratka na Linuxu

Na Windows si zkratku registruje aplikace sama. Na Linuxu to nejde — pod Waylandem klient principiálně nevidí klávesy mířené do jiného okna — takže zkratku registruje **desktop** přes portál `org.freedesktop.portal.GlobalShortcuts`. Aplikace o ni jen požádá; co se skutečně nabinduje, rozhoduje desktop a uživatel.

Praktické důsledky:

- **Zkratky se objeví v nastavení desktopu** a dají se tam přebindovat nebo úplně zrušit. Na KDE Plasma je to *Systémová nastavení → Klávesové zkratky*, pod položkou WorkTracker. `Ctrl+Shift+W` pro nový záznam je jen návrh; když ji má něco jiného zabrané, desktop může přiřadit jinou nebo žádnou. **Otevřít WorkTracker** žádné klávesy nenavrhuje, přiřadíš si je tam. Kdo měl zkratku nového záznamu z dřívější verze, uvidí po aktualizaci dialog desktopu jednou znovu, kvůli nové zkratce.
- **GNOME se před zaregistrováním zeptá** potvrzovacím dialogem. Dokud na něj neodpovíš, zkratka nefunguje — zbytek aplikace ale jede normálně.
- **Potřebuješ desktop, který portál umí.** KDE Plasma a GNOME 46+ ano; na wlroots kompozitorech je potřeba `xdg-desktop-portal-wlr` nebo `-hyprland`. Na desktopu bez podpory se do logu zapíše důvod a aplikace běží dál bez zkratky.
- **Funguje i na X11**, protože portál řeší obě session. Vlastní X11 implementace (`XGrabKey`) v aplikaci není.

#### Zkratka se po restartu ztratí

Desktop si zkratku pamatuje podle **application ID**. To si portál odvodí z toho, jak byla aplikace spuštěná:

- Spuštění **z menu nebo z autostartu** přes nainstalovaný `.desktop` soubor — session ji pustí v systemd scope pojmenovaném podle app id, portál ho přečte a zkratka se uloží pod `io.github.vesnicancz.WorkTracker`. Přežije restart aplikace i přebindování uživatelem.
- Spuštění **ručně z terminálu** — portál nemá z čeho app id odvodit a založí náhodné jméno na jedno sezení. Zkratka v tom běhu funguje, ale po ukončení aplikace zmizí a příště se založí nová.

Aplikace se portálu představí sama přes `org.freedesktop.host.portal.Registry`, což tenhle rozdíl smaže — to ale umí až xdg-desktop-portal 1.21 a novější. Na starším portálu je řešení pustit aplikaci normálně z menu nebo nechat zapnutý autostart; desktop entry si aplikace instaluje sama při prvním spuštění.

### Okno Nastavení

Otevírá se kliknutím na **Nastavení** v levém dolním rohu hlavního okna. Na Windows a Linuxu je to dialog nad hlavním oknem, které je do jeho zavření zablokované. Na macOS je to samostatné okno: hlavní okno jde používat vedle něj, zavře ho i `⌘W` a jen odeslání worklogů počká, až Nastavení zavřeš (místo dialogu odeslání se Nastavení vrátí do popředí). Má pět stránek: **Obecné**, **Oblíbené**, **Pomodoro**, **Pluginy** a **O aplikaci**. Dokud běží aspoň jeden plugin návrhů, je za Oblíbenými šestá, **Pravidla ticketů** (na macOS se jmenuje jen **Pravidla**, delší název se do lišty nevejde). Na Windows a Linuxu je jejich seznam v navigaci vlevo a každé nastavení je karta s ikonou, popisem a ovládacím prvkem vpravo. Na macOS jsou stránky ikonami v liště nahoře, titulek okna je název otevřené stránky, výška okna se řídí stránkou a nastavení jsou řádky ve skupinách, také s popisem pod názvem. Mezi stránkami přepínáš šipkami, když je navigace v fokusu; `Tab` projde všechny prvky stránky a `Esc` okno zavře, jen ne z textového pole, kde by se ztratilo, co právě píšeš. Na otevřené stránce pluginu (Windows a Linux) vrátí `Esc` nejdřív na seznam pluginů a okno zavře až další.

**Obecné** — základní chování aplikace, na všech systémech v pěti skupinách: **Okno**, **Práce**, **Spouštění**, **Vzhled** a **Jazyk a aktualizace**:

- **Při zavření okna** — rozbalovací seznam: **Schovat do oznamovací oblasti** (na macOS **Schovat do menu baru**; aplikace běží dál) nebo **Ukončit aplikaci**. Výchozí je schování, na Linuxu ukončení: řada linuxových desktopů oznamovací oblast neukazuje a schované okno by nebylo jak vrátit.
- **Klik na ikonu** (jen Windows a macOS) — co otevře kliknutí na ikonu v oznamovací oblasti nebo v menu baru: **Rychlý panel** (výchozí, viz [System tray](#system-tray)) nebo **Okno aplikace**. Projeví se hned. Na Windows zůstane panel dostupný z kontextového menu ikony, na macOS otevře klik se stisknutou `⌥` vždy to druhé. Na Linuxu řádek chybí, klik tam okno vždy ukáže nebo schová.
- **Zobrazovat denní cíl** — přepínač, výchozí zapnuto: průběh a splnění cíle v přehledu dne. Vypnutý cíl se v hlavním okně neukazuje, hodnota cíle ale zůstává a Stream Deck i MCP server ji dostávají dál.
- **Denní cíl** — kolik hodin chceš za den odpracovat; výchozí 8. Zadává se od 0,5 do 24 po půlhodinách, s desetinnou čárkou i tečkou (`7,5` i `7.5`); jiné číslo se posune na nejbližší povolené. Týdenní cíl je pětinásobek denního. Cíl ukazuje [přehled dne](#hlavní-okno) v hlavním okně a používá ho ovladač Worked time na [Stream Decku](plugins/stream-deck.md) a MCP server; změna se na připojený Stream Deck dostane hned.
- **Časová osa dne** — dva rozbalovací seznamy s celými hodinami, od kdy do kdy ukazuje osa v [přehledu dne](#hlavní-okno) vždy; výchozí 8:00–18:00. Začátek jde od 0:00 do 23:00, konec od 1:00 do 24:00 a mezi nimi zůstane aspoň hodina: když zvolíš začátek za koncem (nebo konec před začátkem), druhý se posune. Záznamy mimo rozsah osu dál roztáhnou.
- **Spustit po přihlášení** — zaregistruje aplikaci do autostartu (Windows, Linux i macOS).
- **Spustit minimalizovaný** (na macOS **Spustit jen v menu baru**) — okno se při startu neobjeví, aplikace jede rovnou do oznamovací oblasti.
- **Zobrazit okno odkudkoli** — globální zkratka, která ukáže hlavní okno a dá ho do popředí, i když je schované v oznamovací oblasti nebo v menu baru. Ve výchozím stavu je bez kláves („Žádná“); nastavuje a odebírá se stejně jako **Nový záznam odkudkoli** níže.
- **Nový záznam odkudkoli** — [globální zkratka](#hlavní-okno), výchozí `Ctrl+Shift+W` (na macOS `⌃⇧W`). Tlačítkem **Změnit** začne aplikace čekat na klávesy („Stiskni zkratku…“), dokud nestiskneš aspoň dvě modifikační klávesy s písmenem, číslicí nebo F1–F12; `Esc`, **Zrušit** nebo přechod na jinou stránku Nastavení nechá zkratku, jaká byla, a samotný `Backspace` (na macOS `⌫`) ji odebere. Když klávesy používá jiná aplikace, ukáže se červeně „Zkratku používá jiná aplikace, zvol jinou.“ a zůstane předchozí zkratka. Když je má druhá globální zkratka WorkTrackeru, ukáže se „Tyhle klávesy už má jiná zkratka WorkTrackeru, zvol jiné.“ a aplikace čeká dál. Na Linuxu řádek jen ukazuje, co přiřadil desktop; změníš to v jeho nastavení zkratek.
- **Oznámení** — dva přepínače, oba výchozí zapnuté; chyby se zobrazují i při vypnutí. Viz [Notifikace](#notifikace).
  - **Akce mimo okno** — potvrdí akce z menu ikony v oznamovací oblasti, ze Stream Decku nebo od AI asistenta přes MCP.
  - **Automatické změny** — ohlásí, když aplikace sama ukončí práci na začátku schůzky nebo ji Pomodoro spustí či zastaví.
- **Režim aplikace** — **Použít nastavení systému** (výchozí, přepíná se se systémem bez restartu), **Světlý** nebo **Tmavý**. Na macOS se řádek jmenuje **Vzhled** a je to segmentový přepínač **Automaticky / Světlý / Tmavý**.
- **Barva zvýraznění** — **Použít nastavení systému** (barva nastavená v operačním systému) nebo jedna z pevných barev. Na macOS jako řada barevných teček.
- **Jazyk** — **Systém** (výchozí, podle OS), **Čeština** nebo **English**. Změna se projeví okamžitě, bez restartu. Viz [Jazyk](#jazyk).
- **Kontrolovat aktualizace při spuštění** — zapíná/vypíná kontrolu nové verze na GitHubu.

**Oblíbené** — správa oblíbených položek (viz [Oblíbené položky](#oblíbené-položky)):

- Nahoře je věta o tom, k čemu oblíbené jsou.
- **Položky** — seznam oblíbených s hvězdou, nebo s ikonou šablony, a s ticketem vpravo (bez ticketu „—“). Prázdný seznam ukáže „Zatím žádné oblíbené položky.“. Na Windows a Linuxu jsou nad seznamem ikony **Posunout nahoru**, **Posunout dolů** a **Odebrat** a tlačítko **Přidat**; na macOS je pod seznamem lišta s **+** a **−** a poznámkou o přetahování.
- **Pořadí** — řádek přetáhni myší na nové místo; kam dopadne, ukazuje čára. `Esc` během tažení ho zruší a pouhý klik řádek jen vybere. Vybraný řádek posune i `Alt+↑`/`Alt+↓` (na macOS `⌥⌘↑`/`⌥⌘↓`). Stejné pořadí mají oblíbené v hlavním okně, v menu ikony a v rychlém panelu.
- Přidání, odebrání i změna pořadí se uloží hned. Vybraná nebo přidávaná položka se upravuje ve formuláři pod seznamem (**Upravit · Název**, na macOS **Upravit „Název“**, u nové **Nová oblíbená položka**) s poli **Název**, **Ticket**, **Popis** a přepínačem **Zobrazit jako šablonu** — položka pak místo okamžitého spuštění otevře dialog záznamu s předvyplněnými hodnotami. Kód projektu v poli **Ticket** se při psaní mění na velká písmena. Změny ve formuláři uloží **Uložit**, **Zrušit** je zahodí. Bez výběru formulář není vidět.
- Oblíbené může měnit i AI asistent přes [MCP server](plugins/mcp.md), pokud mu to v nastavení pluginu povolíš. Otevřená stránka jeho změnu ukáže hned a rozepsaný formulář nechá, jak je. Když asistent odebere položku, kterou máš rozepsanou, formulář zůstane jako nová položka.

**Pravidla ticketů** — doplňují ticket návrhům, které ho nemají, typicky schůzkám z kalendáře (viz [Pravidla ticketů](#pravidla-ticketů)). Stránka je vidět, jen když běží aspoň jeden plugin návrhů; objeví se a zmizí hned po zapnutí nebo vypnutí pluginu.

- Nahoře je krátké vysvětlení, co pravidlo dělá a které platí, když jich odpovídá víc.
- **Položky** — seznam pravidel: způsob porovnání („obsahuje“ nebo „rovná se“), text a vpravo ticket. Prázdný seznam ukáže „Zatím žádná pravidla.“. Na Windows a Linuxu jsou nad seznamem ikona **Odebrat** a tlačítko **Přidat**; na macOS je pod seznamem lišta s **+** a **−**. Na pořadí nezáleží, proto se řádky nepřesouvají. Pravidlo s porovnáním, které tahle verze nezná (ze souboru nastavení z novější verze), je v seznamu bez označení porovnání, nepoužívá se a jde jen odebrat.
- Vybrané nebo přidávané pravidlo se upravuje ve formuláři pod seznamem (**Upravit · Text**, na macOS **Upravit „Text“**, u nového **Nové pravidlo**) s výběrem **Název návrhu** (**obsahuje** / **rovná se**) a poli **Text** a **Ticket**. **Uložit** je aktivní, jen když je vyplněný text i ticket; mezery kolem textu se oříznou a projekt ticketu se zapíše velkými písmeny. Pravidlo se stejným způsobem porovnání a stejným textem (bez ohledu na velikost písmen) může být jen jedno: uložené pravidlo to dosavadní nahradí. Uložení i odebrání se uloží hned a návrhy se při příštím otevření načtou znovu, už s novými pravidly.
- Pravidla může měnit i AI asistent přes [MCP server](plugins/mcp.md), pokud mu to v nastavení pluginu povolíš. Otevřená stránka jeho změnu ukáže hned a rozepsaný formulář nechá, jak je.

**Pomodoro**:

- Nahoře je věta o tom, co Pomodoro dělá.
- Přepínač **Povolit Pomodoro časovač** zobrazí Pomodoro kartu v hlavním okně. Vypnutím se běžící Pomodoro zastaví; sledovaná práce běží dál.
- **Intervaly** — čtyři číselná pole se šipkami (aktivní jen se zapnutým Pomodorem): **Délka práce**, **Krátká pauza** a **Dlouhá pauza** v minutách (1–999) a **Pomodor před dlouhou pauzou** (1–99). Hodnota se uloží hned při psaní, číslo mimo rozsah se posune na nejbližší povolené. Pod nimi je náhled jednoho cyklu: pruh s fázemi v poměru jejich délek, legenda **Práce / Krátká pauza / Dlouhá pauza** a celková délka („Jeden cyklus 2 h 10 min“); mění se hned s čísly.
- **Při změně fáze** — přepínače **Spustit sledování práce s pracovní fází** (když nic neběží, obnoví naposledy sledovanou práci), **Zastavit sledování při pauze** (pauza se nezapočítá do odpracovaného času) a **Oznámení** (výchozí zapnuto) — ohlásí začátek práce a pauzy. Viz [Notifikace](#notifikace).

**Pluginy**:

- Pluginy jsou seskupené podle druhu: **Odesílání worklogů** (pluginy pro odesílání worklogů), **Návrhy práce** (pluginy návrhů) a **Ovládání a indikace** (ostatní, např. MCP Server, Stream Deck, Luxafor). Plugin, který umí odesílat i navrhovat, je jen v první skupině. Každý má dlaždici s ikonou a barvou, kterou si určí sám; plugin bez nich má šedou dlaždici se skládačkou.
- Na Windows a Linuxu má každý plugin kartu s názvem, popisem a přepínačem **Zapnuto/Vypnuto**. Klik na kartu (mimo přepínač) otevře stránku pluginu; v titulku je pak „Pluginy › Název“ a klik na **Pluginy**, `Esc` nebo `Alt+←` vrátí na seznam s fokusem na kartě, ze které jsi přišel. Volba jiné stránky v navigaci stránku pluginu zavře.
- Na macOS je seznam pluginů vlevo a vpravo vybraný plugin. U zapnutého pluginu svítí v seznamu zelená tečka, u pluginu, který nešel zapnout nebo uložit, výstražný trojúhelník.
- Stránka pluginu ukáže:
  - Dlaždici, název, popis, verzi a autora a přepínač zapnutí.
  - **Konfigurační formulář** — dynamicky generovaný z `PluginConfigurationField` daného pluginu (viz [Typy polí](#typy-polí)). Pole typu `Password` se ukládají do secure storage.
  - **Údaje pro připojení** (u pluginů implementujících `IConnectionDetailsProvider`, např. MCP Server) — hodnoty, které zadáš v připojovaném programu, s tlačítkem pro zkopírování. Tajné hodnoty se nezobrazují, jen kopírují. Po kopírování tlačítko na dvě sekundy ukáže „Zkopírováno“, a když se do schránky zapsat nepodařilo, „Nepodařilo se zkopírovat“.
  - Tlačítko **Otestovat připojení** (u pluginů implementujících `ITestablePlugin`) a tlačítko **Použít**, vedle něj „Neuložené změny“, dokud jsou pole upravená a neuložená; takový plugin má i v seznamu u názvu šedou tečku. Během testu se točí kolečko s tím, co plugin právě dělá (třeba výzva k přihlášení s kódem, který jde označit a zkopírovat), a pak se ukáže **Připojení funguje**, nebo **Připojení selhalo** s důvodem. Výsledek testu patří vybranému pluginu; po přepnutí na jiný zmizí.
- Když plugin nejde zapnout nebo uložit, důvod se vypíše na jeho stránce pod hlavičkou a na Windows a Linuxu i na kartě v seznamu místo popisu.
- Rozpracovaná pole zůstanou, i když přepneš na jiný plugin nebo stránku; zahodí je až zavření okna, a to bez ptaní.
- Pokud nejsou nalezené žádné pluginy, stránka zobrazí zprávu „Nejsou k dispozici žádné pluginy“.

**O aplikaci**:

- Ikona aplikace, název, **verze** a pod ní verze .NET a systému (např. „.NET 10.0.1 · Windows 11 (build 26100)“, na macOS „macOS 26.1 (Apple silicon)“, na Linuxu název distribuce).
- Pod tím copyright se jménem autora, které otevře jeho profil na GitHubu, a **Licence MIT**, která otevře text licence aplikace (na Windows a Linuxu v dialogu, na macOS v listu).
- **Kopírovat** (na macOS **Kopírovat informace o verzi**) vpravo dá do schránky verzi aplikace, .NET a systému na jeden řádek, např. `WorkTracker 1.6.0 · .NET 10.0.1 · Windows 11 (build 26100)`, aby šel vložit do hlášení chyby. Tlačítko pak na dvě sekundy ukáže „Zkopírováno“, nebo „Nepodařilo se zkopírovat“, když schránku drží jiný program.
- **Data** — kde aplikace má svá data:
  - **Datová složka** — nastavení, logy a výchozí databáze. Na Windows `%LOCALAPPDATA%\WorkTracker`, na macOS `~/Library/Application Support/WorkTracker`, na Linuxu `~/.local/share/WorkTracker`.
  - **Databáze** — skutečný soubor databáze (i když ho `Database:Path` v `appsettings.json` přesune jinam) a jeho velikost.
  - **Logy** — složka `logs` v datové složce.
  - **Otevřít** (na macOS ikona složky, „Zobrazit ve Finderu“) ukáže složku ve správci souborů; u databáze otevře její složku a soubor v ní označí (na Linuxu otevře jen složku). Databázi samotnou nespouští. Dlouhá cesta se zkrátí uprostřed, celá je v tooltipu.
- **Odkazy** — celý řádek otevře stránku v prohlížeči:
  - **Uživatelská příručka** — tenhle dokument na GitHubu.
  - **Co je nového** — poznámky k vydání téhle verze na GitHubu. U buildu z vývoje stránka neexistuje.
  - **Nahlásit chybu** — nový issue na GitHubu s předvyplněným řádkem z **Kopírovat**: jen verze a systém, nic o tobě ani o tvých datech.
  - **Zdrojový kód** — repozitář na GitHubu.
- **Licence komponent třetích stran** — knihovny, písma a ikony, které aplikace a její pluginy obsahují, s verzí a licencí. Na Windows a Linuxu se otevřou v dialogu nad Nastavením, na macOS v listu. Rozkliknutá položka ukáže odkaz na projekt, balíčky, ze kterých se skládá, a celý text licence. `Esc` zavře jen seznam, Nastavení zůstanou otevřená.

Okno nemá tlačítka Uložit a Zrušit: každá změna se uloží a projeví hned, jak ji uděláš, a okno pak stačí zavřít. Výjimkou jsou pole konfigurace pluginu, ta se uloží až tlačítkem **Použít** na jeho kartě (viz [Konfigurace pluginů](#konfigurace-pluginů)). Když se změnu uložit nepodaří, okno dole vypíše proč.

### Dialog vytvoření a úpravy záznamu

Stejný dialog se používá pro **vytvoření nového záznamu** (tlačítko **+ Nový záznam**, `Ctrl+Shift+W`) i pro **editaci existujícího** (ikona ✎ v akcích, dvojklik na řádek, `Enter` na vybraném řádku). Titulek říká, o který případ jde.

Dialog není samostatné okno: otevře se **uvnitř hlavního okna** nad ztmaveným obsahem, na Windows a Linuxu uprostřed, na macOS u horního okraje. Dokud je otevřený, zbytek okna nereaguje na myš ani na klávesnici (`Tab` obíhá jen pole dialogu); okno samotné jde dál přesouvat tažením za ztmavenou plochu. Když je hlavní okno schované (globální zkratka, tray menu, Stream Deck), nejdřív se ukáže. Druhý požadavek na dialog, dokud je jeden otevřený, jen přenese okno do popředí. Když je nad hlavním oknem otevřené jiné okno (Nastavení, odeslání worklogů na Windows a Linuxu, dotaz), dialog se neotevře a do popředí přijde to okno. Zavřeš-li aplikaci s otevřeným dialogem, rozpracovaný záznam se neuloží.

**Pole formuláře** (seshora dolů):

- **Ticket** — max 50 znaků. Kód projektu se při psaní mění na velká písmena (`proj-123` → `PROJ-123`).
- **Popis** — víceřádkové pole, max 500 znaků. Přijímá Enter pro nové řádky, automaticky se zalamuje.
- **Začátek** — datum a čas vedle sebe. Datum je na Windows a Linuxu výběr po částech (den / měsíc / rok), na macOS pole s kalendářem; čas se všude píše do textového pole `HH:mm` (stačí i `9:30`).
- **Nastavit čas ukončení** — zaškrtávátko (na macOS přepínač). Když je **vypnuté**, záznam se uloží jako **aktivní** (běžící, bez konce). Když je zapnuté, přibude:
  - **Konec** — stejná dvojice (datum + čas) jako u začátku, a k tomu dopočtené **Trvání** (`1 h 45 min`).
- **Vytvořit pravidlo ticketu…** — tlačítko s ikonou ticketu vpravo vedle pole Ticket, vidět jen když běží aspoň jeden plugin návrhů, a použitelné, když je vyplněný ticket i popis. Otevře **Nastavení → Pravidla ticketů** s formulářem nového pravidla: porovnání **obsahuje**, text z prvního řádku popisu a ticket ze záznamu (viz [Pravidla ticketů](#pravidla-ticketů)). Text je označený, takže ho rovnou zkrátíš na to, co mají schůzky společné; uloží se až tlačítkem **Uložit** v Nastavení. Dialog záznamu zůstává otevřený a nic se v něm neukládá. `Tab` tlačítko přeskakuje, z pole Ticket jde rovnou na Popis.
- **Validační chyba** — červený text pod poli, průběžně při psaní: chybí ticket i popis, nebo konec není po začátku. Dokud tam je, tlačítko **Uložit** nejde stisknout. Na macOS se čas zapisuje jako `9:05` nebo `09:05`, volitelně se sekundami; cokoli jiného, například samotné `12`, se tiše ignoruje (zůstane předchozí hodnota). Překryv s jiným záznamem chyba není: po uložení se nad formulářem otevře dialog **Záznam se překrývá s jinými**. Ukáže časovou osu před uložením a po něm a u každého dotčeného záznamu, jestli se zkrátí, posune, smaže, nebo rozdělí. Když se záznamy do okna nevejdou, posouvají se (kolečkem, šipkami nebo `Page Up` / `Page Down`), osa a tlačítka zůstávají vidět. **Upravit a uložit** úpravy provede (nejdou vrátit zpět), **Zrušit** vrátí do formuláře s vyplněnými hodnotami. Výjimkou je případ, kdy se jen ukončuje aktivní záznam, ten proběhne bez dialogu.

**Tlačítka dole:**

- **Uložit** — uloží záznam a zavře dialog. Totéž udělá `Enter`, kromě víceřádkového pole a otevřeného výběru data nebo času.
- **Zrušit** — zavře dialog bez uložení. Totéž udělá `Esc`.

Validace „alespoň ticket nebo popis“ platí i tady — dialog ji hlídá průběžně („Je vyžadováno ID ticketu nebo popis“) a bez ticketu i popisu nejde uložit.

### Běžící práce a schůzky

Běžící práce končí nejpozději na začátku prvního záznamu, který začal po ní. Takovým záznamem je cokoli s pevným začátkem i koncem, co je v aplikaci zadané, ručně nebo převzaté z návrhů. Návrhy samotné, třeba schůzky v kalendáři, na které nechodíš, se nepočítají. Po schůzce nic neběží, na práci navážeš tlačítkem **Pokračovat**.

- Když aplikace běží, ukončí práci sama v okamžiku začátku schůzky a dá vědět notifikací, například „Práce na DEMO-151 skončila v 10:00, kdy začal záznam Standup“. Vypnout ji jde přepínačem **Automatické změny** v **Nastavení → Obecné → Oznámení**.
- Když aplikace neběžela, ukončí práci stejně při dalším spuštění, nejvýš den zpětně. Starší přetečení vyřeší zastavení nebo start nové práce, i z CLI, MCP nebo Stream Decku: práce skončí na začátku schůzky, ne teď.
- Záznam, který přidáš na později, běžící práci nezmění: ta běží dál a skončí, až záznam začne. Do té doby jde běžící práci upravit i posunout jí začátek. Záznam, jehož začátek už nastal, ukončí běžící práci hned na svém začátku.
- Záznam bez konce nejde začít v minulosti před jiným záznamem, který už začal. Zadej místo něj blok s koncem.

### Dialog odeslání záznamů

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/submit-dialog-dark.png">
  <img alt="Dialog odeslání záznamů na macOS, v angličtině" src="images/submit-dialog.png">
</picture>

Otevře se po stisku **Odeslat worklogy** (v levém panelu dole). Na Windows a Linuxu je to samostatné okno nad hlavním (s týdnem vyšší, nikdy vyšší než obrazovka; velikost jde měnit, tabulka se posouvá uvnitř), na macOS list, který vyjede z horního okraje hlavního okna. Hlavní okno se v obou případech nejdřív ukáže, i když bylo schované v trayi nebo v menu baru. Na macOS je pod nadpisem poznámka, co se s úpravami stane (jdou jen do cílového systému).

**Volby nad tabulkou** (na jednom řádku):

- **Datum** — tlačítko s vybraným dnem (výchozí: den vybraný v hlavním okně), v týdenním režimu s rozsahem týdne (`7.–13. 12. 2026`, na macOS `Týden 7.–13. 12.`). Kliknutí rozbalí kalendář; den potvrdíš kliknutím nebo šipkami a `Enter`, `Esc` nechá den, jaký byl.
- **Celý týden** — zaškrtávátko (na macOS přepínač) mezi denním a týdenním režimem. V týdenním režimu jsou záznamy seskupené podle dnů; nadpis dne ukazuje vpravo, kolik času je v něm vybráno. Den bez záznamů v seznamu není.
- **Mód** (Časový / Agregovaný; na Windows radio buttony, na macOS segmentový přepínač) — viz níže. Mód, který vybraný plugin nepodporuje, je zašedlý. Volba se pamatuje zvlášť pro každý plugin: dialog se otevře na pluginu, kam jsi odesílal naposledy, v módu, který jsi u něj naposledy měl, a přepnutí pluginu rovnou přehodí i mód na ten jeho.
- **Odeslat do** — plugin, kam se záznamy odešlou (např. „Tempo Timesheets“). Jsou v něm vždycky všechny dostupné pluginy, nezávisle na zvoleném módu — plugin je hlavní volba a mód se mu přizpůsobí.

#### Časový vs. Agregovaný mód

- **Časový** (default) — každý WorkEntry jde do providera jako samostatný worklog s přesným začátkem a koncem. Takto aplikace odesílala odjakživa.
- **Agregovaný** — záznamy se **per den** seskupí podle kombinace (Ticket + Popis) a odešlou se jako jeden worklog se součtem trvání. Používej, když nechceš, aby byly v Tempu/Jiře vidět jednotlivé pauzy a přestávky v rámci stejné úlohy.
  - V tomto módu Tempo payload **vynechá `startTime`** úplně (posílá jen `startDate` + `timeSpentSeconds`).
  - Aktuálně podporuje jen **Tempo Timesheets**. GoranG3 umí jen časový mód: když ho vybereš, přepínač Agregovaný zešedne.

**Tabulka záznamů k odeslání** je editovatelná — hodnoty můžeš upravit předtím, než je předáš pluginu. Buňka je text; kliknutím nebo `Tab` se z ní stane pole. `Enter` úpravu potvrdí a `Esc` ji zahodí, obojí vrátí fokus na zaškrtávátko řádku. Úprava se do řádku zapíše i tím, že pole opustíš. Každý řádek obsahuje:

- **Zaškrtávátko** na začátku — odznačením záznam vyloučíš z odeslání (`Mezerník` na zaškrtávátku ho přepne). Text nevybraného řádku je světlejší. Ikona v hlavičce sloupce reaguje na dvě gesta: **jednoklik invertuje výběr** (označené → neoznačené a naopak), **dvojklik označí všechny**.
- **Ticket** (v barvě projektu jako na časové ose hlavního okna; projekty se tu řadí podle času v náhledu, ten s nejvíc časem má barvu zvýraznění) a **Popis**. Řádek bez ticketu má místo něj pomlčku.
- V **Časovém** módu: **Začátek**, **Konec** (`9:05`) a **Trvání** (jen pro čtení, přepočítává se z časů, `1 h 45 min`).
- V **Agregovaném** módu: sloupce Začátek/Konec zmizí (nejsou u skupinového záznamu smysluplné), sloupec **Záznamů** ukazuje, kolik záznamů se do řádku sečetlo (`3×`), a **Trvání** jde upravit — akceptuje `1 h 30 min`, `H:MM`, `Xh Ym`, `Xh`, `Ym` nebo prosté číslo v minutách.
- Když vybraný plugin vyžaduje ticket (Tempo), řádek bez ticketu není zaškrtnutý a zaškrtnout nejde; hromadné označení i invertování ho přeskočí. Na Windows a Linuxu má místo ticketu prázdné pole s červeným rámečkem „Doplň ticket“ a nad tabulkou žlutý pruh s počtem takových řádků („2 záznamy nemají ticket. Tempo Timesheets je nepřijme…“); na macOS je v buňce oranžové „⚠ Bez ticketu“ a počet je ve stavovém řádku. Jakmile ticket doplníš, řádek dostane zpět zaškrtnutí, které měl předtím: řádek, který jsi sám/sama odškrtl/a, zůstane odškrtnutý. Totéž platí v agregovaném módu i pro všechny dny týdne. Stejně se zaškrtnutí vrátí po přepnutí na plugin, který ticket nevyžaduje (Goran G3).
- Řádek, který plugin při odeslání odmítl, má u ticketu výstražnou ikonu a ticket v barvě varování; tooltip ukazuje důvod.

> **Změny v dialogu se do databáze nepropisují.** Upravené hodnoty putují jen do pluginu při odeslání — původní záznamy v hlavním seznamu zůstanou beze změn. Tlačítkem **Obnovit** (na macOS **Obnovit původní**) kdykoli vrátíš všechny úpravy zpátky na původní hodnoty z DB. Pokud chceš změnit záznam trvale, uprav ho v hlavním okně (ikona ✎ v akcích nebo dvojklikem na řádek).

Během načítání je místo řádků progress bar s textem „Načítání náhledu...“. Den nebo týden bez ukončených záznamů ukáže „Na tento den nejsou žádné záznamy“ (resp. „V tomto týdnu…“) a odeslat nejde. Když se náhled načíst nepodaří, je místo řádků červeně „Chyba při načítání náhledu“ s důvodem.

**Spodní lišta:**

- Vlevo **Obnovit** a stavový řádek: kolik řádků je vybráno („5 ze 7 vybráno“, na macOS s počtem řádků bez ticketu „· 2 bez ticketu“), po odeslání výsledek posledního submitu. Výsledek s chybami má až dva řádky a místo součtu.
- **Celkem** — součet vybraných záznamů (`5 h 45 min`).
- **Zavřít** — zavře dialog bez odeslání. Totéž udělá `Esc`, i když nic nemá fokus; v upravované buňce a v rozbaleném kalendáři ale `Esc` jen zruší úpravu nebo kalendář. Během odesílání dialog nezavře nic, ani `Esc`, ani zavírací tlačítko okna nebo `Alt+F4`. `Enter` dialog neodešle.
- **Odeslat 5 záznamů** (v agregovaném módu **Odeslat 8 worklogů**; primární tlačítko s ikonou cloud upload) — odešle všechny zaškrtnuté řádky. Během odesílání ukazuje „Odesílání...“ a zbytek dialogu nejde měnit. Když se odešle všechno, tlačítko zůstane neaktivní, aby se totéž neodeslalo dvakrát; znovu se zapne, jakmile změníš datum, režim, plugin, výběr nebo některou hodnotu. Když část záznamů selže, změní se na **Odeslat vše znovu**: pošle i záznamy, které už se odeslaly, takže v cílovém systému můžou vzniknout duplicity. Výrazné je v tu chvíli **Odeslat jen neúspěšné** úplně vpravo, které pošle jen neúspěšné položky, které jsou pořád zaškrtnuté. Po změně dne, přepnutí týdne, změně módu nebo Obnovení se tlačítka vrátí do původní podoby.

---

## Konfigurace pluginů

Pluginy se konfigurují v GUI přes **Nastavení → Pluginy**. Každý plugin vystavuje seznam polí (`PluginConfigurationField`), pro která aplikace vygeneruje formulář.

### Typy polí

Popis pole od pluginu, pokud nějaký má, je šedým písmem pod polem (macOS) nebo pod jeho názvem vlevo (Windows a Linux). Vzhled a kontrola pole se řídí jeho typem:

| Typ | Jak vypadá a co se kontroluje | Příklad |
|-----|-------------------------------|---------|
| `Text` | obyčejný textbox | project code |
| `Password` | maskovaný textbox s tlačítkem pro zobrazení; ukládá se do secure storage. Uložená hodnota se v poli ukazuje jen jako tečky a zobrazit ani zkopírovat nejde; tlačítko zobrazí jen hodnotu, kterou do pole právě napíšeš. Co napíšeš, uloženou hodnotu nahradí; když napsané zase celé smažeš, pole se po **Použít** vymaže | API token |
| `Url` | textbox; musí to být celá `http`/`https` adresa | `https://api.eu.tempo.io/4` |
| `Number` | užší textbox; musí to být číslo | `MaxResults` |
| `Email` | textbox; musí to být e‑mailová adresa | Jira login email |
| `MultilineText` | víceřádkový textbox, Enter vloží nový řádek | JQL filtr |
| `Checkbox` | přepínač, ukládá se jako `true`/`false` | `IncludeAllDayEvents` |

Kontroluje se jen vyplněná hodnota (a u povinných polí, že vyplněná je); plugin může přidat vlastní pravidla, třeba regex. Zapnutí a vypnutí pluginu se projeví hned. Zapnutí uloží i konfiguraci, jak je zrovna ve formuláři, protože s ní plugin startuje; vypnutí uloží jen vypnutí a upravená pole čekají dál. Upravená pole se uloží tlačítkem **Použít**; dokud to neuděláš, stránka pluginu hlásí „Neuložené změny“ a zavřením okna o ně přijdeš. Když je u povoleného pluginu něco špatně, nastavení se neuloží a stránka vypíše, které pole a proč; přepínač zapnutí se v tom případě vrátí zpět a vyplněná pole zůstanou. **Otestovat připojení** v tom případě skončí jako **Připojení selhalo** s týmiž chybami místo testu.

### Secure storage

Pole typu `Password` se **nikdy** neukládají v plaintextu v `settings.json`. Místo toho:

1. Plaintext zadáš do formuláře.
2. `CredentialStoreSecureStorage` zavolá `Protect(hodnota, pluginId, fieldKey)`.
3. Skutečná hodnota se uloží do OS credential storu s targetem `worktracker://{pluginId}/{fieldKey}`.
4. V `settings.json` zůstane jen placeholder `CS:{pluginId}:{fieldKey}`.

Při čtení se placeholder transparentně nahradí skutečnou hodnotou. Nový token přepíše ten starý; když pole v nastavení vymažeš, záznam z credential storu se odstraní přes `Remove(pluginId, fieldKey)`.

| OS | Kde najdeš uložené tokeny |
|----|--------------------------|
| Windows | Credential Manager → Windows Credentials → hledej „worktracker“ (název položky obsahuje `worktracker://…`) |
| macOS | Keychain Access → přihlašovací klíčenka → hledej „worktracker“ |
| Linux | Seahorse (Hesla a klíče) → hledej „worktracker“ |

### OAuth pluginy (MSAL)

Pluginy, které autentizují uživatele přes Microsoft Entra ID (**Office 365 Calendar**, **Goran G3**), se přihlašují v prohlížeči (authorization code flow s PKCE):

1. V **Nastavení → Pluginy** otevřeš plugin a klikneš na **Otestovat připojení**.
2. Plugin zavolá `AcquireTokenInteractiveAsync`, který spustí interaktivní přihlášení.
3. Místo výsledku testu se objeví anglická výzva `⏳ Complete the sign-in in your browser…` (jde označit a zkopírovat) — aplikace otevře přihlašovací stránku Microsoftu ve výchozím prohlížeči. Po přihlášení prohlížeč ukáže „Sign-in complete“ a okno můžeš zavřít.
4. MSAL uloží token do šifrované cache — na Windows do `keys/` (DPAPI), na macOS do Keychain a na Linuxu do keyringu (soubor v `keys/` jen jako nešifrovaný fallback).
5. Plugin má token k dispozici, při vypršení se obnoví tiše (`AcquireTokenSilentAsync`).

Detaily pro jednotlivé pluginy viz [plugins/](plugins/).

---

## Work Suggestions

Pluginy implementující `IWorkSuggestionPlugin` mohou aplikaci dodat návrhy úkolů, na kterých bys mohl/a pracovat. V dodávané distribuci to jsou:

- **Jira Suggestions** — issues přiřazené tobě, filtrované přes JQL
- **Office 365 Calendar** — události z kalendáře pro daný den

### Panel návrhů

Otevřeš ho kliknutím na ikonu **žárovky** v toolbaru hlavního okna. Panel se rozbalí přímo pod tlačítkem, na macOS jako popover se šipkou mířící na tlačítko, na Windows a Linuxu jako flyout bez šipky. Dokud je otevřený, tlačítko vypadá stisknuté. Zavře ho `Esc`, klik mimo panel, výběr návrhu nebo dialog, který se mezitím otevře (třeba nový záznam z globální zkratky); dokud je nějaký dialog otevřený, panel se neotevře. Nevejde-li se na nízké okno celý, zůstane pod tlačítkem a seznam se zkrátí. Panel zdědí **aktuálně vybrané datum** z navigace v hlavním okně — pokud tedy v hlavním seznamu listuješ v minulém týdnu, nabídne návrhy pro ten samý den, ne pro dnešek. Chceš‑li jiné datum, zavři panel, přepni datum v hlavním okně a otevři ho znovu. Návrhy načtené pro stejný den v posledních 5 minutách se při otevření vezmou z mezipaměti, starší se načtou znovu; čerstvé hned načte **Obnovit**.

Panel má shora dolů:

- **Záhlaví** — titulek **Návrhy**, krátké datum vybraného dne a vpravo tlačítko **Obnovit** (znovu načte návrhy ze všech pluginů; jinak si je aplikace pamatuje 5 minut, a když některý plugin selhal, načte je při dalším otevření znovu). Během načítání se místo ikony točí kolečko a tlačítko nereaguje.
- **Záložky zdrojů** — každý aktivní `IWorkSuggestionPlugin` má jednu záložku s ikonou pluginu (fallback žárovka), názvem a počtem návrhů. Na macOS je to segmentový přepínač, na Windows a Linuxu záložky: otevřená má výrazný text a pod ikonou s názvem akcentovou linku, ostatní jsou tlumené. Záložky se vejdou do šířky panelu; dlouhý název se zkrátí výpustkou (celý je v tooltipu), počet zůstane vidět. Se zapnutým jediným pluginem se záložky neukazují. Zdroj, který vybereš, si aplikace pamatuje — ukládá se do `settings.json` jako `LastExpandedSuggestionPluginId` (název zůstal z dřívější podoby panelu), takže panel se příště otevře na stejném zdroji, i po restartu. Když plugin zrovna neběží, otevře se první zdroj v pořadí, a zapamatovaný zůstane na příště.
- **Vyhledávací pole** — zobrazuje se **pouze** u pluginů s `SupportsSearch = true` (typicky Jira). Při psaní zavolá po 300 ms `SearchAsync(query)` toho konkrétního pluginu. Hledá se od 3 znaků, prázdné pole vrátí výchozí seznam. Od prvního úhozu do příchodu výsledků se v poli točí kolečko a `Enter` nic nevybere, křížek pole vymaže. Počet v záložce zůstává počtem návrhů zdroje, ne výsledků hledání.
- **Seznam návrhů** — od deseti řádků se posouvá, do té doby se výška panelu řídí obsahem. Každý řádek má:
  - **Badge vlevo**:
    - Pro kalendářové události — **čas** ve formátu `HH:mm–HH:mm`, bez konce jen `HH:mm` (tabulkové číslice, tlumeně).
    - Pro Jira issues — **ticket key** (monospace, v barvě svého projektu z přehledu dne jako v tabulce záznamů; ticket projektu, na kterém ten den nic není, je bez barvy).
  - **Title** návrhu (s ellipsis, když je delší než šířka panelu).
  - Dnešní události, které už skončily, jsou ztlumené, dokud nejsou vybrané.
- **Nápověda** dole: klik nebo Enter otevře nový záznam s předvyplněnými údaji. Ukazuje se, jen když je co vybrat.

Místo seznamu se může ukázat:

- **„Načítání návrhů…“** — při prvním načtení, dokud není co ukázat. Obnovení nechá dosavadní návrhy na místě a točí se jen kolečko v záhlaví.
- **„Návrhy se nepodařilo načíst“** s tlačítkem **Zkusit znovu**, když načtení selže celé (podrobnosti jsou v logu), a **„Žádné návrhy“**, když žádný plugin nic nevrátil.
- **Chybová hláška** s tlačítkem **Zkusit znovu**, pokud plugin vrátil `PluginResult.Failure` (např. 401, síť nedostupná, neplatná konfigurace). Vyhledávací pole se u něj schová.
- **„Žádné návrhy“** — plugin nevrátil žádné položky.
- **„Nic nenalezeno“** — hledání nic nenašlo. Selhání hledání skončí stejně.

**Klávesnice:** po otevření i po přepnutí zdroje je kurzor ve vyhledávacím poli, pokud ho zdroj má, jinak v seznamu. Psaní mimo pole (třeba po kliknutí do seznamu) jde do pole. `↑` / `↓` posouvá výběr (i z vyhledávacího pole) a na konci seznamu se zastaví, nepřeskočí na druhý konec. `←` / `→` přepíná zdroj, ve vyhledávacím poli jen když je prázdné (s textem posouvá kurzor). `Enter` vybere označený návrh (na tlačítku ho stiskne), `Esc` panel zavře. Najetí myší výběr přesune na řádek pod ní.

**Kliknutí na položku** nebo `Enter` panel zavře a otevře dialog [vytvoření záznamu](#dialog-vytvoření-a-úpravy-záznamu) s předvyplněnými poli z `WorkSuggestion`:

- `TicketId` → pole Ticket. Návrh bez ticketu dostane ten, který mu přiřadí [pravidla ticketů](#pravidla-ticketů); v dialogu ho můžeš přepsat.
- `Title` → pole Popis (`Description` návrhu se nepoužije)
- `StartTime` / `EndTime` (pokud jsou, typicky u kalendářových eventů) → pole Začátek a Konec

`WorkSuggestion` dále nese metadata: `Source` (název pluginu), `SourceId` (unikátní v rámci pluginu), `SourceUrl` (odkaz zpět — např. na Jira issue v browseru).

### Pravidla ticketů

Schůzka z kalendáře nemá ticket, ale odeslání do systému, který ho vyžaduje (např. Tempo), ho potřebuje. Opakované schůzky proto můžou ticket dostat samy: v **Nastavení → Pravidla ticketů** zadáš, že návrh, jehož název něco obsahuje nebo se něčemu rovná, patří na daný ticket.

- Pravidla se týkají jen návrhů bez ticketu. Návrh, který ticket má (Jira issue), si ho nechá.
- Porovnává se název návrhu bez ohledu na velikost písmen a na mezery na začátku a konci.
- Když návrhu odpovídá víc pravidel, platí nejkonkrétnější: **rovná se** před **obsahuje**, pak delší text před kratším. „Standup KLOW“ tak vyhraje nad „Standup“, ať jsou v seznamu v jakémkoli pořadí.
- Když stejně konkrétní pravidla vedou na různé tickety, nedoplní se žádný. Chybějící ticket je vidět, špatný by prošel bez povšimnutí.
- Ticket se doplní do návrhu, ne do hotových záznamů: uvidíš ho předvyplněný v dialogu nového záznamu a dostane ho i klient přes MCP (`get_suggestions`). Stream Deck vkládá schůzku stiskem tlačítka bez dialogu, takže tam se ticket z pravidla uloží rovnou. Záznamy, které už existují, pravidla nemění.
- Pravidlo jde založit i z dialogu záznamu: když schůzce ticket doplníš ručně, tlačítko **Vytvořit pravidlo ticketu…** vedle pole Ticket otevře Nastavení s předvyplněným pravidlem, viz [Dialog vytvoření a úpravy záznamu](#dialog-vytvoření-a-úpravy-záznamu).
- Pravidla si přes [MCP server](plugins/mcp.md) přečte i AI asistent, a když mu to v nastavení pluginu povolíš, může je přidávat, měnit a odebírat.

---

## Odesílání worklogů

### Z GUI

1. V levém panelu hlavního okna klikni na **Odeslat worklogy**.
2. Otevře se dialog s editovatelným seznamem záznamů pro zvolený den — viz [Dialog odeslání záznamů](#dialog-odeslání-záznamů).
3. Volitelně přepni na týdenní režim (**Celý týden**), vyber **mód odesílání** (Časový / Agregovaný — viz [Časový vs. Agregovaný mód](#časový-vs-agregovaný-mód)), uprav záznamy, odznač ty, které odesílat nechceš, a vyber provider.
4. Stiskni **Odeslat N záznamů** (v agregovaném módu **Odeslat N worklogů**).
5. Aplikace zavolá `IWorklogSubmissionService.SubmitCustomWorklogsAsync(worklogs, providerId, mode)` s upravenými hodnotami z dialogu a zvoleným módem.

Interně pipeline:

- Do náhledu se dostanou jen ukončené záznamy (s `EndTime`). Odešle se všechno zaškrtnuté, co projde `IWorklogValidator` a má pole, která plugin vyžaduje (`RequiredFields`; stejná kontrola jako u `send` v CLI). Řádek, který neprojde, se označí jako chybný s důvodem. Ostatní chyby hlásí až plugin.
- V **Agregovaném** módu náhled už přijde seskupený per den podle `(TicketId, Description)` se součtem v `DurationMinutes`.
- Záznamy se mapují přes `WorklogMapper` na `PluginWorklogEntry`.
- Service ověří, že zvolený plugin daný mód inzeruje (`SupportedModes.HasFlag(mode)`), jinak vrátí `Failure`.
- Plugin provede upload (formát payloadu si může uzpůsobit podle módu) a vrátí `PluginResult<WorklogSubmissionResult>`.
- Výsledek je převeden na `SubmissionResult` (application‑layer DTO) s počtem úspěšných/neúspěšných záznamů a seznamem chyb.

### Opakování selhání

Po úspěšném odeslání dialog zůstane otevřený a výsledek ukáže ve stavovém řádku, takže můžeš rovnou pokračovat dalším dnem.

Pokud některé záznamy selžou (typicky kvůli síti nebo dočasnému 5xx), v dialogu se zobrazí tlačítko **Odeslat jen neúspěšné**. Po jeho stisku aplikace znovu odešle jen záznamy, které předtím selhaly a jsou pořád zaškrtnuté. Navíc některé pluginy mohou mít **vlastní interní retry logiku** na úrovni jednoho odeslání — například `tempo.worklog` automaticky opakuje odeslání při 429 a 503 s exponenciálním backoffem (až 2 opakování, tedy 3 pokusy celkem). Při 408, 500, 502 a 504 záznam na serveru už může existovat, takže než ho odešleš znovu, zkontroluj to v Tempu. Chování je plně plugin‑specifické a není garantované u všech dodávaných pluginů (např. `gorang3.worklog` automatický retry nedělá kvůli chybějící server‑side idempotenci).

### Z CLI

`WorkTracker.CLI send [week] [datum]` — viz [CLI § send](#send).

---

## Pomodoro

Volitelný Pomodoro timer. Nastavení v **Nastavení → Pomodoro**:

| Parametr | Výchozí |
|----------|---------|
| Povolit Pomodoro časovač | vypnuto (bez něj se Pomodoro karta v hlavním okně vůbec nezobrazí) |
| Délka práce | 25 min |
| Krátká pauza | 5 min |
| Dlouhá pauza | 15 min |
| Pomodor před dlouhou pauzou | 4 |
| Spustit sledování práce s pracovní fází | vypnuto |
| Zastavit sledování při pauze | vypnuto |
| Oznámení | zapnuto |

### Průběh

1. Stiskni **Spustit Pomodoro** v Pomodoro kartě v levém panelu (zobrazí se po zapnutí v Nastavení → Pomodoro).
2. `IPomodoroService` začne odpočítávat. Aktuální fáze (`Work`, `ShortBreak`, `LongBreak`) je k dispozici přes `PomodoroSnapshot`.
3. Při přechodu do další fáze:
   - Jedno oznámení „Pomodoro dokončeno! Čas na pauzu.“, „Pomodoro dokončeno! Čas na dlouhou pauzu.“ nebo „Pauza skončila! Čas na práci.“. Když Pomodoro zároveň spustí nebo zastaví sledování, připojí to ke stejnému oznámení („… Práce zastavena: DEMO-151“). Viz [Notifikace](#notifikace).
   - Pokud je enabled Luxafor plugin, LED změní barvu dle fáze.
   - Pokud je aktivní `AutoStopWorkTracking`, tracking se na začátku pauzy zastaví. `AutoStartWorkTracking` pak na začátku pracovní fáze obnoví naposledy zapamatovaný ticket a popis (zapamatují se i při spuštění Pomodora) — a jen pokud zrovna nic jiného neběží.
4. Po uplynutí `PomodorosBeforeLongBreak` cyklů začne dlouhá pauza.

Events `PhaseChanged`, `Tick`, `PomodoroCompleted` jsou dostupné pro ViewModely, takže UI se aktualizuje bez pollingu.

Luxafor integrace je dokumentovaná v [plugins/luxafor.md](plugins/luxafor.md).

---

## Oblíbené položky

Často opakované úkoly (daily standup, code review, lunch…) si můžeš uložit jako **Favorite**:

1. Otevři **Nastavení → Oblíbené** a klikni na **Přidat**.
2. Zadej název (povinný), volitelně ticket a popis a potvrď formulář.
3. Potvrzením formuláře se favorite uloží a objeví se v levém panelu hlavního okna, v system tray menu na Windows a Linuxu (i když je okno zavřené), ve flyoutu z oznamovací oblasti na Windows a v panelu z menu baru na macOS.

`FavoriteWorkItem` je uložený v `settings.json` (bez tokenů, jen metadata) a persistuje se napříč restarty.

Oblíbené si přes [MCP server](plugins/mcp.md) přečte i AI asistent, a když mu to v nastavení pluginu povolíš, může je přidávat, měnit, řadit a odebírat.

---

## System tray a notifikace

### System tray

WorkTracker je navržený jako **rezidentní aplikace v system tray** (oznamovací oblasti). Po spuštění přidá ikonu do trayové lišty a žije tam po celou dobu, dokud aplikaci explicitně neukončíš. Zavření hlavního okna aplikaci na Windows a macOS standardně neukončí — jen ji schová do tray; na Linuxu ji ve výchozím nastavení ukončí (nastavitelné v **Nastavení → Obecné → Při zavření okna**). Běží vždy jen jedna instance: když aplikaci spustíš znovu, třeba zástupcem, nová instance se ukončí a běžící ukáže své okno.

Díky tomu je WorkTracker vždy „po ruce“: stav běžícího záznamu vidíš v ikoně, novou práci nebo favorite spustíš jedním klikem, a hlavní okno otvíráš jen když potřebuješ detailní přehled.

**Vzhled tray ikony:**

- Ikona má **dvě varianty**: samotné stopky, když nic neběží, a stopky se zelenou tečkou vpravo dole, když se pracuje, tedy když běží záznam nebo právě probíhá záznam s pevným časem od–do, třeba schůzka. Na macOS je ikona jednobarevná jako ostatní ikony v liště, zelená je na ní jen tečka běžící práce; při probíhající práci je vedle ní uběhlý čas v hodinách a minutách (`0:42`).
- **Tooltip** (bublina po najetí myší) odpovídá stavu: název aplikace, když nic neběží; ticket (bez ticketu popis) a dosavadní čas běžící práce, třeba „WorkTracker · DEMO-151 · 1:25“; u schůzky, do kdy probíhá.

**Kliknutí levým tlačítkem na Windows** otevře **flyout** (v nastavení **Rychlý panel**), pokud v **Nastavení → Obecné → Klik na ikonu** nezvolíš **Okno aplikace**; pak klik hlavní okno ukáže, nebo schová, když je vidět, a flyout otevře položka **Otevřít rychlý panel** v kontextovém menu. Flyout je panel nad pravým koncem hlavního panelu (u hlavního panelu nahoře nebo na boku u jeho konce s ikonami) na obrazovce, kde je myš. **Na macOS** otevře stejný panel klik na ikonu v menu baru (levým i pravým tlačítkem), a to přímo pod ikonou; se zvoleným **Okno aplikace** klik místo toho hlavní okno ukáže, nebo ho schová, když je zrovna v popředí. Klik se stisknutou `⌥` udělá vždy to druhé. Panel zavře druhý klik na ikonu, `Esc` nebo klik kamkoli mimo něj. Shora dolů obsahuje:

1. **Kartu běžící práce** — „Běží od“, ubíhající čas, ticket s popisem a červené tlačítko **Zastavit**. Pod nimi je dnešní den: „Dnes 7 h 42 min“, vpravo kolik zbývá do denního cíle („zbývá 18 min“, po jeho splnění „+25 min přesčas“) a úzký pruh s dnešní prací na ose jako v hlavním okně, vždy za dnešek bez ohledu na den zvolený v hlavním okně. Hotová práce je v barvě zvýraznění, běžící zeleně, krátká svislá značka ukazuje, kdy byl nebo bude cíl splněn. Když nic neběží, karta ukáže „Nic neběží“, kolik jsi dnes celkem odpracoval/a, kolik zbývá do cíle („Dnes celkem · zbývá 18 min“) a pod tím tentýž pruh. Bez dnešní práce pruh chybí. Bez zapnutého denního cíle se zbývající čas ani značka neukazují.
2. **Rychlý start** — pole stejné jako *Nová práce* v hlavním okně; práci spustí `Enter`, na Windows i tlačítko ▶ vedle pole. Po otevření flyoutu je kurzor rovnou v něm.
3. **Oblíbené** — hvězda práci rovnou spustí, dokument s tužkou (šablona) otevře dialog nového záznamu v hlavním okně.
4. **Pokračovat** — až tři naposledy dokončené práce za posledních 7 dní, každá s jiným ticketem a popisem a jiná než ta, která právě běží. Klik ji spustí znovu.
5. **Pomodoro** (jen když je zapnuté) — fáze, zbývající čas a počet pomodor; tlačítko fázi přeskočí, nebo Pomodoro spustí.
6. **Spodní lišta** — na Windows **Nový záznam** vlevo, vpravo ikony **Otevřít WorkTracker**, **Odeslat worklogy**, **Nastavení** a **Ukončit WorkTracker**. Na macOS jsou tytéž akce řádky jako v menu: **Nový záznam…** (globální zkratka, výchozí `⌃⇧W`), **Odeslat worklogy…**, **Otevřít WorkTracker** (`⌘O`), **Nastavení…** (`⌘,`) a **Ukončit WorkTracker** (`⌘Q`); zkratky fungují v otevřeném panelu.

Spuštění a zastavení práce, oblíbené s hvězdou, *Pokračovat* a Pomodoro nechají flyout otevřený a ten se hned aktualizuje. Akce, které potřebují hlavní okno (nový záznam, šablona, odeslání, nastavení, otevření), flyout zavřou a hlavní okno ukážou. Sekce, ve kterých nic není, se nezobrazují. Klávesou `Tab` projdeš všechny ovládací prvky.

Na macOS ikona v menu baru žádné menu nemá, všechno je v panelu.

**Kliknutí levým tlačítkem na Linuxu:**

- Když je hlavní okno viditelné → schová ho do tray.
- Když je hlavní okno skryté nebo minimalizované → zobrazí ho v normálním stavu a aktivuje.

Dokud je nad hlavním oknem otevřené Nastavení, odeslání worklogů nebo dotaz, klik na Windows ani na Linuxu nic neschová, jen to okno přenese do popředí. Stejně se zachová zavření hlavního okna, které by ho jinak schovalo do tray.

**Kontextové menu** (pravé tlačítko, na Windows a Linuxu) obsahuje:

1. **Zastavit DEMO-151 · 1:25** (jen když práce běží) — ukončí aktivní záznam, nebo probíhající schůzku teď, třeba když skončila dřív. Text říká ticket a dosavadní čas (bez ticketu „Zastavit práci · 1:25“) a čas se mění i v otevřeném menu. Když nic neběží, položka v menu není.
2. **Nový záznam…** — otevře [dialog vytvoření záznamu](#dialog-vytvoření-a-úpravy-záznamu). Na Windows je u něj vidět globální zkratka, jak je nastavená.
3. **Otevřít rychlý panel** (jen Windows) — otevře flyout, i když levý klik otevírá okno.
4. **Otevřít WorkTracker** — vynutí zobrazení hlavního okna (na Linuxu totéž jako levý klik, když je okno skryté). Na Windows je u něj vidět globální zkratka **Zobrazit okno odkudkoli**, pokud ji máš nastavenou.
5. **Oblíbené položky** (oddělené čarou, jen když nějaké máš) — položky z **Nastavení → Oblíbené**:
   - ⭐ **Hvězda** — přímá akce, klik rovnou spustí tracking se zadaným ticketem a popisem.
   - ✎ **Ikona úpravy a tři tečky za názvem** — **šablona** (přepínač „Zobrazit jako šablonu“ v nastavení). Klik otevře dialog vytvoření záznamu s předvyplněnými hodnotami, abys je mohl/a upravit, než práci spustíš.
   - Do šesti oblíbených jsou všechny přímo v menu. Při více je v menu prvních pět a zbytek v podmenu **Další oblíbené**.
6. **Nastavení…** — otevře [okno Nastavení](#okno-nastavení) (oddělené čarou od předchozích).
7. **Ukončit WorkTracker** — definitivně ukončí aplikaci. Jinak ji ukončí jen zavření okna, pokud máš v **Nastavení → Obecné → Při zavření okna** zvolené **Ukončit aplikaci**.

Na Windows kreslí menu WorkTracker sám ve vzhledu aplikace: jednobarevné ikony v barvě textu, barevné jsou jen hvězda a Zastavit, a při přepnutí světlého a tmavého vzhledu se ikony přebarví. Na Linuxu menu kreslí prostředí ve svém vzhledu, ikony jsou proto středně šedé, aby byly vidět na světlém i tmavém menu.

Oblíbené položky se v menu změní hned po každé změně v Nastavení i po změně od AI asistenta přes MCP.

### Notifikace

Oznámení dávají vědět o tom, co se nestalo přímo před tebou. Po akci v hlavním okně nebo v rychlém panelu žádné nepřijde, změna je vidět rovnou; chybu tam ukáže dialog.

**Kudy oznámení přijde**, vybírá aplikace: když je hlavní okno vidět a aktivní, ukáže se v něm krátké hlášení (toast), které po ~3 sekundách samo zmizí. Jinak přijde systémová notifikace, vidět i se schovaným oknem: v Action Center na Windows, v Notification Center na macOS, přes libnotify / XDG na Linuxu. Nová systémová notifikace o úspěchu nahradí předchozí, takže se při rychlém mačkání nehromadí; chybu žádná další nenahradí.

**Co se oznamuje:**

| Událost | Úspěch | Chyba |
|---|---|---|
| Menu ikony v oznamovací oblasti (Windows a Linux): zastavení práce a oblíbená položka | ano, lze vypnout v **Nastavení → Obecné → Oznámení → Akce mimo okno** | vždy |
| Stream Deck a MCP: spuštění, zastavení a navázání na práci, přidání, úprava, smazání a odeslání záznamů, spuštění a zastavení Pomodora, přes MCP i změna oblíbených položek a pravidel ticketů | ano, lze vypnout tamtéž | vždy, i když se neodešle jen část |
| Stream Deck: posun začátku práce ovladačem | ne, odezva je přímo na zařízení | vždy |
| Stream Deck: přeskočení Pomodoro fáze | oznámí ho přechod fáze | – |
| Ukončení práce na začátku schůzky, viz [Běžící práce a schůzky](#běžící-práce-a-schůzky) | ano, lze vypnout v **Nastavení → Obecné → Oznámení → Automatické změny** | – |
| Pomodoro spustí nebo zastaví sledování práce | ano, lze vypnout tamtéž; je součástí oznámení o fázi | vždy |
| Přechod Pomodoro fáze | ano, lze vypnout v **Nastavení → Pomodoro → Oznámení** | – |
| Plugin, který se nepodařilo spustit, třeba kvůli obsazenému portu | – | vždy |
| Pluginy pro jinou hlavní verzi aplikace, viz [Automatické aktualizace](#automatické-aktualizace) | – | vždy, při každém spuštění |
| Menu ikony: **Nový záznam** a šablony | ne, otevře se dialog | vždy |
| Globální zkratka a dialog nového záznamu ze Stream Decku | ne, otevře se dialog | jen v logu |
| Hlavní okno a rychlý panel (flyout na Windows, panel z menu baru na macOS) | ne, změna je vidět | dialogem |
| Načtení záznamů z databáze | – | toast v hlavním okně |
| Dostupná aktualizace | systémová notifikace, klik otevře stránku release; vypíná ji **Kontrolovat aktualizace při spuštění** | – |

**Implementace:**

- **Avalonia** používá `Avalonia.Labs.Notifications` (`NativeNotificationManager`), který interně mapuje na nativní platformní API každého OS.

---

## Lokalizace a vzhled

### Jazyk

Aktuálně jsou k dispozici:

- **Čeština**
- **Angličtina**

Jazyk se vybírá v **Nastavení → Obecné → Jazyk**. Na výběr jsou tři možnosti:

| Volba | Chování |
|-------|---------|
| **Systém** (výchozí) | Jazyk se určí z aktuální OS culture (`CultureInfo.CurrentUICulture`). Pro neznámé culture se použije angličtina jako fallback. |
| **Čeština** | Vždy česky, bez ohledu na nastavení OS. |
| **English** | Vždy anglicky, bez ohledu na nastavení OS. |

**Změna se projeví okamžitě** — texty v otevřených oknech i v trayovém menu se přepnou hned,
restart není potřeba.

Volba se ukládá do `settings.json` jako `"Language": "system" | "cs" | "en"`. Ruční přepsání na
neznámou hodnotu nevadí — aplikace spadne zpět na systémový jazyk a ostatní nastavení zůstanou
nedotčená.

V CLI je UI pevně v angličtině.

Nový jazyk se přidá `.resx` souborem v `src/WorkTracker.Avalonia/Resources/Localization/` a zápisem jeho kódu do `LanguageCatalog` (`SupportedLanguages` a `DisplayName`). Viz [developer-guide.md](developer-guide.md).

### Vzhled (pouze Avalonia)

Aplikace přebírá vzhled systému, na kterém běží: na Windows Fluent (průsvitné pozadí Mica na Windows 11, nativní rámeček okna), na macOS systémové barvy a písmo s průsvitným postranním panelem. Linux používá stejný vzhled jako Windows s neprůhledným oknem a rámečkem desktopového prostředí.

V **Nastavení → Obecné → Vzhled** se volí:

- **Režim aplikace** — světlý, tmavý, nebo podle systému. Režim se načítá už při startu, takže okno neproblikne v jiné variantě.
- **Barva zvýraznění** — podle systému, nebo jedna z pevných barev (modrá, fialová, růžová, červená, oranžová, zelená, grafitová). Odstín pro tlačítka a text se dopočítává tak, aby zůstal čitelný ve světlé i tmavé variantě.

Dřívější pojmenované motivy (Modern Blue, Dark, Purple…) už nejsou. Nastavení z předchozí verze se převede samo: světlý motiv na světlý režim, tmavý na tmavý a sledování systému zůstane sledováním systému.

---

## Automatické aktualizace

Aplikace při každém spuštění zkontroluje GitHub Releases API, jestli není dostupná novější verze (porovnává se s `AppInfo.Version`; testovací verze jako `1.2.3-beta.1` je starší než `1.2.3`, a sama se jako aktualizace nenabízí). Pokud ji najde:

- Zobrazí systémovou notifikaci **Dostupná aktualizace** („Je dostupná nová verze X (aktuální: Y). Klikněte pro stažení.“). Klik na ni otevře stránku release.
- Automatické stažení/instalace **není** implementovaná — uživatel musí balíček stáhnout a rozbalit (na macOS přetáhnout z `.dmg` do Applications) ručně. Aplikace tento krok úmyslně nedelá, aby neřešila UAC, code signing a rollback.

Kontrolu lze vypnout v **Nastavení → Obecné → Kontrolovat aktualizace při spuštění** (výchozí zapnuto).

**Pluginy aktualizuj společně s aplikací.** Mají vlastní balíčky (`WorkTracker-Plugin-{Name}-{verze}.zip`), takže nová aplikace dál používá ty staré. Stáhni je ze stejného release, ukonči WorkTracker, ve složce s pluginy nahraď podsložku každého pluginu novou a aplikaci spusť:

- **Windows a Linux:** `plugins/` vedle spustitelného souboru. Když novou verzi aplikace rozbalíš do jiné složky, pluginy v ní nebudou.
- **macOS:** `~/Library/Application Support/WorkTracker/plugins/`. Pluginy tam zůstávají i po přetažení nové aplikace do Applications.

Plugin pro jinou hlavní verzi (první číslo, např. 1.x v aplikaci 2.x) aplikace nenačte a v Nastavení není vidět. GUI při každém spuštění oznámí, které pluginy aktualizovat, CLI to vypíše u příkazů `send` a `providers`. Pluginy pojmenuje podle balíčku ke stažení (např. `GoranG3`). Když je naopak plugin novější, řekne si o aktualizaci WorkTrackeru. Nastavení, tokeny i zapnutí takového pluginu zůstanou uložené a po aktualizaci platí dál.

---

## Řešení problémů

### Databáze je zamčená

Symptomy: `SqliteException: database is locked` při startu.

Příčina: Běží jiná instance (například CLI ve druhém terminálu), která drží zámek.

Řešení:
1. Ukonči všechny WorkTracker procesy (i CLI).
2. Spusť znovu. Aplikace používá journal mode `DELETE`, takže soubory `-wal`/`-shm` nevznikají; případný `worktracker.db-journal` po nečistém ukončení **nemaž** — SQLite ho při dalším otevření sám dokončí nebo vrátí.

### Databáze není dostupná (výměnný disk)

Symptomy: při startu GUI se objeví dialog **Databázi se nepodařilo otevřít** s cestou k souboru.

Příčina: `Database:Path` míří na disk/mount point, který v tuto chvíli není připojený (flash disk, síťové úložiště), nebo je adresář jen pro čtení.

Řešení: připoj disk a klikni na **Zkusit znovu** (v CLI spusť příkaz znovu). Pokud disk připojit nejde, uprav `Database:Path` v `appsettings.json`. Rozpoznávají se SQLite kódy 8 (`READONLY`), 10 (`IOERR`) a 14 (`CANTOPEN`) plus I/O chyby a chybějící oprávnění — jiné chyby při startu se hlásí jako neopravitelné a nabídnou jen zavření.

### Plugin se nenačítá

1. Zkontroluj `logs/worktracker-YYYYMMDD.log` — najdeš tam chyby načtení pluginu i úspěšně načtené pluginy (`Loaded plugin: …`). Jednotlivé pokusy o načtení souborů se logují jen na úrovni Debug.
2. Ujisti se, že DLL pluginu je v podsložce `plugins/` vedle spustitelného souboru (na macOS v `~/Library/Application Support/WorkTracker/plugins/`) a jmenuje se `WorkTracker.Plugin.*.dll`.
3. Plugin pro jinou hlavní verzi aplikace se nenačte. GUI to oznámí při spuštění, v logu je `Plugin … was built for version …` — aktualizuj plugin, nebo aplikaci, když je starší než plugin (viz [Automatické aktualizace](#automatické-aktualizace)).

### Ctrl+Shift+W na Linuxu nic nedělá

Zkratku na Linuxu neregistruje aplikace, ale desktop přes portál — podrobnosti a nastavení v [Globální zkratka na Linuxu](#globální-zkratka-na-linuxu). Rychlá diagnostika:

1. Ověř, že desktop portál zkratky vůbec umí:
   ```bash
   busctl --user introspect org.freedesktop.portal.Desktop /org/freedesktop/portal/desktop \
     org.freedesktop.portal.GlobalShortcuts
   ```
   Když objekt neexistuje, chybí backend portálu (`xdg-desktop-portal-kde`, `-gnome`, `-hyprland`, `-wlr`).
2. Podívej se do logu — aplikace zapisuje, jestli se bind povedl, nebo proč ne.
3. Zkontroluj nastavení zkratek v desktopu (na KDE *Systémová nastavení → Klávesové zkratky*, položka WorkTracker). Kombinaci mohlo něco jiného předběhnout; tady se dá přiřadit ručně.
4. Pokud zkratka funguje jen do restartu aplikace, spouštíš ji nejspíš z terminálu — viz [Zkratka se po restartu ztratí](#zkratka-se-po-restartu-ztratí).

### Přihlášení přes MSAL neotevře browser

Aplikace zkusí `Process.Start` s přihlašovací URL, ale na některých linuxových minimalistických WM tato heuristika selže. V tom případě adresu najdeš u tlačítka **Otestovat připojení** — otevři ji ručně v jakémkoli browseru na stejném počítači — prohlížeč se po přihlášení vrací na `http://localhost`.

### Token expiroval, plugin hlásí 401

1. V **Nastavení → Pluginy** otevři plugin a klikni na **Otestovat připojení** — to spustí nové interaktivní přihlášení.
2. Pokud neustále selhává, smaž obsah `keys/` a zkus znovu. Na macOS a Linuxu leží MSAL cache v Keychain / keyringu, takže tam je potřeba odstranit i odpovídající položku WorkTrackeru.

### Nejdou odeslat worklogy — validace selhává

Aktivní (nedokončené) záznamy se do odeslání vůbec nedostanou — musí mít `EndTime`. Stejně tak záznam, který skončil ve stejné minutě, kdy začal: práce zapnutá a hned vypnutá se neodesílá.

V GUI i v CLI (`send`) `IWorklogValidator` neodešle záznamy, které mají konec před začátkem, nulovou nebo zápornou délku nebo jsou delší než 24 h. Stejně tak se neodešle záznam bez ticketu do pluginu, který ticket vyžaduje (Tempo). Takový záznam se vykáže jako neúspěšný i s důvodem a `send` pak skončí s exit kódem `1`; v GUI se řádek označí červeně.

### Kde najdu logy

`%LocalAppData%\WorkTracker\logs\` (Windows), resp. `~/.local/share/WorkTracker/logs/` (Linux), `~/Library/Application Support/WorkTracker/logs/` (macOS).

Serilog píše s úrovní `Information`, fluent Microsoft/System jsou filtrovány na `Warning`. Retence 14 souborů.

Pro hlášení bugu přilož poslední log + verzi aplikace (`WorkTracker.CLI version`).

### Reset všeho

Nejdřív vypni autostart v Nastavení, ten smazání složky nezruší. Ukonči aplikaci, smaž její datovou složku (na Windows `%LocalAppData%\WorkTracker\`), smaž položky z OS credential storu obsahující `worktracker://` a spusť aplikaci znovu. Na macOS a Linuxu zůstane MSAL cache ještě v Keychainu nebo keyringu, tu případně smaž ručně.
