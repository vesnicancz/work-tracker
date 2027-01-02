# WorkTracker

[English](README.md) | **Čeština**

**Desktopová aplikace pro sledování pracovní doby s rozšiřitelným plugin systémem.**

[![Build](https://github.com/vesnicancz/work-tracker/actions/workflows/dotnet.yml/badge.svg)](https://github.com/vesnicancz/work-tracker/actions/workflows/dotnet.yml)
[![Release](https://img.shields.io/github/v/release/vesnicancz/work-tracker)](https://github.com/vesnicancz/work-tracker/releases/latest)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-purple)](https://dotnet.microsoft.com/)
![Platform](https://img.shields.io/badge/platform-Windows%20|%20Linux%20|%20macOS-lightgrey)

---

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/main-window-dark.png">
  <img alt="WorkTracker — hlavní okno na macOS" src="docs/images/main-window.png">
</picture>

## O projektu

WorkTracker je desktopová aplikace pro sledování času stráveného na pracovních úkolech. Ovládá se dvěma způsoby:

- **GUI** — pro Windows, Linux a macOS (Avalonia)
- **CLI** — terminálový klient pro rychlé ovládání z příkazové řádky

Integraci s dalšími systémy zajišťují [pluginy](#pluginy).

### Hlavní funkce

- Spuštění, zastavení, úprava a smazání pracovních záznamů s automatickým rozpoznáním Jira ticketu
- Přehled dne s časovou osou, součty podle projektu a denním cílem
- Odesílání worklogů do externích systémů za den nebo týden, s náhledem, úpravou před odesláním a opakováním neúspěšných
- Návrhy práce z Jira issues a kalendářových událostí
- Řešení překrývajících se záznamů
- Pomodoro s oznámeními a volitelnou indikací na Luxafor LED
- Oblíbené položky pro rychlé spuštění
- Ikona v oznamovací oblasti nebo v menu baru, na Windows a macOS s rychlým panelem
- Ovládání ze Stream Decku a od AI asistentů přes MCP
- Rozhraní v češtině a angličtině, kontrola aktualizací

---

## Instalace

1. Ze stránky [Releases](https://github.com/vesnicancz/work-tracker/releases/latest) stáhni balíček pro svůj systém (Windows x64/ARM64, Linux x64, macOS s Apple Siliconem): `WorkTracker-{verze}-{platforma}.zip` (GUI, na macOS `.dmg`) nebo `WorkTracker-CLI-{verze}-{platforma}.zip`.
2. Rozbal ho a spusť (na macOS přetáhni aplikaci z `.dmg` do Applications). Potřebuješ nainstalovaný [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
3. Pluginy jsou samostatné balíčky `WorkTracker-Plugin-*.zip`: rozbal je do složky `plugins/` vedle spustitelného souboru (GUI na macOS do `~/Library/Application Support/WorkTracker/plugins/`) a zapni v **Nastavení → Pluginy**.

Build pro macOS není podepsaný certifikátem Apple Developer ID, takže ho Gatekeeper napoprvé nepustí. Jak ho povolit a další podrobnosti jsou v [uživatelské příručce](docs/user-guide.md#instalace).

## První kroky

Spusť WorkTracker, do pole **Nová práce** napiš `PROJ-123 Na čem pracuješ` a potvrď Enterem. Dialog nového záznamu otevřeš odkudkoli zkratkou `Ctrl+Shift+W`. Na konci dne klikni na **Odeslat worklogy**. Všechno ostatní popisuje [uživatelská příručka](docs/user-guide.md).

---

## Pluginy

| Plugin | Popis | Dokumentace |
|--------|-------|-------------|
| **Atlassian** | Odesílání worklogů do Tempa a návrhy z Jiry | [docs/plugins/atlassian.md](docs/plugins/atlassian.md) |
| **Office 365 Calendar** | Návrhy práce z kalendářových událostí | [docs/plugins/office365-calendar.md](docs/plugins/office365-calendar.md) |
| **Goran G3** | Odesílání worklogů do Goran G3 | [docs/plugins/goran-g3.md](docs/plugins/goran-g3.md) |
| **Luxafor** | Zobrazení Pomodoro fáze na Luxafor Bluetooth Pro LED | [docs/plugins/luxafor.md](docs/plugins/luxafor.md) |
| **MCP Server** | Čtení a ovládání sledování práce AI asistenty přes MCP | [docs/plugins/mcp.md](docs/plugins/mcp.md) |
| **Stream Deck** | Ovládání sledování práce z ovladače Stream Deck + | [docs/plugins/stream-deck.md](docs/plugins/stream-deck.md) |

Existují čtyři druhy pluginů: odesílání worklogů, návrhy práce, indikátory stavu a vzdálené ovládání. Jak napsat vlastní, popisuje [docs/plugin-development.md](docs/plugin-development.md).

---

## CLI

```bash
WorkTracker.CLI start PROJ-123 "Bug fix" 09:00   # začít práci (běžící záznam se zastaví)
WorkTracker.CLI stop                             # ukončit běžící záznam
WorkTracker.CLI list                             # záznamy za dnešek
WorkTracker.CLI edit 5 --end=17:30               # upravit záznam
WorkTracker.CLI send week                        # odeslat worklogy za týden
```

Výstup `list`, `status` a `providers` jde i do skriptů: `--json` vypíše JSON a `--plain` jeden záznam na řádek, se sloupci oddělenými TABem a bez hlavičky. Když stdout míří do pipe nebo souboru, CLI přepne na `--plain` samo, takže funguje třeba `WorkTracker.CLI list | grep PROJ-123`.

Všechny příkazy popisuje [uživatelská příručka](docs/user-guide.md#cli).

---

## Data a nastavení

Data (databáze SQLite, `settings.json`, logy) jsou v `%LocalAppData%\WorkTracker\` (Windows), `~/.local/share/WorkTracker/` (Linux) nebo `~/Library/Application Support/WorkTracker/` (macOS). Cestu k databázi jde změnit v `appsettings.json`, viz [Umístění dat](docs/user-guide.md#umístění-dat).

Pluginy se zapínají a konfigurují v GUI (**Nastavení → Pluginy**). CLI používá stejné nastavení, jen potřebuje pluginy i ve své složce `plugins/`. API tokeny a hesla se ukládají do systémového úložiště přihlašovacích údajů (Credential Manager, Keychain, libsecret), v `settings.json` nejsou.

---

## Dokumentace

- **[Uživatelská příručka](docs/user-guide.md)** — instalace, ovládání GUI a CLI, řešení problémů
- **[Architektura](docs/architecture.md)** — vrstvy, DI, Result pattern, Unit of Work
- **[Vývojářská příručka](docs/developer-guide.md)** — setup, build, testy, migrace, konvence
- **[Vývoj pluginů](docs/plugin-development.md)** — jak napsat vlastní plugin
- **[Pluginy](docs/plugins/)** — konfigurační reference pro dodávané pluginy

Aplikace je postavená na .NET 10 s Clean Architecture: Avalonia GUI a CLI nad vrstvami Application a Domain, EF Core se SQLite v Infrastructure a pluginy načítané izolovaně proti společnému kontraktu `Plugin.Abstractions`.

---

## Build ze zdrojových kódů

Potřebuješ [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) a Git.

```bash
git clone https://github.com/vesnicancz/work-tracker.git
cd work-tracker

dotnet build
dotnet test

dotnet run --project src/WorkTracker.Avalonia      # GUI
dotnet run --project src/WorkTracker.CLI -- help   # CLI
```

Debug build má vlastní data, oddělená od nainstalované aplikace, viz [Spouštění aplikací](docs/developer-guide.md#spouštění-aplikací) ve vývojářské příručce.

## Přispívání

1. Forkni repozitář
2. Vytvoř feature branch (`git checkout -b feature/nova-funkce`)
3. Dodržuj coding standards ([docs/developer-guide.md](docs/developer-guide.md)), přidej testy
4. Commit + push, otevři Pull Request proti `master`

Chyby hlas v [GitHub Issues](https://github.com/vesnicancz/work-tracker/issues). Uveď verzi aplikace a systému (zkopíruje je stránka **O aplikaci** v Nastavení; verzi aplikace vypíše i `WorkTracker.CLI version`), kroky k reprodukci a poslední log.

## Licence

[MIT](LICENSE)
