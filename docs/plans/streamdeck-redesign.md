# Stream Deck plugin — sladění s redesignem

**Stav:** přidáno 2026-12-15, zatím nedodané. Návrh je na canvasu na stránce *Stream Deck*: https://claude.ai/artifact/7H7qgBVZef2dpZu3MNn7rk. V [`streamdeck-redesign/`](streamdeck-redesign/) je `screenshots/StreamDeck.png`, `prototype/StreamDeck.dc.html` a hotové ikony v `imgs/`.

## Proč

Plugin pro Stream Deck + kreslí klávesy a dotykový pruh v paletě One Dark (`key-view.ts`: „One Dark Pro, same as the application“), kterou aplikace po redesignu už nemá. Ikony akcí jsou vlastní kresby jinou čarou než Lucide. Stream Deck by tak zůstal jediným místem se starou identitou.

## Paleta

Z tmavého vzhledu aplikace (tmavý, protože klávesy a pruh jsou LCD na černém zařízení; světlá varianta není):

| Účel | Dnes | Nově |
|---|---|---|
| Pozadí klávesy | `#282C34` | `#1C1C1F` |
| Text | `#ABB2BF` | `#F5F5F7` |
| Sekundární text (titulek pruhu) | `#5C6370` | `#A1A1A6` |
| Ticket | `#61AFEF` | `#5AAAFF` |
| Čas události | `#E5C07B` | `#FFB340` |
| Běžící práce | `#98C379` | `#30D158` |
| Chyba | `#E06C75` | `#FF6961` |
| Uplynulé / neaktivní / offline | `#5C6370` | `#636366` |
| Akce Suggestions (výchozí obrázek) | — | `#BF5AF2` |
| Šablona | `#C678DD` | bez vlastní barvy, rozlišuje ji ikona (viz níže) |
| Pozadí lišty pruhu | `#3E4452` | `#3A3A3C` |
| Výplň lišty k cíli | `#61AFEF` | `#0A84FF`; splněno `#30D158`, přesčas za cílem `#FF9F0A` |

Konstanty jsou dnes rozeseté v `key-view.ts`, `work-dial-view.ts`, `worked-time-view.ts` a `layouts/*.json` — sjednotit do jednoho modulu (`palette.ts`), layouty dostanou výchozí barvy z něj.

## Klávesy (`key-view.ts`, 144×144)

- Rozložení beze změny (nadpis 26 bold, řádky 22, odsazení 10), jen barvy a nově **ikona druhu vpravo dole** (20 px, Lucide, čára 2): oblíbená `star` plná v `#FF9F0A`, šablona `file-pen` sekundárně, událost `calendar` v barvě času, Jira `ticket` v barvě ticketu, uplynulá událost vše `#636366`. Druh tak není poznat jen podle barvy.
- Třetí řádek textu má o 3 znaky méně, aby nenarazil do ikony.
- Nadpis se zkracuje podle odhadnuté šířky znaků (širší ze Segoe UI Bold a Arial Bold), ne na pevný počet znaků: velká písmena klíče ticketu jsou tak široká, že i 8 znaků s výpustkou přeteklo přes hranu klávesy („WORKTRACK-1234“ → „WORKT…“, „PROJ-123“ se vejde celý).
- Šablona: název končí třemi tečkami („Schůzka s klientem…“), protože otevře dialog.
- **Běžící** položka: zelený nadpis a text a zelený pruh 8 px přes celou spodní hranu.
- Stránkovací klávesa a stavy jako ikona 48 na střed a popisek: `chevron-right` akcentem (`#5AAAFF`) s bílým „1 / 3“ a sekundárním „More“, `loader` „Loading“, `circle-exclamation-point` „Failed“ červeně + název zdroje (Lucide 1.89.0 `circle-alert` nemá), `lightbulb` / `star` ztlumeně „None“. Bez spojení s WorkTrackerem jako číselníky `power` „Offline“ ztlumeně, s jinou verzí protokolu `triangle-alert` „Update“ červeně.
- **Back a stránkování barevně odlišené (2026-12-16):** další strana je akční, proto akcentová šipka; Back je odchod ze stránky, proto neutrální: světlejší pozadí klávesy `#2C2C30`, šipka `arrow-left` i „Back“ sekundárně `#A1A1A6`. Obě klávesy tak nejdou splést ani vedle sebe na stejném řádku.
- Zdroje, které selhaly, jsou vždy červeně (pod stránkou s „! “); když se nevejdou všechny, první a počet ostatních („! Jira +1“). Stisk Next po „Failed“ načte nabídku znovu.
- Profily s nabídkami jsou jen pro Stream Deck + (`DeviceType` 7); na jiném zařízení klávesy Suggestions a Favorites jen ukážou varování. Profil pro Stream Deck + XL chybí, `.streamDeckProfile` se exportuje ze Stream Decku s tím zařízením.
- Písmo: `'SF Pro Text', 'Segoe UI', Helvetica, Arial, sans-serif` (záměrně bez `-apple-system`).
- Texty zůstávají anglicky — čeština mezi jazyky pluginů Stream Decku není (ověř v aktuální dokumentaci Elgato).

