# Plugin: Atlassian (Tempo + Jira)

Balíček `WorkTracker-Plugin-Atlassian-*.zip` obsahuje dva pluginy. V **Nastavení → Pluginy** se zapínají a nastavují každý zvlášť, přístup do Jiry se proto vyplňuje u obou.

| Plugin | Co dělá |
|--------|---------|
| **Tempo Timesheets** | Odesílá worklogy do Tempo Timesheets |
| **Jira Suggestions** | Nabízí Jira issues jako [návrhy práce](../user-guide.md#návrhy-práce) |

Zapnutí, uložení a test připojení fungují u všech pluginů stejně, viz [Konfigurace pluginů](../user-guide.md#konfigurace-pluginů). Názvy polí jsou v Nastavení anglicky.

---

## Tempo Timesheets

### Nastavení

| Pole | Povinné | Popis |
|------|---------|-------|
| **Tempo API URL** | ano | Adresa Tempo API, výchozí `https://api.eu.tempo.io/4`. Pro US klienty použij `https://api.tempo.io/4`. Musí začínat `https://`. |
| **Tempo API Token** | ano | API token z Tempa. |
| **Jira Base URL** | ano | Adresa tvé Jiry, např. `https://vase-firma.atlassian.net`. Musí začínat `https://`. |
| **Jira Email** | ano | E-mail tvého účtu v Jiře. |
| **Jira API Token** | ano | API token k účtu Atlassian. |
| **Jira Account ID (Optional)** | ne | Nech prázdné, plugin si ho při spuštění zjistí z Jiry sám. |

Přístup do Jiry plugin potřebuje, protože worklog v Tempu patří k Jira issue, kterou si podle ticketu dohledá. Když je **Jira Account ID** prázdné a Jira přihlášení odmítne nebo není dostupná, plugin se nespustí.

Oba tokeny se ukládají do systémového úložiště, viz [Secure storage](../user-guide.md#secure-storage).

### Získání tokenů

**Tempo API Token:**

1. V Jiře otevři **Settings → Apps → Tempo → API Integration**.
2. Klikni **New Token**, pojmenuj ho např. „WorkTracker“.
3. Zkopíruj vygenerovaný token (zobrazí se jen jednou!) a vlož do pole **Tempo API Token**.

**Jira API Token:**

1. Otevři <https://id.atlassian.com/manage-profile/security/api-tokens>.
2. **Create API token** → pojmenuj → zkopíruj.
3. Vlož do pole **Jira API Token**.

**Jira Account ID** zadávat nemusíš. Když ho chceš vyplnit ručně, otevři v Jiře svůj profil (ikona vpravo nahoře → **Profile**); ID je poslední část adresy `https://vase-firma.atlassian.net/jira/people/{accountId}`.

### Odesílání

- Každý záznam musí mít ticket a ten musí být klíčem existující Jira issue (např. `PROJ-123`).
- Plugin umí **Časový** i **Agregovaný** mód, viz [Časový vs. Agregovaný mód](../user-guide.md#časový-vs-agregovaný-mód). V agregovaném módu má worklog v Tempu jen datum a délku, bez času začátku.
- Datum a čas se posílají tak, jak jsou v záznamu, bez převodu do jiného časového pásma.
- Kdy plugin odeslání sám zopakuje a co dělat po chybě serveru, popisuje [Dialog odeslání záznamů](../user-guide.md#dialog-odeslání-záznamů).

### Otestovat připojení

**Otestovat připojení** ověří jen přihlášení do Jiry. **Tempo API Token** se neověřuje: když je špatný, test projde a chyba se ukáže až při odeslání worklogů.

### Časté chyby

| Symptom | Příčina | Řešení |
|---------|---------|--------|
| `Tempo did not accept the API token (401 Unauthorized)` u všech zbývajících záznamů | Token vypršel nebo byl zrušen | Vygeneruj nový v Tempu (Settings → API Integration) a vlož ho do nastavení pluginu |
| `Tempo refused the worklog (403 Forbidden)` jen u některých záznamů | Na ticket nebo projekt nemáš právo vykazovat práci | Požádej správce projektu o oprávnění, nebo oprav ticket |
| `Tempo refused the worklog (403 Forbidden)` u všech záznamů | Token nemá oprávnění k zápisu worklogů | Vygeneruj token s oprávněním pro zápis worklogů |
| `Could not resolve issue ID for <ticket>` při odeslání | Ticket neexistuje, nebo je Jira nedostupná či odmítá přihlášení | Zkontroluj ticket a nastavení Jiry, detail je v logu |
| `Upload failed: <kód> …` | Jiná chyba Tempa; za pomlčkou je jeho odpověď | Řiď se odpovědí Tempa |
| Oznámení „Plugin se nepodařilo spustit: Tempo Timesheets. Podrobnosti jsou v logu.“ | **Jira Account ID** je prázdné a přihlášení do Jiry selhalo | Zkontroluj **Jira Base URL**, **Jira Email** a **Jira API Token**, detail je v logu |

---

## Jira Suggestions

### Nastavení

| Pole | Povinné | Popis |
|------|---------|-------|
| **Jira Base URL** | ano | Adresa tvé Jiry, např. `https://vase-firma.atlassian.net`. Musí začínat `https://`. |
| **Jira Email** | ano | E-mail tvého účtu v Jiře. |
| **Jira API Token** | ano | API token k účtu Atlassian, viz [Získání tokenů](#získání-tokenů). |
| **JQL Filter** | ne | JQL pro seznam návrhů. Výchozí `assignee = currentUser() AND status != Done ORDER BY updated DESC`. |
| **Search JQL Filter** | ne | JQL pro hledání v panelu návrhů; hledaný text zastupuje `{query}`. |
| **Max Results** | ne | Nejvyšší počet návrhů, výchozí `20`. |

### Použití JQL

Výchozí **JQL Filter** vrátí tvoje otevřené issues řazené podle poslední úpravy. Seznam je stejný pro každý den vybraný v hlavním okně. Příklady:

```jql
# Moje tickety v aktuálním sprintu
assignee = currentUser() AND sprint in openSprints() ORDER BY priority DESC

# Pouze bugy s vysokou prioritou
assignee = currentUser() AND issuetype = Bug AND priority >= High

# Moje tickety změněné dnes
assignee = currentUser() AND updated >= startOfDay()
```

**Search JQL Filter** se použije, když v panelu návrhů něco hledáš. `{query}` v něm piš do uvozovek:

```jql
text ~ "{query}" AND project in (PROJ, WORK) ORDER BY updated DESC
```

Když **Search JQL Filter** `{query}` neobsahuje, hledá se text v klíči, názvu a textu issues, které filtru vyhovují. Když je prázdný, použije se místo něj **JQL Filter**. Vlastní šablona s `{query}` se hodí, když má hledání sahat jinam než seznam návrhů, třeba do celého projektu.

### Otestovat připojení

**Otestovat připojení** ověří jen přihlášení do Jiry. JQL nekontroluje: chybný filtr ohlásí až panel návrhů chybou `Jira search failed (<kód>): …` s odpovědí Jiry.

---

## Předvyplnění v `appsettings.json`

Pole jde předvyplnit v `appsettings.json` (kde soubor leží, viz [Přepis cesty k databázi](../user-guide.md#přepis-cesty-k-databázi)), například když aplikaci chystáš pro víc lidí. Hodnoty se ukážou ve formuláři v Nastavení a platí, dokud konfiguraci pluginu neuložíš v Nastavení; potom se jeho sekce celá ignoruje. Plugin se tím nezapne a tokeny sem nepatří, zadávají se v Nastavení.

```json
{
  "Plugins": {
    "tempo.worklog": {
      "TempoBaseUrl": "https://api.eu.tempo.io/4",
      "JiraBaseUrl": "https://vase-firma.atlassian.net",
      "JiraEmail": "vas@email.cz"
    },
    "jira.suggestions": {
      "JiraBaseUrl": "https://vase-firma.atlassian.net",
      "JiraEmail": "vas@email.cz",
      "JqlFilter": "assignee = currentUser() AND status != Done",
      "SearchJqlFilter": "text ~ \"{query}\" AND project = PROJ",
      "MaxResults": "20"
    }
  }
}
```
