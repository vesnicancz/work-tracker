# Plugin: Atlassian (Tempo + Jira)

Balíček `WorkTracker.Plugin.Atlassian` obsahuje **dva pluginy** sdílející společný `JiraClient`:

| Plugin ID | Třída | Rozhraní | Účel |
|-----------|-------|----------|------|
| `tempo.worklog` | `TempoWorklogPlugin` | `IWorklogUploadPlugin` | Upload worklogů do Tempo Timesheets |
| `jira.suggestions` | `JiraSuggestionsPlugin` | `IWorkSuggestionPlugin` | Work suggestions z Jira issues (JQL) |

Oba pluginy jsou v jedné assembly a instalují se jedním balíčkem `WorkTracker-Plugin-Atlassian-*.zip`, ale jsou nezávisle enable/disable v Settings. Každý má vlastní sadu konfiguračních polí.

---

## Tempo Worklog (`tempo.worklog`)

### Konfigurační pole

| Pole | Typ | Povinné | Default | Popis |
|------|-----|---------|---------|-------|
| `TempoBaseUrl` | `Url` | ✅ | `https://api.eu.tempo.io/4` | Base URL Tempo REST API. Pro US klienty použij `https://api.tempo.io/4`. Musí začínat `https://`. |
| `TempoApiToken` | `Password` | ✅ | — | API token z Tempo. Uložený v secure storage. |
| `JiraBaseUrl` | `Url` | ✅ | — | Jira base URL (např. `https://vase-firma.atlassian.net`). Plugin ho používá pro překlad issue key → numerické issue ID, které Tempo vyžaduje. Musí začínat `https://`. |
| `JiraEmail` | `Email` | ✅ | — | Login email pro Jira Basic auth. |
| `JiraApiToken` | `Password` | ✅ | — | Jira API token pro Basic auth. Uložený v secure storage. |
| `JiraAccountId` | `Text` | ❌ | (auto‑detekce) | Atlassian accountId (typicky 24znakový opaque řetězec, **ne GUID**). Když necháš prázdné, plugin si ho při inicializaci sám zjistí přes `GET /rest/api/3/myself`. |

Když je `JiraAccountId` prázdné a auto‑detekce selže, plugin se neinicializuje.

### Získání tokenů

**Tempo API Token:**

1. V Jira/Tempo otevři **Settings → Apps → Tempo → API Integration**.
2. Klikni **New Token**, pojmenuj ho např. „WorkTracker“.
3. Zkopíruj vygenerovaný token (zobrazí se jen jednou!) a vlož do pole `TempoApiToken`.

**Jira API Token:**

1. Otevři <https://id.atlassian.com/manage-profile/security/api-tokens>.
2. **Create API token** → pojmenuj → zkopíruj.
3. Vlož do pole `JiraApiToken`.

**Jira Account ID** (volitelné):

Plugin si ho umí zjistit sám — stačí nechat pole prázdné. Pokud ho chceš zadat ručně (například pro troubleshooting nebo aby init byl o jedno HTTP volání rychlejší):

1. V Jira otevři svůj profil (ikona vpravo nahoře → **Profile**).
2. V URL je tvůj account ID: `https://vase-firma.atlassian.net/jira/people/{accountId}`.
3. Zkopíruj 24‑znakový řetězec a vlož do pole `JiraAccountId`.

### Jak plugin pracuje

Při volání `UploadWorklogAsync(entry)`:

1. **Překlad Jira issue key → issue ID** — Tempo vyžaduje numerické ID, ne klíč `PROJ-123`. Plugin volá Jira REST API `GET /rest/api/3/issue/{key}?fields=id` a extrahuje `id` z response.
2. **Cache** — výsledek se ukládá do `ConcurrentDictionary<string, (int Id, DateTime CachedAt)>` s TTL **1 hodina**. Platnost se vyhodnocuje jako `UtcNow - CachedAt < CacheTtl`. Opakované submity stejného ticketu během hodiny nepingají Jira.
3. **POST worklog** — `POST /worklogs` s payloadem:
   ```json
   {
     "authorAccountId": "…",
     "issueId": 12345,
     "timeSpentSeconds": 3600,
     "startDate": "2026-04-09",
     "startTime": "09:00:00",
     "description": "Bug fix v autentizaci"
   }
   ```
4. **Retry** — na 429/503 až 2× (celkem tedy max. 3 pokusy) s exponenciálním backoffem. První retry čeká ~2 s, druhý ~4 s (formule `2^(attempt+1)` sekund). Ostatní HTTP chyby se neretryují a propagují se okamžitě, včetně 408/500/502/504: po nich už worklog na serveru může existovat a opakování by stejný čas zapsalo dvakrát. Odmítnutý token (401) a chybějící oprávnění (403) dostanou kategorii `Authentication` a zprávu s pravděpodobnou příčinou. Po 401 plugin zbylé worklogy dávky už neposílá a vykáže je se stejnou chybou, protože by je Tempo odmítlo taky; 403 se může týkat jen jednoho ticketu nebo projektu, takže po něm dávka pokračuje. Ostatní neúspěšné statusy mají kategorii `Network` a zprávu `Upload failed: <kód> <status>`, za pomlčkou tělo odpovědi, pokud nějaké přišlo. Výjimky (timeout, výpadek sítě) dostanou výchozí kategorii `Internal`, nepřeložitelný ticket `NotFound` a chybějící ticket nebo nulová délka `Validation`.