## Dotykový pruh (`layouts/*.json`, 200×100)

- Rozložení beze změny, jen barvy: titulek sekundárně, hodnota v barvě stavu (běží zeleně, naplánovaná akcentem, dřívější a offline ztlumeně, „Update“ při jiné verzi protokolu červeně).
- Položka titulku má klíč `label`, ne `title`: titulek zadaný uživatelem má přednost před položkou `title` (text, barva i písmo). Akce číselníků proto mají i `UserTitleEnabled: false`.
- Otočení číselníku Work bez běžící práce ukáže varování (není co posunout).
- Worked time: lišta k cíli akcentem; po splnění zelená do místa cíle a za ním jantarová (přesčas) s bílou značkou cíle 2×16 — stejně jako přehled dne (F7).

## Ikony (`imgs/`)

Hotové SVG v [`streamdeck-redesign/imgs/`](streamdeck-redesign/imgs/), nahrazují stejnojmenné soubory pluginu (v pluginu bez metadat C2PA):

- Akce 20 px bílé (Lucide, čára 2): `work.svg` = jednobarevné stopky z ikony aplikace, `worked-time.svg` `chart-column`, `suggestions.svg` `lightbulb`, `favorites.svg` `star`, nové `next.svg` `chevron-right` a `back.svg` `arrow-left` (v `manifest.json` je dát akcím Next… a Close…, dnes mají ikonu nadřazené akce).
- `category.svg` 28 px: stopky.
- Výchozí obrázky kláves 72 px (`*-state.svg`, `blank-state.svg`): pozadí `#1C1C1F` a ikona akce v barvě jejího obsahu; `favorites-state.svg` plná hvězda jako na klávesách. **`suggestions-state.svg` má žárovku fialově `#BF5AF2`** (2026-12-16; dřív `#FFB340` jako čas události): Suggestions a Favorites vedle sebe jinak splývaly (žlutá a oranžová). Fialová není u žádného obsahu kláves, takže nekoliduje; stránka návrhů míchá události (jantarové) a Jiru (modrou), takže ani jedna z jejich barev nesedí. Barvy výchozích obrázků akcí: Work zelená, Worked time modrá, Suggestions fialová, Favorites oranžová, Back šedá. Obě akce Close mají `back-state.svg` (dřív `suggestions-back-state.svg`), stejný jako živá klávesa: pozadí `#2C2C30`, šipka a „Back“ v `#A1A1A6` (návrh v `streamdeck-redesign/imgs/back-state.svg`).
- `work-state.svg` a `worked-time-state.svg` jsou i `Encoder.Icon`, obrázek číselníku v aplikaci Stream Deck.
- `plugin.png` už má stopky (#259), beze změny.

## Testy

Stávající testy pohledů (`test/`) přepsat na nové barvy přes konstanty z `palette.ts`, ne na literály; přidat test ikony druhu a zkrácení třetího řádku.
