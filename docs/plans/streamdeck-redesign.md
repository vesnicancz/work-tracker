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
| Šablona | `#C678DD` | bez vlastní barvy, rozlišuje ji ikona (viz níže) |
| Pozadí lišty pruhu | `#3E4452` | `#3A3A3C` |
| Výplň lišty k cíli | `#61AFEF` | `#0A84FF`; splněno `#30D158`, přesčas za cílem `#FF9F0A` |

Konstanty jsou dnes rozeseté v `key-view.ts`, `work-dial-view.ts`, `worked-time-view.ts` a `layouts/*.json` — sjednotit do jednoho modulu (`palette.ts`), layouty dostanou výchozí barvy z něj.

## Klávesy (`key-view.ts`, 144×144)

- Rozložení beze změny (nadpis 24–26 bold, řádky 21–22, odsazení 12), jen barvy a nově **ikona druhu vpravo dole** (20 px, Lucide, čára 2): oblíbená `star` plná v `#FF9F0A`, šablona `file-pen` sekundárně, událost `calendar` v barvě času, Jira `ticket` v barvě ticketu, uplynulá událost vše `#636366`. Druh tak není poznat jen podle barvy.
- Třetí řádek textu má o 3 znaky méně, aby nenarazil do ikony.
- Šablona: název končí třemi tečkami („Schůzka s klientem…“), protože otevře dialog.
- **Běžící** položka: zelený nadpis a text a zelený pruh 8 px přes celou spodní hranu.
- Stránkovací klávesa a stavy jako ikona 48 na střed a popisek: `chevron-right` „1 / 3“ + „More“, `loader` „Loading“, `circle-alert` „Failed“ červeně + název zdroje, `lightbulb` / `star` ztlumeně „None“, `arrow-left` „Back“.
- Písmo: `-apple-system, 'SF Pro Text', 'Segoe UI', Helvetica, Arial` (dnes jen Segoe UI a Helvetica).
- Texty zůstávají anglicky — čeština mezi jazyky pluginů Stream Decku není (ověř v aktuální dokumentaci Elgato).

## Dotykový pruh (`layouts/*.json`, 200×100)

- Rozložení beze změny, jen barvy: titulek sekundárně, hodnota v barvě stavu (běží zeleně, naplánovaná akcentem, dřívější a offline ztlumeně).
- Worked time: lišta k cíli akcentem; po splnění zelená do místa cíle a za ním jantarová (přesčas) s bílou značkou cíle 2×16 — stejně jako přehled dne (F7).

## Ikony (`imgs/`)

Hotové SVG v [`streamdeck-redesign/imgs/`](streamdeck-redesign/imgs/), nahrazují stejnojmenné soubory pluginu:

- Akce 20 px bílé (Lucide, čára 2): `work.svg` = jednobarevné stopky z ikony aplikace, `worked-time.svg` `chart-column`, `suggestions.svg` `lightbulb`, `favorites.svg` `star`, nové `next.svg` `chevron-right` a `back.svg` `arrow-left` (v `manifest.json` je dát akcím Next… a Close…, dnes mají ikonu nadřazené akce).
- `category.svg` 28 px: stopky.
- Výchozí obrázky kláves 72 px (`*-state.svg`, `blank-state.svg`): pozadí `#1C1C1F` a ikona akce v barvě jejího obsahu.
- `plugin.png` už má stopky (#259), beze změny.

## Testy

Stávající testy pohledů (`test/`) přepsat na nové barvy přes konstanty z `palette.ts`, ne na literály; přidat test ikony druhu a zkrácení třetího řádku.
