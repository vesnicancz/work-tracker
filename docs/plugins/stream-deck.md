# Plugin: Stream Deck

Plugin ovládá sledování práce z **Elgato Stream Deck +**: ovladače s dotykovým pruhem ukazují běžící práci a odpracovaný čas, tlačítka nabízejí návrhy práce a oblíbené položky. Má dvě části, které se instalují zvlášť: plugin **Stream Deck** ve WorkTrackeru a doplněk WorkTracker v aplikaci Stream Deck (verze 7.1 a novější). Funguje, jen když běží GUI WorkTrackeru se zapnutým pluginem.

---

## Instalace

1. Stáhni z releasu `WorkTracker-Plugin-StreamDeck-{verze}.zip` a rozbal ho. Složku `WorkTracker.Plugin.StreamDeck` přesuň do složky s pluginy (viz [Instalace](../user-guide.md#instalace)).
2. Zapni **Stream Deck** v **Nastavení → Pluginy**.
3. Otevři dvojklikem `WorkTracker-StreamDeck-{verze}.streamDeckPlugin`, který leží v kořeni zipu vedle té složky. Tím se nainstaluje do aplikace Stream Deck.
4. V aplikaci Stream Deck přetáhni akce **WorkTracker → Work** a **WorkTracker → Worked time** na ovladače a **WorkTracker → Suggestions** a **WorkTracker → Favorites** na tlačítka.
5. Při prvním stisku **Suggestions** a **Favorites** potvrď instalaci profilu. Profily jsou určené pro Stream Deck + a nejdou upravovat.

Na macOS zatím integrace na zařízení ověřená není, vyzkoušená je jen na Windows.

---

## Nastavení

| Pole | Výchozí | Popis |
|------|---------|-------|
| **Resume window (days)** | `7` | Kolik dní zpět může stisk ovladače obnovit poslední práci, celé číslo 1 až 999. Starší práce se nenabízí, aby stisk nespustil dávno zapomenutý ticket. |

Limit se počítá od začátku poslední práce. Změna se po uložení projeví hned, i na už připojeném pruhu.

---

## Akce

### Work (ovladač)

| Stav | Dotykový pruh | Stisk ovladače / klepnutí na pruh |
|------|---------------|-----------------------------------|
| Práce běží | Ticket (nebo popis) a uplynulý čas | Zastaví práci |
| Právě probíhá záznam s pevným časem od–do, třeba schůzka | Ticket (nebo popis) a rozsah `10:00–10:30`, modře | Ukončí záznam teď, třeba když schůzka skončila dřív |
| Nic neběží, poslední práce je z dneška | Poslední práce a `Stopped` | Znovu spustí poslední práci |
| Nic neběží, poslední práce je ze dřívějška | Poslední práce a kdy skončila, tmavší šedou: `Fri 16:30` v posledním týdnu, starší `Nov 2` | Znovu spustí poslední práci |
| Žádná práce v nastaveném limitu | `WorkTracker` a `No work` | Ukáže varování na pruhu |
| WorkTracker neběží nebo má plugin vypnutý | `WorkTracker` a `Offline` | Ukáže varování na pruhu |
| WorkTracker a doplněk jsou různé verze | `WorkTracker` a `Update`, červeně | Ukáže varování na pruhu. Nainstaluj plugin i doplněk ze stejného vydání |

Pruh se překreslí sám, jakmile se stav změní kdekoli, například v okně aplikace, a také ve chvíli, kdy záznam s pevným časem začne nebo skončí.

Výsledek akcí ze Stream Decku WorkTracker oznamuje, viz [Oznámení](../user-guide.md#oznámení).

**Otáčení ovladače** opravuje začátek běžící práce, o minutu na jeden krok. Po směru hodinových ručiček čas přidává (začátek se posouvá dřív), proti směru ubírá. Do WorkTrackeru se změna uloží až 3 s poté, co se ovladač zastaví, takže špatné otočení jde ještě vrátit. Do té doby ukazuje pruh místo uplynulého času nový začátek (`from 09:12`), po uložení zase uplynulý čas. Stisk ovladače změnu uloží hned a teprve pak práci zastaví. Začátek nejde posunout do budoucnosti. Pokud by se práce překryla s jiným záznamem, pruh ukáže varování a vrátí původní čas. Když žádná práce neběží, otáčení nic nezmění a pruh jen ukáže varování, i během záznamu s pevným časem: ten se upravuje v aplikaci.

### Worked time (ovladač)

Ukazuje, kolik je dnes odpracováno, proti dennímu cíli z **Nastavení → Obecné → Denní cíl** (viz [Okno Nastavení](../user-guide.md#okno-nastavení)), například `5:42 / 8:00`. Pod tím je ukazatel postupu, který po dosažení cíle zezelená. **Stisk ovladače** nebo klepnutí na pruh přepíná mezi `Today` a `This week`. Týden začíná pondělím a jeho cíl je pětinásobek denního. Volba zůstává v nastavení ovladače, takže přežije i restart aplikace Stream Deck.

**Otáčení ovladače** listuje historií, proti směru hodinových ručiček do minulosti, po směru zpátky k dnešku. Den po dni (`Yesterday`, `Mon Nov 16`), v režimu týdne po týdnech (`Last week`, `Week of Nov 2`). Jde se nejvýš 14 dní zpátky, u týdnů do týdne, do kterého ten den patří. Minulé období je tmavší šedou. Stisk v historii přepne na týden, do kterého den patří, a zpátky na den (z tohoto týdne na dnešek). Po 30 s bez otáčení a stisku se pruh sám vrátí na dnešek nebo tento týden, aby se starší číslo nepletlo s dnešním. Hodnoty z historie si ovladač pamatuje, dokud mu aplikace nepošle nový stav, třeba po změně záznamu.

Počítá se jen čas do této chvíle: záznam naplánovaný na později se započítá až od svého začátku a probíhající schůzka jen do teď. Záznam přes půlnoc se rozdělí mezi oba dny. Proto se číslo může lišit od součtu dne v hlavním okně, které počítá celou délku každého záznamu dne, i toho naplánovaného na později. Zeleně se čas ukazuje, když přibývá, tedy když běží práce nebo probíhá schůzka. O půlnoci se dnešní čas sám vynuluje.

### Návrhy (tlačítka)

Tlačítko **Suggestions** přepne celé zařízení na profil WorkTracker a načte dnešní návrhy ze všech zapnutých pluginů návrhů. Jsou to tytéž návrhy jako v [panelu návrhů](../user-guide.md#panel-návrhů) v aplikaci, které si aplikace pamatuje 5 minut.

| Tlačítko | Co ukazuje | Stisk |
|----------|------------|-------|
| **Suggestion** | Čas události nebo ticket a pod ním název, běžící práce zeleně, skončená událost ztlumeně | Událost vloží s jejím časem od–do, ticket spustí od aktuálního času, už běžící práci zastaví. Pak se vrátí na předchozí profil. |
| **Next suggestions** | Stránku, zdroje, které selhaly, a `Loading`, `None` nebo `Failed` | Další stránka, po poslední zase první |
| **Close suggestions** | Šipku zpět | Vrátí se na předchozí profil, nic nespustí |

Seznam je společný pro všechny pluginy: nejdřív události, které ještě neskončily, podle času, potom skončené události od nejnovější a nakonec položky bez času v pořadí pluginů. Ticket, popis a časy se berou z návrhu stejně jako v aplikaci a běžící práce začatá před událostí skončí na jejím začátku. Pokud by vložení změnilo jiné záznamy, aplikace se v dialogu ptá, tady se nemá kde zeptat: tlačítko ukáže varování, nic se nezmění a událost je potřeba vložit v aplikaci. Velikost stránky se řídí počtem tlačítek **Suggestion** v profilu a pořadí jejich pozicí, po řádcích zleva doprava. Vyhledávat na Stream Decku nejde.

### Oblíbené (tlačítka)

Tlačítko **Favorites** přepne celé zařízení na profil WorkTracker Favorites a načte oblíbené položky z Nastavení v tamním pořadí. Seznam se čte při každém otevření profilu, změna v Nastavení se tedy na už otevřeném profilu neprojeví.

| Tlačítko | Co ukazuje | Stisk |
|----------|------------|-------|
| **Favorite** | Ticket, pokud ho položka má, a pod ním její název, běžící práce zeleně. Šablona má místo hvězdičky ikonu pera a za názvem tři tečky | Spustí práci s ticketem a popisem položky, už běžící práci zastaví. Šablona otevře v aplikaci dialog nového záznamu s předvyplněnými hodnotami. Pak se vrátí na předchozí profil. |
| **Next favorites** | Stránku a `Loading`, `None` nebo `Failed` | Další stránka, po poslední zase první |
| **Close favorites** | Šipku zpět | Vrátí se na předchozí profil, nic nespustí |

Na rozdíl od menu ikony v oznamovací oblasti stisk už běžící položku zastaví, stejně jako u návrhů. Za běžící se položka považuje, když se shoduje ticket i popis práce, šablona nikdy. Za běžící práci se u návrhů i oblíbených bere i právě probíhající záznam s pevným časem, stisk ho ukončí teď. Dialog se otevře jako z ikony v oznamovací oblasti, a pokud už je otevřený, jen se přenese dopředu a zůstanou v něm jeho hodnoty.

Vývoj doplňku a protokol mezi oběma částmi popisuje [README doplňku](../../streamdeck-plugin/README.md).
