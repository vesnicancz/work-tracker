# Plugin: Office 365 Calendar

Plugin **Office 365 Calendar** nabízí události z tvého kalendáře Outlook / Office 365 jako [návrhy práce](../user-guide.md#návrhy-práce), takže schůzku zapíšeš jedním kliknutím. Přihlašuje se pracovním účtem Microsoft v prohlížeči a kalendář jen čte.

Zapnutí, uložení a test připojení fungují u všech pluginů stejně, viz [Konfigurace pluginů](../user-guide.md#konfigurace-pluginů). Názvy polí jsou v Nastavení anglicky.

---

## Nastavení

| Pole | Povinné | Popis |
|------|---------|-------|
| **Tenant ID** | ano | Directory (tenant) ID tvé organizace v Entra ID, nebo `organizations` pro multi-tenant scénář |
| **Client ID** | ano | Application (client) ID aplikace zaregistrované v Entra ID |
| **Include All-Day Events** | ne | Nabízet i celodenní události (typicky dovolené, narozeniny). Výchozí vypnuto |

Obě ID ti dá IT. Pokud registrace aplikace v Entra ID ještě neexistuje, musí ji nejdřív správce založit.

---

## Entra registrace

Plugin potřebuje registraci aplikace v Microsoft Entra ID s delegovanými oprávněními `Calendars.Read` a `User.Read`. Máš‑li obě ID od IT, pokračuj [přihlášením](#přihlášení). Postup pro správce:

1. **Azure Portal → Microsoft Entra ID → App registrations → New registration**.
2. **Name** — libovolný, např. „WorkTracker Desktop“.
3. **Supported account types** — **Accounts in this organizational directory only** (single tenant) nebo **Any organizational directory** podle potřeby.
4. **Redirect URI** — platforma **Public client/native (mobile & desktop)**, hodnota `http://localhost` (bez portu — Entra u loopback adresy port ignoruje a aplikace si při každém přihlášení volí volný port).
5. **Register**.
6. Na stránce registrace si zkopíruj **Application (client) ID** a **Directory (tenant) ID** — ty půjdou do pluginu.
7. Pokud redirect URI při registraci chybělo: **Authentication** → **Add a platform** → **Mobile and desktop applications** → custom redirect URI `http://localhost`. **Save**.
   - Bez toho přihlášení v prohlížeči skončí chybou „AADSTS50011: The redirect URI … does not match“.
   - **Allow public client flows** plugin nepotřebuje.
8. **API permissions** → **Add a permission** → **Microsoft Graph** → **Delegated permissions**:
   - ✅ `Calendars.Read`
   - ✅ `User.Read` (obvykle už je)
9. **Grant admin consent** (pokud je třeba pro daného tenanta).

Uživatelům pak předej **Application (client) ID** a **Directory (tenant) ID**.

---

## Přihlášení

1. Vyplň **Tenant ID** a **Client ID** a klikni na **Otestovat připojení**.
2. Pod tlačítkem se objeví `⏳ Complete the sign-in in your browser…` a otevře se přihlašovací stránka Microsoftu. Když se prohlížeč otevřít nepodaří, ukáže se tam adresa k ručnímu otevření.
3. Přihlas se pracovním účtem (včetně MFA) a potvrď souhlas s oprávněními, pokud se zobrazí.
4. Prohlížeč ukáže „Sign-in complete“, okno můžeš zavřít a test se dokončí.

Přihlášení se pamatuje a obnovuje samo, viz [OAuth pluginy](../user-guide.md#oauth-pluginy-msal). Když vyprší, panel návrhů ukáže `Not authenticated — please use Test Connection in Settings to sign in first.` Návrhy samy přihlášení nespustí, klikni znovu na **Otestovat připojení**.

**Otestovat připojení** ověří jen přihlášení a načtení tvého profilu. Přístup ke kalendáři neověřuje: když v registraci chybí oprávnění `Calendars.Read`, test projde a chybu ukáže až panel návrhů.

---

## Co plugin nabízí

- Události dne vybraného v hlavním okně s názvem, začátkem a koncem, v časovém pásmu tvého počítače. Událost bez názvu se jmenuje `(No subject)`.
- Celodenní události jen se zapnutým **Include All-Day Events**, bez začátku a konce.
- Všechny události v kalendáři, i zrušené, nezávazně přijaté nebo označené jako volno.
- Ticket událost nemá. Doplní ho [pravidla ticketů](../user-guide.md#pravidla-ticketů), nebo ho zadáš v dialogu nového záznamu.

Jak s návrhy pracovat, popisuje [Panel návrhů](../user-guide.md#panel-návrhů).

---

## Časté chyby

| Symptom | Příčina | Řešení |
|---------|---------|--------|
| Prohlížeč při přihlášení ukáže `AADSTS50011: The redirect URI … does not match` | V Entra registraci chybí redirect URI `http://localhost` na platformě Mobile and desktop applications | Doplň ho podle kroku 7 v [Entra registraci](#entra-registrace) |
| Přihlášení skončí chybou `AADSTS65001: The user or administrator has not consented` | Chybí consent pro `Calendars.Read` | V API permissions klikni **Grant admin consent** |
| Warning v logu `Encrypted token cache not available, falling back to unprotected file` | Linux bez libsecret (bez desktopové relace) | Nainstaluj `libsecret-1-0` nebo přijmi nešifrovanou cache (soubor `msal_…_plain.bin` v `keys/`) |
| Test připojení hlásí `Authentication failed — could not acquire token.`, v logu `Sign-in was not completed in the browser within 5 minutes` | Přihlášení v prohlížeči nebylo dokončeno do 5 minut (nebo bylo okno zavřeno) | Klikni **Otestovat připojení** znovu |
| Panel návrhů je prázdný | Ten den v kalendáři nic není, nebo jsou události celodenní a **Include All-Day Events** je vypnuté | Zkontroluj den vybraný v hlavním okně a nastavení pluginu |
| Panel návrhů hlásí `Calendar fetch failed (403): …` | Chybí delegated permission `Calendars.Read` nebo admin consent | Zkontroluj API permissions v Entra |

---

## Odhlášení / reset tokenů

1. Zavři WorkTracker.
2. Smaž soubory `msal_*.bin` ve složce `keys` v [datové složce aplikace](../user-guide.md#umístění-dat) (na Windows `%LocalAppData%\WorkTracker\keys\`). Podle názvu souboru plugin nepoznáš; pluginy se stejným Tenant ID a Client ID sdílejí jedno přihlášení. Na macOS je přihlášení v Keychainu (služba `WorkTracker`, účet `msal-<hash>`) a na Linuxu v keyringu (položka „MSAL token cache“) — tam smaž i ty.
3. Spusť aplikaci. Při příštím **Otestovat připojení** proběhne nové přihlášení v prohlížeči.

Nebo rovnou smaž celou složku `keys/` (a položky v Keychainu / keyringu) — tím odhlásíš všechny pluginy, které se přihlašují k Microsoftu.

---

## Předvyplnění v `appsettings.json`

Pole jde předvyplnit v `appsettings.json` (kde soubor leží, viz [Přepis cesty k databázi](../user-guide.md#přepis-cesty-k-databázi)), například když aplikaci chystáš pro víc lidí. Hodnoty se ukážou ve formuláři v Nastavení a platí, dokud konfiguraci pluginu neuložíš v Nastavení; potom se jeho sekce celá ignoruje. Plugin se tím nezapne a přihlášení v prohlížeči to nenahradí.

```json
{
  "Plugins": {
    "o365.calendar": {
      "TenantId": "xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx",
      "ClientId": "yyyyyyyy-yyyy-yyyy-yyyy-yyyyyyyyyyyy",
      "IncludeAllDayEvents": false
    }
  }
}
```
