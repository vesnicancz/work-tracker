# Plugin: Goran G3

Plugin **Goran G3 Timesheets** odesílá worklogy do výkazů systému **Goran G3**. Je pro lidi z organizací, které v Goranu G3 vykazují práci. Přihlašuje se účtem Microsoft Entra ID v prohlížeči.

Zapnutí, uložení a test připojení fungují u všech pluginů stejně, viz [Konfigurace pluginů](../user-guide.md#konfigurace-pluginů). Názvy polí jsou v Nastavení anglicky.

---

## Nastavení

| Pole | Povinné | Popis |
|------|---------|-------|
| **Goran URL** | ano | Adresa tvé instance Goranu, např. `https://your-instance.goran.cz`. Musí začínat `https://`. |
| **Project Code** | ano | Kód projektu, na který se vykážou všechny worklogy (např. `000.ABC`). |
| **Project Phase Code** | ne | Kód fáze projektu (např. `SP`), pokud ji projekt má. |
| **Default Tags** | ne | Tagy oddělené čárkou, které dostane každý worklog. |
| **Entra Client ID** | ano | Application (client) ID registrace aplikace v Entra. |
| **Entra Tenant ID** | ano | Directory (tenant) ID, nebo `organizations`. |
| **Entra Scopes** | ano | Oprávnění k API Goranu ve tvaru `api://{goran-api-client-id}/Mcp.Access`; více hodnot odděl čárkou. |

Tři hodnoty Entra ti dá IT nebo správce Goranu G3 ve tvé organizaci.

---

## Entra registrace

Když organizace registraci aplikace pro Goran G3 už má, stačí ti od IT tři hodnoty Entra z tabulky výše. Jinak ji správce založí podle [postupu u Office 365 Calendar](office365-calendar.md#entra-registrace) s těmito rozdíly:

- Redirect URI na platformě **Mobile and desktop applications** je `http://localhost/callback`, ne `http://localhost`. Port Entra u adresy localhost ignoruje, cesta ale musí sedět.
- Místo oprávnění Microsoft Graph se přidává delegované oprávnění k API, které Goran G3 v Entra vystavuje. Jeho hodnota pak patří do pole **Entra Scopes**.

---

## Přihlášení

1. Vyplň nastavení a klikni na **Otestovat připojení**.
2. Pod tlačítkem se objeví `⏳ Complete the sign-in in your browser…` a otevře se přihlašovací stránka Microsoftu. Když se prohlížeč otevřít nepodaří, ukáže se tam adresa k ručnímu otevření.
3. Po přihlášení prohlížeč ukáže „Sign-in complete“ a test se dokončí.

Přihlášení se pamatuje a obnovuje samo, viz [OAuth pluginy](../user-guide.md#oauth-pluginy-msal). Prohlížeč otevírá jen **Otestovat připojení**. Odesílání worklogů ani CLI ho neotevřou: když přihlášení vyprší, odeslání skončí chybou a je potřeba test v Nastavení zopakovat. V CLI proto `send` funguje, jen když je plugin zapnutý v GUI a přihlášení platí.

Odhlásíš se stejně jako u [Office 365 Calendar](office365-calendar.md#odhlášení--reset-tokenů).

**Otestovat připojení** ověří přihlášení, spojení se serverem na `{Goran URL}/mcp` a to, že server nabízí zápis do výkazů. **Project Code** ani **Project Phase Code** neověřuje, jejich chyba se ukáže až při odeslání.

---

## Odesílání

- Plugin umí jen **Časový** mód: každý záznam se odešle zvlášť, s datem, začátkem a délkou.
- Text položky ve výkazu je ticket a popis spojené pomlčkou, např. `PROJ-123 - Bug fix v autentizaci`. Číslo za poslední pomlčkou ticketu (`123`) se pošle i jako externí ID položky.
- Záznamy se odesílají po dnech. Když projdou všechny záznamy dne, plugin výkaz toho dne v Goranu rovnou odešle (uzavře). Když některý selže, den zůstane otevřený, dokud po opravě neprojde **Odeslat jen neúspěšné**; ostatních dnů se to netýká.
- Když selže až odeslání výkazu (`Timesheet submit failed for 2026-04-09: …`), dej **Odeslat jen neúspěšné**: záznamy, které už v Goranu jsou, se znovu nevytvoří a den se jen uzavře. Plugin si je ale pamatuje jen do ukončení aplikace nebo změny svého nastavení. Potom by nové odeslání vytvořilo záznamy podruhé.
- Plugin odeslání sám neopakuje, protože opakovaný záznam by v Goranu vznikl podruhé. Po výpadku spojení se před dalším odesláním připojí sám, restart aplikace není potřeba.

---

## Časté chyby

| Symptom | Příčina | Řešení |
|---------|---------|--------|
| `Connection failed: …` při testu připojení, případně `MCP server at {url}/mcp did not respond within 30 seconds` | Špatná **Goran URL** nebo výpadek serveru | Zkontroluj URL a dostupnost serveru |
| Chyba `401` i po přihlášení | Token má špatné scopes | Zkontroluj **Entra Scopes** s IT |
| `Upload failed: …` s chybou o projektu (konkrétní text vrací server Goran G3) | Projekt neexistuje, nebo nemáš k němu přístup | Zkontroluj **Project Code** a **Project Phase Code**, případně se obrať na správce projektu v Goranu G3 |
| `Authentication failed — could not acquire token.` po delším čekání | Přihlášení v prohlížeči nebylo dokončeno do 5 minut | Klikni **Otestovat připojení** znovu |
| Prohlížeč při přihlášení ukáže `AADSTS50011: The redirect URI … does not match` | V Entra registraci chybí redirect URI `http://localhost/callback` na platformě Mobile and desktop applications | Požádej správce registrace o doplnění |
| `Not connected to MCP server. Check that it is reachable, or use Test Connection in Settings to sign in.` při odeslání | Přihlášení vypršelo, nebo je server nedostupný | Klikni na **Otestovat připojení** a odešli znovu |
| `MCP server does not expose expected timesheet tools` při testu připojení | Na **Goran URL** neběží Goran G3 se zápisem do výkazů, nebo k němu tvůj účet nemá přístup | Zkontroluj adresu a oprávnění se správcem Goranu G3 |

---

## Předvyplnění v `appsettings.json`

Pole jde předvyplnit v `appsettings.json` (kde soubor leží, viz [Přepis cesty k databázi](../user-guide.md#přepis-cesty-k-databázi)), například když aplikaci chystáš pro víc lidí. Hodnoty se ukážou ve formuláři v Nastavení a platí, dokud konfiguraci pluginu neuložíš v Nastavení; potom se jeho sekce celá ignoruje. Plugin se tím nezapne a přihlášení v prohlížeči to nenahradí.

```json
{
  "Plugins": {
    "gorang3.worklog": {
      "GoranBaseUrl": "https://your-instance.goran.cz",
      "ProjectCode": "000.ABC",
      "ProjectPhaseCode": "SP",
      "Tags": "dev",
      "EntraClientId": "xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx",
      "EntraTenantId": "yyyyyyyy-yyyy-yyyy-yyyy-yyyyyyyyyyyy",
      "EntraScopes": "api://{goran-api-client-id}/Mcp.Access"
    }
  }
}
```
