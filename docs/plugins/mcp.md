# Plugin: MCP Server

Plugin zpřístupní běžící WorkTracker AI asistentům, jako je Claude Code, přes [Model Context Protocol](https://modelcontextprotocol.io/). Asistent umí zjistit, co běží, spustit a zastavit práci, přidat záznam, opravit popis nebo ticket, přečíst oblíbené položky a pravidla ticketů a, pokud to povolíš, odeslat worklogy nebo oblíbené a pravidla měnit.

Server běží jen v GUI se zapnutým pluginem, na adrese `http://localhost:<port>/mcp`. Změny jdou přes běžící aplikaci, takže se hned projeví v okně i na Stream Decku.

Zapnutí a uložení fungují u všech pluginů stejně, viz [Konfigurace pluginů](../user-guide.md#konfigurace-pluginů). Názvy polí jsou v Nastavení anglicky.

---

## Nastavení

| Pole | Výchozí | Popis |
|------|---------|----------|
| **Port** | `47821` | 1024–65535 |
| **Access token** | náhodný | Povinný, aspoň 16 znaků bez mezer. Nastavení ho předvyplní náhodnou hodnotou; platit začne po uložení |
| **Allow submitting worklogs** | vypnuto | Bez něj se `submit_worklogs` klientovi vůbec nenabídne |
| **Allow destructive changes** | vypnuto | Bez něj `update_work_entry` nemění časy a `delete_work_entry` se klientovi vůbec nenabídne |
| **Allow managing favorites and ticket rules** | vypnuto | Bez něj klient oblíbené položky a pravidla ticketů jen čte. Na **Allow destructive changes** nezávisí |

Co přepínač nepovoluje, o tom klient ví z popisu ostatních nástrojů: že to jde jen v aplikaci a kterým přepínačem mu to povolíš. Umí ti tedy poradit.

Když je port obsazený, WorkTracker při startu nebo uložení nastavení ukáže chybu „MCP Server se nepodařilo spustit: Can't listen on port …“. Změň port a uprav adresu i v klientovi.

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

## Nástroje

Co klient uvidí, záleží na přepínačích v konfiguraci: nástroj, který nepovolíš, se mu vůbec nenabídne.

| Nástroj | Co dělá |
|---------|---------|
| `get_status` | Běžící práce, probíhající záznam s pevným časem, poslední práce a odpracovaný čas dnes a tento týden proti cíli z [nastavení aplikace](../user-guide.md#okno-nastavení) |
| `list_work_entries` | Záznamy za zvolené dny, nejvýš 62 dní najednou |
| `get_worked_time` | Odpracovaný čas za den nebo týden (pondělí až neděle) a cíl toho období |
| `get_suggestions` | Dnešní návrhy ze zapnutých pluginů, stejné jako v panelu návrhů. Návrh bez ticketu, typicky schůzka, má ticket z [pravidel ticketů](../user-guide.md#pravidla-ticketů), pokud mu nějaké odpovídá |
| `get_favorites`, `list_ticket_rules` | Oblíbené položky a pravidla ticketů z Nastavení |
| `start_work`, `stop_work`, `resume_last_work` | Spuštění, zastavení a navázání na poslední dokončenou práci jako **Pokračovat** v okně. Navázat jde, jen když se nic nesleduje a poslední dokončená práce začala v posledních 7 dnech |
| `add_work_entry` | Přidá záznam s časem, nejpozději na dnešek |
| `update_work_entry` | Změní ticket a popis záznamu, se zapnutým **Allow destructive changes** i jeho časy |
| `delete_work_entry` | Smaže záznam, i běžící; obnovit ho nejde. Jen se zapnutým **Allow destructive changes** |
| `list_worklog_providers`, `preview_worklogs` | Zapnuté pluginy pro odesílání a náhled toho, co by se odeslalo. Náhled obsahuje i už odeslanou práci a nijak ji neoznačuje |
| `submit_worklogs` | Odešle worklogy za den nebo týden. Jen se zapnutým **Allow submitting worklogs** |
| `add_favorite`, `update_favorite`, `remove_favorite`, `set_ticket_rule`, `remove_ticket_rule` | Přidávání, změny a odebírání oblíbených položek a pravidel ticketů. Jen se zapnutým **Allow managing favorites and ticket rules** |

Pro záznamy platí stejná pravidla jako v aplikaci, viz [Běžící práce a schůzky](../user-guide.md#běžící-práce-a-schůzky): běžící práce, která začala před novým záznamem, skončí na jeho začátku. Při jiném překryvu nástroj selže, aplikace se na úpravu ostatních záznamů ptá jen v okně.

Změna oblíbených položek a pravidel od klienta se projeví hned všude, kde je aplikace ukazuje, a změněná pravidla platí pro návrhy od příštího načtení.

Výsledek akcí WorkTracker oznamuje stejně jako u ostatních externích ovladačů, viz [Oznámení](../user-guide.md#oznámení).

## Bezpečnost

- Server přijímá požadavky jen z tohoto počítače (`localhost`) a každý požadavek musí mít token. Požadavky z cizích webových stránek (hlavička `Origin`) odmítá.
- Kdo zná token, může v tvém účtu na tomto počítači číst a měnit záznamy a číst oblíbené položky a pravidla ticketů, s příslušným přepínačem je i měnit. Klient ho ukládá do své konfigurace, nesdílej ji.
- Názvy událostí z kalendáře a tickety z Jiry se dostanou k modelu. Nástrojům, které něco mění, proto v klientovi nepovoluj automatické schvalování, hlavně ne `submit_worklogs`: odeslaný worklog nejde vzít zpět a opakované odeslání může vytvořit duplicity.