### Submission módy

Plugin inzeruje `SupportedModes = Timed | Aggregated`, takže ho v submission dialogu uvidíš v obou módech. Inzeruje taky `RequiredFields = Ticket`: záznam bez ticketu aplikace do Tempa neodešle a vykáže ho jako neúspěšný, v dialogu ho ukáže jako chybný a nezaškrtnutý už v náhledu.

- **Timed** — použitý payload odpovídá příkladu výše (`startDate` + `startTime` + `timeSpentSeconds`).
- **Aggregated** — pole `startTime` se z payloadu **vynechá** (Tempo ho má v API v4 jako volitelné). Náhled předtím sečte čas přes (Ticket + Popis) per den a Tempo tak dostává jeden worklog za kombinaci. `startDate` i `timeSpentSeconds` zůstávají povinné.

  ```json
  {
    "authorAccountId": "…",
    "issueId": 12345,
    "timeSpentSeconds": 9000,
    "startDate": "2026-04-09",
    "description": "Bug fix v autentizaci"
  }
  ```

### Test connection

Stiskem **Test connection** v Settings plugin aktuálně:

1. Zavolá Jira přes interní `_jiraClient.TestConnectionAsync` (pingne `GET /rest/api/3/myself` s Basic auth).
2. Pokud Jira odpoví úspěšně, plugin vrátí success; při 401/403 kategorizuje chybu jako `Authentication`, jinak jako `Network`.

> **Pozor:** Tempo endpoint **ani platnost `TempoApiToken`** se tímto testem neověřuje. Tempo autorizace se projeví až při skutečném volání (upload worklogu). Pokud tedy máš špatný Tempo token, ale Jira funguje, Test connection projde a chyba se objeví až při `Odeslat záznamy práce`.

### Časté chyby

| Symptom | Příčina | Řešení |
|---------|---------|--------|
| `Tempo did not accept the API token (401 Unauthorized)` u všech záznamů | Token vypršel nebo byl zrušen | Vygeneruj nový v Tempu (Settings > API Integration) a vlož ho do nastavení pluginu |
| `Tempo refused the worklog (403 Forbidden)` jen u některých záznamů | Na ticket nebo projekt nemáš právo vykazovat práci | Požádej správce projektu o oprávnění, nebo oprav ticket |
| `Tempo refused the worklog (403 Forbidden)` u všech záznamů | Token nemá oprávnění k zápisu worklogů | Vygeneruj token s oprávněním pro zápis worklogů |
| `Could not resolve issue ID for <ticket>` při uploadu | Ticket neexistuje, nebo je Jira nedostupná či odmítá přihlášení | Zkontroluj ticket a nastavení Jiry, detail je v logu |
| `400 Bad Request` — `Invalid startDate` | Timezone konflikt (server vs. klient) | Plugin posílá datum tak, jak je v záznamu (lokální čas, bez převodu na UTC) — pokud Tempo instance počítá v UTC, může se worklog posunout o den. |

---

## Jira Suggestions (`jira.suggestions`)

### Konfigurační pole

Plugin sdílí konfigurační pole Jira s Tempo plugin (`JiraConfigFields` v kódu), takže klíče začínají prefixem `Jira`:

| Pole | Typ | Povinné | Default | Popis |
|------|-----|---------|---------|-------|
| `JiraBaseUrl` | `Url` | ✅ | — | Jira base URL, např. `https://vase-firma.atlassian.net`. Musí začínat `https://`. |
| `JiraEmail` | `Email` | ✅ | — | Login email pro Basic auth |
| `JiraApiToken` | `Password` | ✅ | — | Jira API token (viz níže) |
| `JqlFilter` | `MultilineText` | ❌ | `assignee = currentUser() AND status != Done ORDER BY updated DESC` | JQL pro list úkolů v Suggestions dialogu |
| `SearchJqlFilter` | `MultilineText` | ❌ | — | JQL pro search pole; použij `{query}` jako placeholder |
| `MaxResults` | `Number` | ❌ | `20` | Max počet výsledků, jen číslice |

### Získání API tokenu

1. Jdi na <https://id.atlassian.com/manage-profile/security/api-tokens>.
2. **Create API token** → pojmenuj → zkopíruj.
3. Vlož do `JiraApiToken` (uloží se do secure storage).

