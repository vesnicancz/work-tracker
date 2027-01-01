# Plugin: MCP Server

| Plugin ID | `mcp.server` |
|-----------|--------------|
| Třída | `McpPlugin` |
| Rozhraní | `IRemoteControlPlugin` |
| Transport | Streamable HTTP na `http://localhost:<port>/mcp` |

Plugin zpřístupní běžící WorkTracker AI asistentům, jako je Claude Code, přes [Model Context Protocol](https://modelcontextprotocol.io/). Asistent umí zjistit, co běží, spustit a zastavit práci, přidat záznam, opravit popis nebo ticket, přečíst oblíbené položky a pravidla ticketů a, pokud to povolíš, odeslat worklogy nebo oblíbené a pravidla měnit.

Server běží v GUI a jen se zapnutým pluginem. CLI plugin sice načte, ale server nespustí. Změny jdou přes běžící aplikaci, takže se hned projeví v okně i na Stream Decku.

---

## Nástroje

| Nástroj | Co dělá |
|---------|---------|
| `get_status` | Aktuální čas, běžící práce, probíhající záznam s pevným časem a poslední práce, každá s id záznamu, a odpracovaný čas s denním a týdenním cílem z [nastavení aplikace](../user-guide.md#okno-nastavení) |
| `list_work_entries` | Záznamy za zvolené dny, nejvýš 62 dní najednou. Obrácený rozsah vrátí chybu |
| `get_worked_time` | Odpracovaný čas za den nebo týden (pondělí až neděle) a cíl toho období |
| `get_suggestions` | Dnešní návrhy ze zapnutých pluginů, sdílené s dialogem návrhů včetně cache. Nevynechává práci, která už v záznamech je. Návrh bez ticketu, typicky schůzka, má ticket z pravidel v **Nastavení → Pravidla ticketů**, pokud mu nějaké odpovídá. Zdroj, který selhal, uvede i s důvodem |
| `get_favorites` | Oblíbené položky v pořadí z **Nastavení → Oblíbené**, každá s id |
| `list_ticket_rules` | Pravidla z **Nastavení → Pravidla ticketů**: porovnání (`Contains`, `Exact`), text a ticket. Pravidlo s porovnáním, které tahle verze nezná, vynechá |
| `add_favorite` | Přidá oblíbenou položku a vrátí ji i s id. Název je povinný, `position` určí místo v seznamu (1 je první), bez něj přijde na konec. Jen se zapnutým **Allow managing favorites and ticket rules** |
| `update_favorite` | Změní oblíbenou položku podle id, přesune ji na `position`, nebo obojí, a vrátí ji. Mění se jen to, co klient pošle, prázdný ticket nebo popis hodnotu smaže. Jen se zapnutým **Allow managing favorites and ticket rules** |
| `remove_favorite` | Odebere oblíbenou položku podle id a vrátí ji, jaká byla. Jen se zapnutým **Allow managing favorites and ticket rules** |
| `set_ticket_rule` | Přidá pravidlo, nebo změní ticket pravidla se stejným porovnáním a textem (bez ohledu na velikost písmen a mezery kolem), a vrátí ho, jak se uložilo. Opakované volání nic nepřidá. Jen se zapnutým **Allow managing favorites and ticket rules** |
| `remove_ticket_rule` | Odebere pravidlo s daným porovnáním a textem a vrátí ho, jaké bylo. Jen se zapnutým **Allow managing favorites and ticket rules** |
| `start_work`, `stop_work`, `resume_last_work` | Spuštění, zastavení a navázání na poslední dokončenou práci jako **Pokračovat** v okně. Navázat jde, jen když se nic nesleduje a za posledních 7 dní nějaká práce skončila. Probíhající záznam s pevným časem navázání ukončí a obnoví práci před ním. Spuštění i navázání vrátí nový záznam s id, zastavení ukončený záznam i s koncem, nebo řekne, že nic neběželo |
| `add_work_entry` | Přidá záznam s časem, nejpozději na dnešek, a vrátí ho i s id. Záznam bez konce selže, když mezi jeho začátkem a teď začal jiný záznam. Záznam, který začíná později dnes, musí mít konec, a žádný nesmí být delší než 24 hodin. Běžící práci, která začala dřív, ukončí na jeho začátku: hned, když už začátek nastal, jinak až v něm. Při jiném překryvu selže |
| `update_work_entry` | Změní ticket, popis a se zapnutým **Allow destructive changes** i časy záznamu. Mění se jen to, co klient pošle, prázdný text hodnotu smaže. Ticket nebo popis musí zůstat. Pro nové časy platí stejná pravidla jako u `add_work_entry`, běžící práce bez nového konce běží dál |
| `delete_work_entry` | Smaže záznam, i běžící, a vrátí ho, jaký byl. Obnovit ho nejde, jen znovu přidat s novým id. Jen se zapnutým **Allow destructive changes** |
| `list_worklog_providers` | Zapnuté pluginy pro odesílání, jejich režimy a povinná pole worklogu (např. `Ticket` u Tempa), obojí jako seznam |
| `preview_worklogs` | Náhled toho, co by se odeslalo. Obsahuje i už odeslanou práci a nijak ji neoznačuje |
| `submit_worklogs` | Odešle den nebo týden. Jen se zapnutým **Allow submitting worklogs** |

Spuštění, navázání, přidání a změna záznamu vracejí záznam v `entry` a v `endedWork` záznamy, které tím skončily, i s novým koncem. Odpracovaný čas a cíle vracejí nástroje v celých minutách zaokrouhlených dolů. Argumenty se kontrolují podle schématu nástroje: neznámý argument (třeba `start` u `update_work_entry` bez **Allow destructive changes**), chybějící povinný nebo hodnota, kterou nejde přečíst (např. `yesterday` místo data), vrátí chybu s názvem argumentu a tím, co čeká.

Oblíbené položky a pravidla ticketů jsou stejné seznamy jako v Nastavení. Změna od klienta se projeví hned: v levém panelu hlavního okna, v menu ikony, v rychlém panelu i na otevřené stránce Nastavení, a změněná pravidla platí pro návrhy od příštího načtení. Pravidla nemají id ani pořadí, určuje je porovnání a text.

Výsledek akcí WorkTracker oznamuje stejně jako u ostatních externích ovladačů, viz [Notifikace](../user-guide.md#notifikace).

## Konfigurace

| Pole | Klíč | Výchozí | Poznámka |
|------|------|---------|----------|
| Port | `port` | `47821` | 1024–65535 |
| Access token | `access_token` | náhodný | Povinný, aspoň 16 znaků bez mezer. Nastavení ho předvyplní náhodnou hodnotou a platí od uložení |
| Allow submitting worklogs | `allow_worklog_submission` | vypnuto | Bez něj se `submit_worklogs` klientovi vůbec nenabídne |
| Allow destructive changes | `allow_destructive_changes` | vypnuto | Bez něj `update_work_entry` nemění časy a `delete_work_entry` se klientovi vůbec nenabídne |
| Allow managing favorites and ticket rules | `allow_managing_favorites_and_rules` | vypnuto | Bez něj se `add_favorite`, `update_favorite`, `remove_favorite`, `set_ticket_rule` a `remove_ticket_rule` klientovi vůbec nenabídnou. Číst oblíbené a pravidla jde vždy. Na **Allow destructive changes** nezávisí |

U vypnutého přepínače se klient z popisu ostatních nástrojů dozví, že to smí jen uživatel v aplikaci a kterým přepínačem mu to může povolit, takže ti to umí poradit.

Když je port obsazený, WorkTracker při startu nebo uložení nastavení ukáže chybu. Změň port a uprav adresu i v klientovi.

## Připojení klienta

V **Nastavení → Pluginy → MCP Server** je pod konfigurací sekce **Údaje pro připojení**: kompletní adresa a hlavička s tokenem, obojí s tlačítkem pro zkopírování (hlavička se jen kopíruje, nezobrazuje se). Ukazuje hodnoty z formuláře, server je začne používat až po uložení se zapnutým pluginem.

Claude Code:

```
claude mcp add --transport http worktracker http://localhost:47821/mcp --header "Authorization: Bearer <token>"
```

Claude Desktop (**Settings → Developer → Edit Config**) se k lokálnímu HTTP serveru připojí přes můstek [`mcp-remote`](https://www.npmjs.com/package/mcp-remote), který potřebuje Node.js:

```json
{
  "mcpServers": {
    "worktracker": {
      "command": "npx",
      "args": ["-y", "mcp-remote", "http://localhost:47821/mcp", "--transport", "http-only", "--header", "Authorization:${AUTH_HEADER}"],
      "env": { "AUTH_HEADER": "Bearer <token>" }
    }
  }
}
```

Za dvojtečkou v `Authorization:${AUTH_HEADER}` mezera být nesmí, na Windows se argumenty s mezerou mohou rozbít. Po uložení Claude Desktop úplně ukonči a spusť znovu. `mcp-remote` je komunitní balíček a token prochází přes něj.

VS Code (`.vscode/mcp.json` nebo uživatelská konfigurace):

```json
{
  "servers": {
    "worktracker": {
      "type": "http",
      "url": "http://localhost:47821/mcp",
      "headers": { "Authorization": "Bearer ${input:worktracker-token}" }
    }
  },
  "inputs": [{ "id": "worktracker-token", "type": "promptString", "password": true, "description": "WorkTracker MCP token" }]
}
```

## Bezpečnost

- Server poslouchá jen na `localhost` a každý požadavek musí mít token. Požadavky z cizích webových stránek (hlavička `Origin`) odmítá.
- Kdo zná token, může v tvém účtu na tomto počítači číst a měnit záznamy a číst oblíbené položky a pravidla ticketů, s příslušným přepínačem je i měnit. Klient ho ukládá do své konfigurace, nesdílej ji.
- Názvy událostí z kalendáře a tickety z Jiry se dostanou k modelu. Nástrojům, které něco mění, proto v klientovi nepovoluj automatické schvalování, hlavně ne `submit_worklogs`: odeslaný worklog nejde vzít zpět a opakované odeslání může vytvořit duplicity.
