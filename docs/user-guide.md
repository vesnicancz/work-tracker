# Uživatelská příručka

Průvodce ovládáním WorkTrackeru od prvního spuštění až po pokročilé funkce. Pokud hledáš stručný přehled, začni v [README.cs.md](../README.cs.md).

---

## Obsah

1. [Instalace](#instalace)
2. [První spuštění](#první-spuštění)
3. [Desktopová aplikace (GUI)](#desktopová-aplikace-gui)
4. [CLI](#cli)
5. [Konfigurace pluginů](#konfigurace-pluginů)
6. [Návrhy práce](#návrhy-práce)
7. [Pomodoro](#pomodoro)
8. [Oblíbené položky](#oblíbené-položky)
9. [Oznamovací oblast a oznámení](#oznamovací-oblast-a-oznámení)
10. [Lokalizace a vzhled](#lokalizace-a-vzhled)
11. [Automatické aktualizace](#automatické-aktualizace)
12. [Umístění dat](#umístění-dat)
13. [Řešení problémů](#řešení-problémů)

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
4. Pluginy rozbal do `~/Library/Application Support/WorkTracker/plugins/` — do podepsaného bundlu `WorkTracker.app` se nezapisuje. CLI je hledá v `plugins/` vedle svého spustitelného souboru.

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

Nově nainstalovaný plugin je vypnutý, zapneš ho v **Nastavení → Pluginy**. Když se zapnutý plugin nepodaří spustit (např. chybí konfigurace), aplikace to oznámí a podrobnosti zapíše do logu.

Doporučený postup pro nového uživatele:

1. Spusť WorkTracker.
2. Otevři **Nastavení** (tlačítko vlevo dole v postranním panelu).
3. Nakonfiguruj pluginy, které chceš používat — viz [Konfigurace pluginů](#konfigurace-pluginů).
4. Nastav Pomodoro, vzhled (režim aplikace a barvu zvýraznění) a jazyk podle chuti.
5. Vytvoř si první záznam: napiš ho do pole **Nová práce**, nebo stiskni `Ctrl+Shift+W`.

---

## Desktopová aplikace (GUI)

Hlavní okno je rozdělené na **levý postranní panel** s rychlými akcemi a **pravou hlavní plochu** se záznamy zvoleného dne.

### Hlavní okno

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/main-window-dark.png">
  <img alt="Hlavní okno WorkTrackeru na macOS, v angličtině" src="images/main-window.png">
</picture>

**Levý postranní panel:**

- **Karta běžící práce** — od kdy práce běží, uběhlý čas, ticket, popis a tlačítko **Zastavit práci**. U schůzky je vidět i její konec a tlačítko ji ukončí teď. Když nic neběží, karta nabídne poslední dokončenou práci za posledních 7 dní a tlačítko **Pokračovat**, které ji spustí znovu.
- **Nová práce** — napiš `PROJ-123 Na čem pracuješ?` a potvrď Enterem (na Windows a Linuxu i tlačítkem **Spustit práci**). Ticket na začátku textu se rozpozná stejně jako v CLI [`start`](#parsování-start), zbytek je popis; čas se tu nezadává. Práce, která zrovna běží, se na začátku nové zastaví.
- **Pomodoro** (jen když je zapnuté) — viz [Pomodoro](#pomodoro).
- **Oblíbené** (jen když nějaké máš) — viz [Oblíbené položky](#oblíbené-položky).
- **Odeslat worklogy** — viz [Dialog odeslání záznamů](#dialog-odeslání-záznamů).
- **Nastavení** — viz [Okno Nastavení](#okno-nastavení).

**Pravá plocha — Záznamy práce:**

- **Záhlaví** — zvolený den, šipky na předchozí a následující den, **Dnes**, výběr data, **Obnovit**, **Návrhy** (jen se zapnutým pluginem návrhů, viz [Návrhy práce](#návrhy-práce)) a **Nový záznam**.
- **Přehled dne** — celkový čas, součty podle projektu (část ticketu před pomlčkou; záznamy bez ticketu zvlášť) a časová osa se záznamy v barvě projektu. Osa ukazuje 8–18 h (mění se v **Nastavení → Obecné → Časová osa dne**) a rozšíří se, když záznamy začínají dřív nebo končí později. Běžící záznam je zelený, u dneška červená čára značí aktuální čas.
- **Denní cíl** (z **Nastavení → Obecné → Denní cíl**) — vedle celkového času je „z 8 h“ a kolik zbývá; když dnes něco běží, i odhad, kdy cíl splníš („cíl kolem 17:30“). Splněný cíl ukáže, kdy se to stalo, a přesčas. Na ose je splněný nebo odhadovaný cíl svislou čarou a přesčas je oranžový. Počítá se i běžící záznam a záznamy bez ticketu; záznamy dneška, které ještě neproběhly (třeba odpolední schůzka z kalendáře), až v čase, kdy probíhají. Den bez záznamů a budoucí dny cíl neukazují.
- **Seznam záznamů** — ticket, popis, začátek, konec a trvání. Řádek pod myší a vybraný řádek mají akce **Restartovat práci na tomto ticketu** (nový záznam se stejným ticketem a popisem), **Upravit** a **Smazat** (po potvrzení). Dvojklik nebo `Enter` na řádku otevře úpravu.

**Zkratky hlavního okna** jsou pevné, jak je zvykem v aplikacích každého systému. Na Windows a Linuxu je ukazují tooltipy tlačítek („Přidat nový záznam (Ctrl+N)“), na macOS nabídky **Soubor** a **Zobrazení** v menu baru (tam je jde změnit v *Nastavení systému → Klávesnice → Klávesové zkratky → Zkratky aplikací*). Dokud je otevřený dialog, nedělají nic.

| Akce | Windows a Linux | macOS |
|---|---|---|
| Nový záznam | `Ctrl+N` | `⌘N` |
| Zastavit práci | `Ctrl+.` | `⇧⌘.` |
| Návrhy | `Ctrl+L` | `⌘L` |
| Předchozí / následující den | `Alt+←` / `Alt+→` | `⌘[` / `⌘]` |
| Dnes | `Ctrl+T` | `⌘T` |
| Odeslat worklogy | `Ctrl+Shift+S` | `⇧⌘S` |
| Nastavení | `Ctrl+,` | `⌘,` |

### Globální zkratky

Fungují, i když je aplikace na pozadí nebo schovaná v oznamovací oblasti či menu baru. **Nový záznam odkudkoli** má výchozí `Ctrl+Shift+W` (i na macOS Control, ne Command, viz [Globální zkratka na macOS](#globální-zkratka-na-macos)). **Zobrazit okno odkudkoli** ve výchozím stavu klávesy nemá. Obě změníš na Windows a macOS v **Nastavení → Obecné**; na Linuxu je přiřazuje desktop, viz [Globální zkratka na Linuxu](#globální-zkratka-na-linuxu).

### Globální zkratka na macOS

Na macOS globální zkratky nepotřebují žádné oprávnění v Soukromí a zabezpečení.

- Výchozí zkratka je **Control+Shift+W**, ne Command+Shift+W: tu má Finder, Safari i většina ostatních aplikací pro zavření okna a globální zkratka by ji vzala všem.
- Když má stejnou kombinaci zabranou jiná aplikace, WorkTracker běží dál bez zkratky a do logu zapíše varování. Při změně v Nastavení to macOS hlásí jen někdy, proto nová zkratka nemusí fungovat, i když ji Nastavení přijalo.

### Globální zkratka na Linuxu

Na Linuxu zkratku neregistruje aplikace, ale **desktop** přes portál pro globální zkratky. Aplikace o ni jen požádá; co se skutečně nabinduje, rozhoduje desktop a uživatel.

- **Zkratky se objeví v nastavení desktopu** a dají se tam změnit nebo zrušit. Na KDE Plasma je to *Systémová nastavení → Klávesové zkratky*, pod položkou WorkTracker. `Ctrl+Shift+W` pro nový záznam je jen návrh; když ji má něco jiného zabrané, desktop může přiřadit jinou nebo žádnou. **Otevřít WorkTracker** žádné klávesy nenavrhuje, přiřadíš si je tam.
- **GNOME se před zaregistrováním zeptá** potvrzovacím dialogem. Dokud na něj neodpovíš, zkratka nefunguje.
- **Potřebuješ desktop, který portál umí.** KDE Plasma a GNOME 46+ ano; na wlroots kompozitorech je potřeba `xdg-desktop-portal-wlr` nebo `-hyprland`. Jinak aplikace běží dál bez zkratky a důvod zapíše do logu.

#### Zkratka se po restartu ztratí

Desktop si zkratku pamatuje podle toho, jak byla aplikace spuštěná. Po spuštění **z menu nebo z autostartu** zkratka přežije restart aplikace i změnu v nastavení desktopu. Po spuštění **ručně z terminálu** na starším portálu (xdg-desktop-portal před 1.21) platí jen pro ten běh. Spouštěj proto aplikaci z menu, nebo nech zapnutý autostart; položku v menu si aplikace instaluje sama při prvním spuštění.

### Okno Nastavení

Otevírá se tlačítkem **Nastavení** v hlavním okně. Každá změna se uloží a projeví hned, okno pak stačí zavřít. Výjimkou jsou formuláře oblíbené položky a pravidla ticketu (**Uložit**) a konfigurace pluginu (**Použít**). Na macOS je Nastavení samostatné okno a hlavní okno jde používat vedle něj.

**Obecné:**

- **Při zavření okna** — **Schovat do oznamovací oblasti** (na macOS do menu baru; aplikace běží dál), nebo **Ukončit aplikaci**. Výchozí je schování, na Linuxu ukončení: řada linuxových desktopů oznamovací oblast neukazuje a schované okno by nebylo jak vrátit.
- **Klik na ikonu** (jen Windows a macOS) — co otevře klik na ikonu v oznamovací oblasti nebo v menu baru: **Rychlý panel** (výchozí, viz [Oznamovací oblast](#oznamovací-oblast)), nebo **Okno aplikace**.
- **Denní cíl** — kolik hodin chceš za den odpracovat, od 0,5 do 24 po půlhodinách; výchozí 8. Týdenní cíl je pětinásobek denního. Cíl ukazuje [přehled dne](#hlavní-okno) a používá ho [Stream Deck](plugins/stream-deck.md) a MCP server. Vypnuté **Zobrazovat denní cíl** ho skryje v hlavním okně a v rychlém panelu; Stream Deck a MCP server ho dostávají dál.
- **Časová osa dne** — od kdy do kdy ukazuje osa v přehledu dne vždy; výchozí 8:00–18:00. Záznamy mimo rozsah ji dál roztáhnou.
- **Spustit po přihlášení** a **Spustit minimalizovaný** (na macOS **Spustit jen v menu baru**).
- **Zobrazit okno odkudkoli** a **Nový záznam odkudkoli** — [globální zkratky](#globální-zkratky). **Změnit** čeká na novou kombinaci (aspoň dvě modifikační klávesy s písmenem, číslicí nebo F1–F12), `Esc` nechá zkratku, jaká byla, a `Backspace` ji odebere. Na Linuxu řádek jen ukazuje, co přiřadil desktop.
- **Oznámení** — **Akce mimo okno** a **Automatické změny**, viz [Oznámení](#oznámení).
- **Režim aplikace**, **Barva zvýraznění** a **Jazyk** — viz [Lokalizace a vzhled](#lokalizace-a-vzhled).
- **Kontrolovat aktualizace při spuštění** — viz [Automatické aktualizace](#automatické-aktualizace).

**Oblíbené** — viz [Oblíbené položky](#oblíbené-položky).

**Pravidla ticketů** (na macOS **Pravidla**; jen když běží aspoň jeden plugin návrhů) — viz [Pravidla ticketů](#pravidla-ticketů).

**Pomodoro** — viz [Pomodoro](#pomodoro).

**Pluginy** — viz [Konfigurace pluginů](#konfigurace-pluginů).

**O aplikaci** — verze aplikace, .NET a systému (**Kopírovat** je dá do schránky pro hlášení chyby), cesty k datové složce, databázi a logům s tlačítkem **Otevřít** a odkazy na příručku, poznámky k vydání, nahlášení chyby a zdrojový kód.

### Dialog vytvoření a úpravy záznamu

Stejný dialog slouží k **vytvoření záznamu** (**Nový záznam**, `Ctrl+Shift+W`) i k **úpravě existujícího** (ikona ✎, dvojklik nebo `Enter` na řádku). Otevře se uvnitř hlavního okna; když je okno schované, nejdřív se ukáže.

- **Ticket** a **Popis** — aspoň jedno z nich musí být vyplněné. Kód projektu se při psaní mění na velká písmena.
- **Začátek** — datum a čas (`HH:mm`, stačí i `9:30`).
- **Nastavit čas ukončení** — když je vypnuté, záznam se uloží jako běžící. Když je zapnuté, přibude **Konec** a dopočtené **Trvání**.
- **Vytvořit pravidlo ticketu…** (ikona ticketu vedle pole Ticket, jen když běží plugin návrhů) — otevře **Nastavení → Pravidla ticketů** s pravidlem předvyplněným z ticketu a prvního řádku popisu, viz [Pravidla ticketů](#pravidla-ticketů). Uloží se až tlačítkem **Uložit** v Nastavení.

**Uložit** (`Enter`, mimo pole Popis, kde vloží nový řádek) záznam uloží, **Zrušit** (`Esc`) dialog zavře bez uložení.

**Překryv s jiným záznamem:** když se nový čas kryje s jinými záznamy, **Uložit** nejdřív otevře dialog **Záznam se překrývá s jinými**. Ukáže časovou osu před uložením a po něm a u každého dotčeného záznamu, jestli se zkrátí, posune, smaže, nebo rozdělí. **Upravit a uložit** úpravy provede (nejdou vrátit zpět), **Zrušit** vrátí do formuláře. Pouhé ukončení běžícího záznamu proběhne bez dialogu.

### Běžící práce a schůzky

Běžící práce končí nejpozději na začátku prvního záznamu, který začal po ní. Takovým záznamem je cokoli s pevným začátkem i koncem, co je v aplikaci zadané, ručně nebo převzaté z návrhů. Návrhy samotné, třeba schůzky v kalendáři, na které nechodíš, se nepočítají. Po schůzce nic neběží. **Pokračovat** v postranním panelu spouští vždy poslední dokončený záznam, tedy tu schůzku; na původní práci navážeš akcí **Restartovat práci na tomto ticketu** na jejím řádku, nebo ji vyber pod **Pokračovat** v rychlém panelu.

- Když aplikace běží, ukončí práci sama v okamžiku začátku schůzky a dá vědět oznámením, například „Práce na DEMO-151 skončila v 10:00, kdy začal záznam Standup“. Vypnout ho jde přepínačem **Automatické změny** v **Nastavení → Obecné → Oznámení**.
- Když aplikace neběžela, ukončí práci stejně při dalším spuštění, nejvýš den zpětně. Starší přetečení vyřeší zastavení nebo start nové práce, i z CLI, MCP nebo Stream Decku: práce skončí na začátku schůzky, ne teď.
- Záznam, který přidáš na později, běžící práci nezmění: ta běží dál a skončí, až záznam začne. Do té doby jde běžící práci upravit i posunout jí začátek. Záznam, jehož začátek už nastal, ukončí běžící práci hned na svém začátku.
- Záznam bez konce nejde začít v minulosti před jiným záznamem, který už začal. Zadej místo něj blok s koncem.

### Dialog odeslání záznamů

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="images/submit-dialog-dark.png">
  <img alt="Dialog odeslání záznamů na macOS, v angličtině" src="images/submit-dialog.png">
</picture>

Otevře se tlačítkem **Odeslat worklogy** v levém panelu.

**Volby nad tabulkou:**

- **Datum** — výchozí je den vybraný v hlavním okně.
- **Celý týden** — přepne na týdenní režim se záznamy seskupenými podle dnů.
- **Mód** — Časový, nebo Agregovaný, viz níže. Volba se pamatuje zvlášť pro každý plugin.
- **Odeslat do** — plugin, kam se záznamy odešlou (např. „Tempo Timesheets“). Dialog se otevře na pluginu, kam se odesílalo naposledy.

#### Časový vs. Agregovaný mód

- **Časový** (výchozí) — každý záznam se odešle jako samostatný worklog s přesným začátkem a koncem.
- **Agregovaný** — záznamy se po dnech seskupí podle ticketu a popisu a odešlou se jako jeden worklog se součtem trvání, bez času začátku. Používej, když nechceš, aby byly v Tempu/Jiře vidět jednotlivé pauzy v rámci stejné úlohy. Podporuje ho jen **Tempo Timesheets**, Goran G3 umí jen časový mód.

**Tabulka záznamů** je editovatelná: ticket, popis a časy (v agregovaném módu trvání, např. `1 h 30 min`, `1:30` nebo počet minut) můžeš před odesláním upravit. Odškrtnutý řádek se neodešle; klik na ikonu v hlavičce sloupce výběr invertuje, dvojklik označí vše. Do náhledu se dostanou jen ukončené záznamy.

Když vybraný plugin vyžaduje ticket (Tempo), řádek bez ticketu nejde zaškrtnout, dokud ticket nedoplníš. Řádek, který plugin při odeslání odmítl, má u ticketu výstražnou ikonu s důvodem v tooltipu.

> **Změny v dialogu se do databáze nepropisují.** Upravené hodnoty putují jen do pluginu při odeslání — původní záznamy zůstanou beze změn. Tlačítkem **Obnovit** (na macOS **Obnovit původní**) vrátíš všechny úpravy zpátky. Pokud chceš změnit záznam trvale, uprav ho v hlavním okně.

**Odeslání:** tlačítko **Odeslat N záznamů** (v agregovaném módu **Odeslat N worklogů**) odešle zaškrtnuté řádky. Dialog zůstane otevřený a výsledek ukáže ve stavovém řádku, takže můžeš pokračovat dalším dnem. Když se odešle všechno, tlačítko zůstane neaktivní, dokud něco nezměníš, aby se totéž neodeslalo dvakrát. Když část záznamů selže, **Odeslat jen neúspěšné** pošle jen je; **Odeslat vše znovu** pošle i záznamy, které už se odeslaly, takže v cílovém systému můžou vzniknout duplicity.

Tempo při přetížení serveru odeslání samo zopakuje (až 3 pokusy). Když odeslání skončí chybou serveru nebo vypršením času, záznam v Tempu už může existovat; než ho pošleš znovu, zkontroluj to tam. Goran G3 automaticky neopakuje.

---

## CLI

CLI klient se jmenuje `WorkTracker.CLI`.

CLI a GUI pracují se stejnou databází. Běžící GUI změny provedené přes CLI samo načte, nejpozději do několika sekund.

CLI spustí jen plugin, do kterého `send` odesílá; LED Luxafor ani jiné pluginy běžícího GUI neovlivní. `help` a `version` fungují i bez dostupné databáze.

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

- Pokud vstup začíná kódem ticketu (`PROJ-123`: písmena nebo číslice, pomlčka, číslo; podtržítko v kódu projektu být nesmí), bere se jako **ticket ID**. Kód projektu se uloží velkými písmeny, z `proj-123` vznikne `PROJ-123`.
- Čas na konci (`09:00`, `2026-04-09 09:00`) je začátek záznamu. Co se jako čas nerozpozná, zůstane součástí popisu.
- Zbytek je popis práce.
- Musí být zadán alespoň ticket ID nebo popis.

Pokud je aktivní jiný záznam, automaticky se zastaví na začátku nového.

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

Pokud máš povolených víc worklog pluginů, příkaz bez `--provider=<id>` hned skončí chybou a vypíše je, aby worklogy neodešly do jiného systému, než kam mají. Plugin vybereš přes `--provider=<id>` (s rovnítkem, varianta s mezerou nefunguje), jeho id vypíše `providers`.

Postup:

1. Aplikace načte záznamy z databáze pro zvolený rozsah.
2. Ukáže náhled v tabulce (ticket, start, konec, délka).
3. Požádá o potvrzení `[y/n]` — výchozí je **ano**, takže Enter odešle.
4. Odešle je do worklog pluginu.
5. U týdenního odesílání se při částečném úspěchu vypíše seznam selhaných dnů a důvody.

Odesílají se jen dokončené záznamy (s koncem). Neplatné záznamy (např. delší než 24 h) a záznamy bez ticketu u pluginu, který ticket vyžaduje (Tempo), aplikace pluginu nepošle: vypíše je mezi neúspěšnými i s důvodem (`No ticket, which the provider requires`), ostatní odešle a `send` skončí s exit code `1`.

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

## Konfigurace pluginů

Pluginy se konfigurují v **Nastavení → Pluginy**. Jsou seskupené na **Odesílání worklogů**, **Návrhy práce** a **Ovládání a indikace**; každý má přepínač zapnutí a stránku s konfiguračním formulářem.

- **Zapnutí a vypnutí** se projeví hned. Zapnutí uloží i konfiguraci, jak je zrovna ve formuláři, protože s ní plugin startuje.
- **Použít** uloží upravená pole. Dokud to neuděláš, stránka hlásí „Neuložené změny“ a zavřením okna o ně přijdeš.
- **Otestovat připojení** (u pluginů, které ho nabízejí) ověří konfiguraci a ukáže **Připojení funguje**, nebo **Připojení selhalo** s důvodem.
- **Údaje pro připojení** (např. MCP Server) — hodnoty, které zadáš v připojovaném programu, s tlačítkem pro zkopírování. Tajné hodnoty se nezobrazují, jen kopírují.
- Když je v konfiguraci chyba, nastavení se neuloží, stránka vypíše, které pole je špatně a proč, a přepínač zapnutí se vrátí zpět. Když se plugin se správnou konfigurací nepodaří spustit, aplikace ohlásí důvod.

### Secure storage

Hesla a tokeny se **nikdy** neukládají v plaintextu v `settings.json` — jsou v systémovém úložišti přihlašovacích údajů a v `settings.json` zůstane jen zástupný text. Uložená hodnota se v poli ukazuje jen jako tečky a zobrazit ani zkopírovat nejde. Co do pole napíšeš, ji nahradí; když napsané zase celé smažeš a dáš **Použít**, uložená hodnota se odstraní.

| OS | Kde najdeš uložené tokeny |
|----|--------------------------|
| Windows | Credential Manager → Windows Credentials → hledej „worktracker“ (název položky obsahuje `worktracker://…`) |
| macOS | Keychain Access → přihlašovací klíčenka → hledej „worktracker“ |
| Linux | Seahorse (Hesla a klíče) → hledej „worktracker“ |

Na Linuxu mimo desktopovou relaci je potřeba úložiště nastavit proměnnou `GCM_CREDENTIAL_STORE`.

### OAuth pluginy (MSAL)

Pluginy, které se přihlašují přes Microsoft Entra ID (**Office 365 Calendar**, **Goran G3**), se přihlašují v prohlížeči:

1. V **Nastavení → Pluginy** otevři plugin a klikni na **Otestovat připojení**.
2. Aplikace otevře přihlašovací stránku Microsoftu ve výchozím prohlížeči. Po přihlášení prohlížeč ukáže „Sign-in complete“ a okno můžeš zavřít.
3. Token se uloží šifrovaně (Windows: `keys/`, macOS: Keychain, Linux: keyring; bez keyringu nešifrovaně do `keys/`) a při vypršení se obnoví sám.

### Předvyplnění v `appsettings.json`

Když aplikaci chystáš pro víc lidí, můžeš pole pluginů předvyplnit v `appsettings.json` v sekci `Plugins` pod Id pluginu (kde soubor leží, viz [Přepis cesty k databázi](#přepis-cesty-k-databázi); na macOS jeho úprava naruší podpis bundlu). Hodnoty se ukážou ve formuláři v Nastavení a platí, dokud konfiguraci pluginu neuložíš v Nastavení; potom se jeho sekce celá ignoruje. Plugin se tím nezapne. Hesla a tokeny sem nepatří, zadávají se v Nastavení, a přihlášení v prohlížeči to nenahradí. Klíče polí jsou v příručkách jednotlivých pluginů.

Detaily pro jednotlivé pluginy viz [plugins/](plugins/).

---

## Návrhy práce

Pluginy návrhů nabízejí práci, kterou stačí potvrdit. V dodávané distribuci to jsou:

- **Jira Suggestions** — issues přiřazené tobě, filtrované přes JQL
- **Office 365 Calendar** — události z kalendáře pro daný den

### Panel návrhů

Otevřeš ho ikonou **žárovky** v záhlaví hlavního okna nebo zkratkou `Ctrl+L` (`⌘L`). Ukazuje návrhy pro **den vybraný v hlavním okně**, ne nutně pro dnešek.

- **Záložky zdrojů** — když běží víc pluginů návrhů, má každý svou, s počtem návrhů. Naposledy vybraný zdroj si aplikace pamatuje.
- **Vyhledávací pole** — jen u zdrojů, které hledání umí (Jira). Hledá se od 3 znaků.
- **Seznam návrhů** — u kalendářových událostí čas, u Jira issues ticket, a název. Dnešní události, které už skončily, jsou ztlumené.
- **Obnovit** — načte návrhy znovu; jinak si je aplikace pamatuje 5 minut.

Klik na návrh nebo `Enter` otevře [dialog nového záznamu](#dialog-vytvoření-a-úpravy-záznamu) s předvyplněným ticketem, popisem (název návrhu) a u kalendářových událostí i začátkem a koncem. Návrh bez ticketu dostane ten, který mu přiřadí [pravidla ticketů](#pravidla-ticketů). Šipky `↑`/`↓` posouvají výběr, `←`/`→` přepínají zdroj a `Esc` panel zavře.

Když zdroj návrhy nenačte (neplatný token, nedostupná síť), ukáže chybu s tlačítkem **Zkusit znovu**.

### Pravidla ticketů

Schůzka z kalendáře nemá ticket, ale odeslání do systému, který ho vyžaduje (např. Tempo), ho potřebuje. Opakované schůzky proto můžou ticket dostat samy: v **Nastavení → Pravidla ticketů** zadáš, že návrh, jehož název něco obsahuje nebo se něčemu rovná, patří na daný ticket.

- Pravidla se týkají jen návrhů bez ticketu. Návrh, který ticket má (Jira issue), si ho nechá.
- Porovnává se název návrhu bez ohledu na velikost písmen a na mezery na začátku a konci.
- Když návrhu odpovídá víc pravidel, platí nejkonkrétnější: **rovná se** před **obsahuje**, pak delší text před kratším. „Standup KLOW“ tak vyhraje nad „Standup“, ať jsou v seznamu v jakémkoli pořadí.
- Když stejně konkrétní pravidla vedou na různé tickety, nedoplní se žádný. Chybějící ticket je vidět, špatný by prošel bez povšimnutí.
- Ticket se doplní do návrhu, ne do hotových záznamů: uvidíš ho předvyplněný v dialogu nového záznamu a dostane ho i klient přes MCP. Stream Deck vkládá schůzku stiskem tlačítka bez dialogu, takže tam se ticket z pravidla uloží rovnou. Záznamy, které už existují, pravidla nemění.
- Pravidlo jde založit i z dialogu záznamu: když schůzce ticket doplníš ručně, tlačítko **Vytvořit pravidlo ticketu…** vedle pole Ticket otevře Nastavení s předvyplněným pravidlem, viz [Dialog vytvoření a úpravy záznamu](#dialog-vytvoření-a-úpravy-záznamu).
- Pravidla si přes [MCP server](plugins/mcp.md) přečte i AI asistent, a když mu to v nastavení pluginu povolíš, může je přidávat, měnit a odebírat.

---

## Pomodoro

Volitelný časovač Pomodoro. Nastavení v **Nastavení → Pomodoro**:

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

1. Stiskni **Spustit Pomodoro** na Pomodoro kartě v levém panelu. Karta ukazuje fázi, zbývající čas a počet pomodor; fázi jde přeskočit a Pomodoro zastavit.
2. Při přechodu do další fáze:
   - Přijde oznámení („Pomodoro dokončeno! Čas na pauzu.“ apod.), viz [Oznámení](#oznámení).
   - Se zapnutým pluginem Luxafor změní LED barvu podle fáze, viz [plugins/luxafor.md](plugins/luxafor.md).
   - **Zastavit sledování při pauze** zastaví na začátku pauzy běžící práci. **Spustit sledování práce s pracovní fází** ji na začátku pracovní fáze obnoví, pokud zrovna neběží nic jiného.
3. Po nastaveném počtu pomodor začne dlouhá pauza.

Vypnutím Pomodora v Nastavení se běžící Pomodoro zastaví; sledovaná práce běží dál.

---

## Oblíbené položky

Často opakované úkoly (daily standup, code review, oběd…) si můžeš uložit jako oblíbené:

1. Otevři **Nastavení → Oblíbené** a klikni na **Přidat** (na macOS **+**).
2. Zadej název (povinný), volitelně ticket a popis, a dej **Uložit**.
3. Položka se objeví v levém panelu hlavního okna, v menu ikony v oznamovací oblasti (Windows a Linux) a v rychlém panelu (Windows a macOS).

Klik na oblíbenou položku hned spustí práci. Položka se zapnutým **Zobrazit jako šablonu** místo toho otevře dialog nového záznamu s předvyplněnými hodnotami, aby šly před spuštěním upravit.

Pořadí změníš v Nastavení přetažením řádku, nebo `Alt+↑`/`Alt+↓` (na macOS `⌥⌘↑`/`⌥⌘↓`); platí všude, kde se oblíbené ukazují.

Oblíbené si přes [MCP server](plugins/mcp.md) přečte i AI asistent, a když mu to v nastavení pluginu povolíš, může je přidávat, měnit, řadit a odebírat.

---

## Oznamovací oblast a oznámení

### Oznamovací oblast

WorkTracker běží v **oznamovací oblasti** (system tray, na macOS v menu baru), dokud ho neukončíš. Zavření hlavního okna aplikaci na Windows a macOS jen schová, na Linuxu ji ve výchozím nastavení ukončí (**Nastavení → Obecné → Při zavření okna**). Běží vždy jen jedna instance: druhé spuštění jen ukáže okno té běžící.

**Ikona** má zelenou tečku, když běží práce nebo probíhá schůzka; na macOS je vedle ní i uběhlý čas. Tooltip ukazuje běžící práci a její dosavadní čas, u schůzky do kdy probíhá.

**Klik na ikonu** na Windows a macOS otevře **rychlý panel**, pokud v **Nastavení → Obecné → Klik na ikonu** nezvolíš **Okno aplikace**; na macOS udělá klik se stisknutou `⌥` to druhé. Na Linuxu klik hlavní okno ukáže, nebo schová. Rychlý panel obsahuje:

1. **Běžící práci** s tlačítkem **Zastavit** a dnešní odpracovaný čas proti dennímu cíli.
2. **Rychlý start** — pole jako *Nová práce* v hlavním okně; práci spustí `Enter`.
3. **Oblíbené**.
4. **Pokračovat** — až tři naposledy dokončené práce za posledních 7 dní.
5. **Pomodoro** (jen když je zapnuté).
6. **Nový záznam**, **Otevřít WorkTracker**, **Odeslat worklogy**, **Nastavení** a **Ukončit WorkTracker**.

**Kontextové menu** (pravé tlačítko, na Windows a Linuxu) nabízí zastavení běžící práce, **Nový záznam…**, **Otevřít rychlý panel** (jen Windows), **Otevřít WorkTracker**, oblíbené položky, **Nastavení…** a **Ukončit WorkTracker**. Na macOS ikona menu nemá, všechno je v panelu.

### Oznámení

Oznámení dávají vědět o tom, co se nestalo přímo před tebou. Po akci v hlavním okně nebo v rychlém panelu žádné nepřijde, změna je vidět rovnou. Když je hlavní okno vidět a aktivní, ukáže se v něm krátké hlášení (toast); jinak přijde systémová notifikace.

Chyby se oznamují vždy. Oznámení o úspěchu jdou vypnout:

| Událost | Kde se vypíná |
|---|---|
| Akce z menu ikony v oznamovací oblasti, ze Stream Decku a od AI asistenta přes MCP | **Nastavení → Obecné → Oznámení → Akce mimo okno** |
| Ukončení práce na začátku schůzky (viz [Běžící práce a schůzky](#běžící-práce-a-schůzky)); Pomodoro spustí nebo zastaví sledování práce | **Nastavení → Obecné → Oznámení → Automatické změny** |
| Přechod Pomodoro fáze | **Nastavení → Pomodoro → Oznámení** |
| Dostupná aktualizace | **Nastavení → Obecné → Kontrolovat aktualizace při spuštění** |

Bez ohledu na nastavení aplikace oznámí plugin, který se nepodařilo spustit (třeba kvůli obsazenému portu), a pluginy pro jinou hlavní verzi aplikace (viz [Automatické aktualizace](#automatické-aktualizace)).

---

## Lokalizace a vzhled

### Jazyk

Jazyk se vybírá v **Nastavení → Obecné → Jazyk**: **Systém** (výchozí, podle OS; pro jiný jazyk než češtinu angličtina), **Čeština** nebo **English**. Změna se projeví okamžitě, bez restartu. CLI je vždy anglicky.

### Vzhled

Aplikace přebírá vzhled systému, na kterém běží; na Linuxu vypadá jako na Windows. V **Nastavení → Obecné → Vzhled** se volí:

- **Režim aplikace** — světlý, tmavý, nebo podle systému (výchozí).
- **Barva zvýraznění** — podle systému, nebo jedna z pevných barev.

---

## Automatické aktualizace

Aplikace při každém spuštění zkontroluje na GitHubu, jestli není dostupná novější verze. Pokud ji najde, zobrazí systémovou notifikaci **Dostupná aktualizace**; klik na ni otevře stránku release. Balíček si stáhneš a nainstaluješ ručně, stejně jako při první [instalaci](#instalace).

Kontrolu lze vypnout v **Nastavení → Obecné → Kontrolovat aktualizace při spuštění** (výchozí zapnuto).

**Pluginy aktualizuj společně s aplikací.** Mají vlastní balíčky (`WorkTracker-Plugin-{Name}-{verze}.zip`), takže nová aplikace dál používá ty staré. Stáhni je ze stejného release, ukonči WorkTracker, ve složce s pluginy nahraď podsložku každého pluginu novou a aplikaci spusť:

- **Windows a Linux:** `plugins/` vedle spustitelného souboru. Když novou verzi aplikace rozbalíš do jiné složky, pluginy v ní nebudou.
- **macOS:** `~/Library/Application Support/WorkTracker/plugins/`. Pluginy tam zůstávají i po přetažení nové aplikace do Applications. CLI má pluginy v `plugins/` vedle svého spustitelného souboru.

Plugin pro jinou hlavní verzi (první číslo, např. 1.x v aplikaci 2.x) aplikace nenačte a v Nastavení není vidět. GUI při každém spuštění oznámí, které pluginy aktualizovat, CLI to vypíše u příkazů `send` a `providers`. Pluginy pojmenuje podle balíčku ke stažení (např. `GoranG3`). Když je naopak plugin novější, řekne si o aktualizaci WorkTrackeru. Nastavení, tokeny i zapnutí takového pluginu zůstanou uložené a po aktualizaci platí dál.

---

## Umístění dat

WorkTracker ukládá všechna data do jedné složky podle OS:

| OS | Cesta |
|----|-------|
| Windows | `%LocalAppData%\WorkTracker\` (např. `C:\Users\Pepa\AppData\Local\WorkTracker\`) |
| Linux | `$XDG_DATA_HOME/WorkTracker/` nebo `~/.local/share/WorkTracker/` |
| macOS | `~/Library/Application Support/WorkTracker/` |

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
└── keys/                       Uložené přihlášení pluginů k Microsoftu (Windows; jinde v klíčence systému)
```

Logy se rotují denně, uchovává se posledních **14 souborů**. API tokeny v `settings.json` nejsou, viz [Secure storage](#secure-storage).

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

Na Linuxu bude v `appsettings.json` u tamní instalace cesta odpovídat přípojnému bodu, např. `/mnt/flash/WorkTracker/worktracker.db` — každý OS má vlastní instalaci aplikace, a tedy vlastní `appsettings.json`.

Co je pro výměnná média zajištěno:

- **`"Pooling": false`** — bez poolingu se soubor databáze zavírá po každé operaci, takže disk jde bezpečně vysunout i za běhu aplikace (jen ne uprostřed zápisu). S výchozím `"Pooling": true` drží aplikace soubor otevřený po celou dobu běhu a vysunutí by Windows blokovaly.
- **Bez pomocných souborů** — aplikace nepoužívá režim WAL, který by na disku nechával soubory `-wal`/`-shm` a na exFAT byl při náhlém odpojení rizikový.
- **Opakování pokusu při startu** — když disk při spuštění není připojený, GUI nabídne **Zkusit znovu**, viz [Databáze není dostupná](#databáze-není-dostupná-výměnný-disk).

Omezení:

- **Nespouštěj aplikaci na obou OS zároveň** (dual boot to přirozeně vylučuje) ani nenechávej běžet druhou instanci nad stejným souborem přes síťové sdílení — SQLite locking na exFAT/síti není spolehlivý.
- Sdílí se jen databáze. `settings.json`, tokeny v OS credential storu a MSAL cache zůstávají pro každý systém zvlášť (viz výše) — pluginy je potřeba nakonfigurovat na každém OS zvlášť.
- Disk vysunuj/odpojuj ideálně po ukončení aplikace, nebo alespoň v klidu (bez běžícího záznamu, který se právě ukládá).

---

## Řešení problémů

### Databáze je zamčená

Symptomy: aplikace při startu hlásí, že je databáze zamčená (`database is locked`).

Příčina: Běží jiná instance (například CLI ve druhém terminálu), která drží zámek.

Řešení:
1. Ukonči všechny WorkTracker procesy (i CLI).
2. Spusť znovu. Případný soubor `worktracker.db-journal` po nečistém ukončení **nemaž** — při dalším spuštění se zpracuje sám.

### Databáze není dostupná (výměnný disk)

Symptomy: při startu GUI se objeví dialog **Databázi se nepodařilo otevřít** s cestou k souboru.

Příčina: `Database:Path` míří na disk, který v tuto chvíli není připojený (flash disk, síťové úložiště), nebo je adresář jen pro čtení.

Řešení: připoj disk a klikni na **Zkusit znovu** (v CLI spusť příkaz znovu). Pokud disk připojit nejde, uprav `Database:Path` v `appsettings.json`.

### Plugin se nenačítá

1. Zkontroluj `logs/worktracker-YYYYMMDD.log` — najdeš tam chyby načtení pluginu i úspěšně načtené pluginy (`Loaded plugin: …`).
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

### Přihlášení přes MSAL neotevře prohlížeč

Když se prohlížeč nepodaří spustit (na některých minimalistických linuxových WM), ukáže se přihlašovací adresa u tlačítka **Otestovat připojení** — otevři ji ručně v prohlížeči na stejném počítači.

### Token vypršel, plugin hlásí 401

1. V **Nastavení → Pluginy** otevři plugin a klikni na **Otestovat připojení** — když uložený token nejde obnovit, spustí nové přihlášení.
2. Pokud neustále selhává, smaž obsah `keys/` a zkus znovu. Na macOS a Linuxu leží MSAL cache v Keychain / keyringu, takže tam je potřeba odstranit i odpovídající položku WorkTrackeru.

### Nejdou odeslat worklogy — validace selhává

Běžící záznamy (bez konce) a záznamy s nulovou délkou (práce zapnutá a hned vypnutá) se do odeslání vůbec nedostanou. Neodešle se ani záznam delší než 24 h a záznam bez ticketu do pluginu, který ticket vyžaduje (Tempo). Takový záznam se vykáže jako neúspěšný i s důvodem; CLI `send` pak skončí s exit code `1`.

### Kde najdu logy

**Nastavení → O aplikaci** ukazuje složku s logy a umí ji otevřít. Bez GUI: `%LocalAppData%\WorkTracker\logs\` (Windows), `~/.local/share/WorkTracker/logs/` (Linux), `~/Library/Application Support/WorkTracker/logs/` (macOS).

K hlášení chyby přilož poslední log a verzi aplikace, kterou ti tamtéž zkopíruje **Kopírovat** (v CLI `WorkTracker.CLI version`).

### Reset všeho

Nejdřív vypni autostart v Nastavení, ten smazání složky nezruší. Ukonči aplikaci, smaž její datovou složku (na Windows `%LocalAppData%\WorkTracker\`), smaž položky z OS credential storu obsahující `worktracker://` a spusť aplikaci znovu. Na macOS a Linuxu zůstane MSAL cache ještě v Keychainu nebo keyringu, tu případně smaž ručně.