Autentizace je **Basic** = `base64(email:token)` v `Authorization` hlavičce. Jira to tak vyžaduje i pro API token; nepleť si to s OAuth.

### Použití JQL

**Výchozí filter** vrátí tvé otevřené tickety řazené podle poslední úpravy. Uprav podle potřeby. Příklady:

```jql
# Moje tickety v aktuálním sprintu
assignee = currentUser() AND sprint in openSprints() ORDER BY priority DESC

# Pouze bugy s vysokou prioritou
assignee = currentUser() AND issuetype = Bug AND priority >= High

# Tickety, ke kterým jsem dneska přispěl
assignee = currentUser() AND updated >= startOfDay()
```

**Search JQL** se použije, když v Suggestions dialogu napíšeš do search pole text. Plugin nahradí `{query}` textem upraveným pro JQL řetězec v uvozovkách (escapuje `\` a `"`, odstraní `*` a konce řádků) — `{query}` proto dávej do uvozovek. Příklad:

```jql
text ~ "{query}" AND project in (PROJ, WORK) ORDER BY updated DESC
```

Search je dostupný **vždy** — `JiraSuggestionsPlugin.SupportsSearch` je pevně `true`. Pokud `SearchJqlFilter` nenastavíš, nebo v něm chybí `{query}`, plugin vezme základní filtr (`SearchJqlFilter`, jinak `JqlFilter`), obalí ho závorkou a přidá `AND (key ~ "{query}*" OR summary ~ "{query}*" OR text ~ "{query}*")`. Existující `ORDER BY` zachová, jinak doplní `ORDER BY updated DESC`. Vlastní `SearchJqlFilter` se hodí, když chceš nad search pole něco přesnějšího (např. scope na konkrétní projekt nebo status).

### Jak se vrácené issues mapují na `WorkSuggestion`

Plugin fetchuje issues přes `GET /rest/api/3/search/jql?jql=…&maxResults=…&fields=summary,status,issuetype,priority`. Z výsledku ale při mapování na `WorkSuggestion` používá jen `key` a `summary`:

| `WorkSuggestion` | Zdroj z Jira |
|------------------|--------------|
| `Title` | `fields.summary` |
| `TicketId` | `key` (např. `PROJ-123`) |
| `Description` | — (plugin `Description` nenastavuje) |
| `Source` | `"Jira"` |
| `SourceId` | `key` |
| `SourceUrl` | `{BaseUrl}/browse/{key}` |

### Test connection

Stejně jako Tempo plugin volá **jen** `_jiraClient.TestConnectionAsync` (pingne `GET /rest/api/3/myself` s Basic auth). **JQL validace při testu neprobíhá** — pokud máš syntakticky nevalidní `JqlFilter`, test projde, ale Suggestions dialog vrátí chybu až při pokusu o načtení návrhů.

---

## Plugin config schéma (`appsettings.json`)

> **Pozor:** Samotné `appsettings.json` plugin **nezapne**. Enabled stav i konfiguraci pluginů čte GUI i `WorkTracker.CLI` z uživatelského `settings.json`, který zapisuje GUI — plugin proto povol a nastav v GUI (**Nastavení → Pluginy**), pak funguje i `send` v CLI. Sekce `Plugins` v `appsettings.json` slouží jen jako záložní konfigurace pro plugin, který v `settings.json` žádnou nemá.

```json
{
  "Plugins": {
    "tempo.worklog": {
      "TempoBaseUrl": "https://api.eu.tempo.io/4",
      "TempoApiToken": "vas-tempo-token",
      "JiraBaseUrl": "https://vase-firma.atlassian.net",
      "JiraEmail": "vas@email.cz",
      "JiraApiToken": "vas-jira-api-token",
      "JiraAccountId": "5b10a2844c20165700ede21g"
    },
    "jira.suggestions": {
      "JiraBaseUrl": "https://vase-firma.atlassian.net",
      "JiraEmail": "vas@email.cz",
      "JiraApiToken": "vas-jira-api-token",
      "JqlFilter": "assignee = currentUser() AND status != Done",
      "MaxResults": "20"
    }
  }
}
```

> **Nikdy necommituj API tokeny** do Gitu. Pokud testuješ s reálnými hodnotami mimo GUI, použij [User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets):
> ```bash
> cd src/WorkTracker.CLI
> dotnet user-secrets init
> dotnet user-secrets set "Plugins:tempo.worklog:TempoApiToken" "vas-token"
> ```
> User Secrets se načítají jen v prostředí Development. Debug build ho nastaví sám, pokud `DOTNET_ENVIRONMENT` nepřepíšeš, v ostatních prostředích se ignorují.

Aplikace při startu načte hodnoty z configu jako **výchozí** pro pluginy. Pokud má plugin konfiguraci v `settings.json`, použije se celá místo sekce z `appsettings.json` — neslučuje se po jednotlivých klíčích.
