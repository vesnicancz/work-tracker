# macOS nativní vzhled

**Stav:** F12 (dialogy), F13 (stavy hlavního okna) a F14 (klávesové zkratky, v rozsahu rozhodnutém 2026-12-14, viz tamtéž) dodané 2026-12-14. F9 (ostatní záložky Nastavení) a F10 (ikona aplikace) přidány 2026-12-10, zatím nedodané. Ikona: koncept A (stopky) potvrzen 2026-12-14, jeden znak pro všechny systémy; ikona v menu baru a v oznamovací oblasti má při běžící práci tečku vpravo dole, v klidu nic. F7 (denní cíl v přehledu dne) a F8 (návrhy práce) přidány 2026-12-10. Rozhodnutí R1–R5 potvrzena 2026-12-09, dialog odeslání (F6) přidán 2026-12-10 a jeho rozhodnutí R6 a R7 potvrzena tentýž den. Všechny části *Pořadí dodávky* (viz [windows-redesign.md](windows-redesign.md)) jsou dodané (2026-12-10). Petr odložil: znění Pomodora v panelu z menu baru, kulaté tlačítko stop a akcentový hover v panelu a zvýraznění položky menu baru, dokud je její panel otevřený. Mechanismus tokenů a stylů popisuje tamtéž sekce *Mechanismus vzhledu*. Odkazy do kódu ověř proti aktuálnímu stavu.

Vizuální návrh je na canvasu (soukromý, otevře ho jen Petr): https://claude.ai/artifact/7H7qgBVZef2dpZu3MNn7rk. Pro implementaci máš v [`macos-redesign/`](macos-redesign/) totéž ve dvou podobách:

- `screenshots/*.png` — obrazovky 1:1 (window 1100×720 na tapetě). Na ty se dívej jako první.
- `prototype/*.dc.html` — zdroj návrhu (HTML s inline styly). Samostatně se nevykreslí, ale jsou v něm přesné rozměry, barvy a texty. Hodnoty barev pro světlou a tmavou variantu jsou na konci souboru v `renderVals()` (objekty `L` a `D`).

| Soubor | Obrazovka |
|---|---|
| `Main.png`, `Main-Dark.png` | Hlavní okno |
| `MenuBar.png`, `MenuBar-Dark.png` | Panel z ikony v menu baru |
| `Sheet-Dark.png` | Úprava záznamu jako sheet |
| `Settings.png`, `Settings-Dark.png` | Okno Nastavení |
| `Submit.png`, `Submit-Dark.png` | Odeslání worklogů, časový režim, jeden den |
| `Submit-Agg.png`, `Submit-Agg-Dark.png` | Odeslání worklogů, agregovaný režim, celý týden |
| `Goal.png`, `Goal-Dark.png` | Denní cíl v přehledu dne, ještě nesplněný (17:12, zbývá 18 min) |
| `Goal-Done.png`, `Goal-Done-Dark.png` | Denní cíl splněný, přesčas (17:55, +25 min) |
| `Sugg.png`, `Sugg-Dark.png` | Návrhy práce v popoveru, kalendář / Jira s hledáním |
| `Settings-Fav.png`, `Settings-Fav-Dark.png` | Nastavení → Oblíbené, úprava šablony |
| `Settings-Pomo.png`, `Settings-Pomo-Dark.png` | Nastavení → Pomodoro s náhledem cyklu |
| `Settings-Plug.png` | Nastavení → Pluginy, Tempo s výsledkem testu připojení |
| `Settings-Plug-Dark.png` | Nastavení → Pluginy, MCP Server s údaji pro připojení |
| `Settings-About.png`, `Settings-About-Dark.png` | Nastavení → O aplikaci |
| `Icon.png` | Ikona aplikace, Dock a menu bar |
| `Dialogs.png`, `Dialogs-Dark.png` | Dialogy: překryv časů, potvrzení smazání, databáze není dostupná, chyba |
| `States-Empty.png`, `States-Empty-Dark.png` | Hlavní okno: dnešek bez záznamů, nic neběží |
| `States-Calendar.png`, `States-Calendar-Dark.png` | Hlavní okno: otevřený kalendář |
| `States-Loading.png` | Hlavní okno: načítání |
| `Settings-Keys.png`, `Settings-Keys-Dark.png` | Nastavení → Zkratky |
| `MenuBar-Day.png`, `MenuBar-Day-Dark.png` | Panel z menu baru s časovou osou dne (F15) |
| `MenuBar-Idle.png`, `MenuBar-Idle-Dark.png` | Panel z menu baru, nic neběží, s časovou osou dne (F15) |

## Proč

Petr přechází z Windows na Mac. WorkTracker na macOS před redesignem vypadal jako Windows aplikace s vlastním titlebarem a jedenácti barevnými motivy. Cíl je, aby na MacBooku působil jako nativní aplikace: průsvitný sidebar, sjednocený toolbar, systémové písmo a barvy, chování ovládacích prvků jako v macOS. Windows má sesterský plán [windows-redesign.md](windows-redesign.md) se stejným obsahem a stejnými novými funkcemi; Linux přebírá vzhled Windows.

## Principy

- **Převzít principy, ne kostým.** Materiály (vibrancy), hierarchie písma, systémové barvy, rozestupy a chování. Žádné kreslené imitace systémových prvků tam, kde je dá OS nativně (traffic lights, menu bar, systémové menu).
- **Platforma přes tokeny a styly.** macOS má vlastní `Resources/Platforms/MacOS/Tokens.axaml` a `Styles.axaml`; views jsou sdílené s Windows. Větvení podle `OperatingSystem.IsMacOS()` jen pro nativní interop.
- **Systémové písmo, nebalit SF Pro.** SF Pro se nesmí distribuovat s aplikací. Na macOS je `$Default` systémové písmo, takže `FontFamilyBody` pro macOS motiv bude `$Default` (ne Inter). Mono pro tickety: `SF Mono` systémovým jménem `.AppleSystemUIFontMonospaced` (jako `.AppleSystemUIFont` u těla), za ním `SF Mono`, Menlo a stávající JetBrains Mono. *Zjištění:* samotné jméno `SF Mono` systém obvykle nezná (písmo leží v Terminalu a Xcode), tickety tak padaly na Menlo, které nemá SemiBold.
- **Čísla tabulková.** Časovače, časy a trvání mají číslice stejné šířky (`FontFeatures="+tnum"`), ne monospace písmo.
- **ViewModely beze změny pravidel.** Nová data pro UI (součty podle projektu, segmenty časové osy) počítá ViewModel jako čistá data, ne Avalonia typy (hlídá to `WorkTracker.Architecture.Tests`).

## Rozhodnutí (potvrzeno 2026-12-09)

U R5 a R3c je tím schválený i nativní interop pro vlastní `NSStatusItem`; spike F0 určí jen, jak ho napsat.

| | Téma | Návrh | Před redesignem |
|---|---|---|---|
| [x] R1 | Nastavení bez Uložit/Zrušit | Na macOS se každá změna v Nastavení projeví a uloží hned (standard macOS). Tlačítka zmizí, `RevertPreview` se na macOS nepoužije. | Změny se ukládají tlačítkem ULOŽIT, motiv a jazyk mají náhled s vrácením. |
| [x] R2 | Motivy na macOS | Na macOS jen *Automaticky / Světlý / Tmavý* a barva zvýraznění *Podle systému* nebo jedna z 8 barev. Jedenáct motivů je zrušeno na všech platformách. | 11 motivů, „Sledovat systém“ s volbou motivu pro den a noc. |
| [x] R3a | Oblíbené v sidebaru | Seznam oblíbených v levém panelu hlavního okna (klik = start, šablona = otevře sheet). | Oblíbené jsou jen v tray menu. |
| [x] R3b | Přehled dne | Pruh nad tabulkou: celkový čas, součty podle prefixu ticketu (`DEMO`, `CORE`, bez ticketu) a časová osa 8–18 s čárou aktuálního času. | Jen karta „Dnes“ s celkovým časem. |
| [x] R3c | Čas v menu baru | Vedle ikony v menu baru text s uběhlým časem běžícího záznamu (`0:42`). | Jen ikona se dvěma stavy. |
| [x] R4 | Úprava záznamu jako sheet | Dialog úpravy/vytvoření se na macOS otevře jako sheet připojený k hlavnímu oknu (viz F3). | Samostatné modální okno. |
| [x] R5 | Panel z menu baru | Klik na ikonu v menu baru otevře vlastní panel (běžící práce, rychlý start, oblíbené, „Pokračovat“, Pomodoro, položky menu). Viz F4, má technické riziko. | `NativeMenu` kontextové menu. |

## Rozhodnutí k dialogu odeslání (potvrzeno 2026-12-10)

Platí pro macOS i Windows. U R6 je upřesněno: plugin neoznamuje jen ticket, ale výčet povinných polí záznamu (`RequiredFields`, dnes jen ticket), a záznam bez povinného pole odmítne už aplikační vrstva, stejně pro GUI, CLI i vzdálené ovládání; plugin si svou kontrolu nechává. Ticket vyžaduje jen Tempo, Goran G3 ne.

| | Téma | Návrh | Dnes |
|---|---|---|---|
| [x] R6 | Záznamy bez ticketu předem | Když vybraný plugin ticket vyžaduje (Tempo ano, GoranG3 podle toho, co umí), označí dialog řádky bez ticketu už v náhledu jako chybné a nevybrané, s textem „Bez ticketu“ / polem „Doplň ticket“. Plugin to oznámí novou vlastností v `Plugin.Abstractions` (např. `RequiresTicket` vedle `SupportedModes`), výchozí `false`, Atlassian/Tempo `true`. Doplněním ticketu chyba zmizí a řádek jde vybrat. | Řádky bez ticketu jsou vybrané, chyba přijde až od pluginu při odeslání. |
| [x] R7 | Počet sloučených záznamů | V agregovaném režimu sloupec *Záznamů* („3×“). `PluginBasedWorklogSubmissionService.Aggregate` doplní do `WorklogDto` nový `EntryCount` (v časovém režimu 1), náhled ho zobrazí. Jediná změna v Application pro F6. | Agregovaný řádek neukazuje, kolik záznamů v něm je. |

## Ikony (potvrzeno 2026-12-09)

Platí pro macOS i Windows. **Sada ikon je [Lucide](https://lucide.dev)** (licence ISC) místo Material Symbols Outlined. Material Symbols mají i ve statickém řezu 300 hranaté konce, vyplněné detaily a víc vzduchu v rámečku, takže působí těžší než návrh; Lucide je kreslené stejně jako návrh (Feather styl). Srovnání všech ikon: [`macos-redesign/lucide-vs-material.png`](macos-redesign/lucide-vs-material.png).

- **API zůstává:** `<wt:Icon Symbol="…" Size="…" />` a logické názvy v registru se nemění, mění se jen to, co registr kreslí.
- **Kresba:** SVG cesty z Lucide v mřížce 24 vykreslené jako stroke barvou `Foreground`, `StrokeLineCap=Round`, `StrokeLineJoin=Round`, tloušťka **1,75** v mřížce 24 (škáluje se se `Size`). Tloušťka 2 v 16 px slévá detaily, nepoužívat.
- **Plné tvary:** `play`, `stop` a `skip-next` mají variantu s výplní (cesta z Lucide vykreslená jako fill) pro tlačítka Zastavit/Spustit a akce v řádku. Vlastnost `Filled` tím přestává sahat po Material Design Icons.
- **Zdroj:** cesty převzít z balíčku `lucide-static` (verze, se kterou bylo dělané srovnání: 1.89.0), ne překreslovat. Verzi zapsat do NOTICE.
- **Licence:** `Lucide-LICENSE.txt` (ISC) vedle zdroje, stejně jako dnes u Material Symbols. Font `MaterialSymbolsOutlined.ttf` a jeho LICENSE/NOTICE se odstraní, až ho nic nepoužívá.
- **Tray menu:** `TrayIconService.RenderMenuIcon` dnes kreslí barevné `MaterialIconKind`. Převeď na stejné Lucide ikony, monochromatické (na macOS jako template obrázky). Pak jde z projektu odstranit i balíček `Material.Icons.Avalonia` a `MaterialIconStyles` z `App.axaml`.
- **Ikony nové v návrhu**, které registr zatím nemá, přidej jako nové logické názvy se stejnými pravidly (např. `panel-left` pro skrytí sidebaru).

| `wt:Icon` | Lucide | | `wt:Icon` | Lucide |
|---|---|---|---|---|
| `app` | `clock` | | `timer` | `timer` |
| `play` | `play` (fill) | | `extension` | `puzzle` |
| `stop` | `square` (fill) | | `info` | `info` |
| `skip-next` | `skip-forward` (fill) | | `window` | `app-window` |
| `cloud-upload` | `cloud-upload` | | `power` | `power` |
| `settings` | `settings` | | `tray` | `panel-bottom` |
| `refresh` | `rotate-cw` | | `notifications` | `bell` |
| `lightbulb` | `lightbulb` | | `contrast` | `sun-moon` |
| `plus` | `plus` | | `palette` | `palette` |
| `chevron-left` | `chevron-left` | | `translate` | `languages` |
| `chevron-right` | `chevron-right` | | `work` | `briefcase` |
| `chevron-down` | `chevron-down` | | `coffee` | `coffee` |
| `calendar` | `calendar` | | `weekend` | `sofa` |
| `star` | `star` | | `repeat` | `repeat` |
| `return` | `corner-down-left` | | `play-circle` | `circle-play` |
| `edit` | `pencil-line` | | `stop-circle` | `circle-stop` |
| `delete` | `trash` | | `label` | `tag` |
| `arrow-up` | `arrow-up` | | `tag` | `hash` |
| `arrow-down` | `arrow-down` | | `notes` | `text-align-start` |

Hotovo, když žádný `wt:Icon` nekreslí z Material Symbols ani MDI, ikony v 16 px odpovídají srovnávacímu obrázku a `dotnet build` / `dotnet test` jsou zelené.

## Tokeny

Barvy převzaté ze systémových barev macOS (Light / Dark). Žijí v `Resources/Platforms/MacOS/Tokens.axaml`; klíč přidaný tam musí dostat i Windows soubor. Sloupec *Stávající klíč* vznikl nad starým kontraktem: `TextBright` a `TextMuted` splynuly s `TextPrimary` a `TextSecondary`, `AccentBlue` je `Accent`. Klíče, které zatím nic nepoužívá, přidej až s prvním použitím.

| Význam | Stávající klíč | Light | Dark |
|---|---|---|---|
| Pozadí obsahu | `AppBackground` | `#FFFFFF` | `#1E1E21` |
| Sidebar (přes vibrancy) | `SidebarBackground` | `#ECECF2` @ 70 % | `#28282E` @ 64 % |
| Karta v sidebaru | `CardBackground` / `CardBorder` | `#FFFFFF` @ 80 % / `#000` @ 6 % | `#FFF` @ 7 % / `#FFF` @ 10 % |
| Text | `TextPrimary`, `TextBright` | `#1D1D1F` | `#F5F5F7` |
| Sekundární text | `TextSecondary`, `TextMuted` | `#6E6E73` (sidebar `#5C5C63`) | `#A1A1A6` (sidebar `#A8A8AE`) |
| Oddělovač | `SeparatorColor` | `#000` @ 9 % | `#FFF` @ 9 % |
| Střídavý řádek | nový `RowAlternateBackground` | `#F5F5F7` | `#FFF` @ 4 % |
| Vybraný řádek | `RowSelectedBackground` | `#0064E1`, text bílý | `#0059D1`, text bílý |
| Běžící řádek | nový `RowRunningBackground` | `#34C759` @ 10 % | `#30D158` @ 9 % |
| Akcent (výplně) | `AccentBlue` | `#007AFF` | `#0A84FF` |
| Akcent (text, tickety) | nový `AccentText` | `#0062C4` | `#5AAAFF` |
| Ticket CORE (indigo) a další projekty | `CategoryText2`–`CategoryText6`, odvozuje `AppearanceService` z `CategoryFill2`–`CategoryFill6` (kontrast 4,5:1 jako `AccentText`) | — | — |
| Zelená / text | `SuccessGreen` / nový `SuccessText` | `#34C759` / `#1F7A35` | `#30D158` / `#4BE07A` |
| Červená / tint | `DangerRed` / nový `DangerTint` | `#C70013` / `#FF3B30` @ 12 % | `#FF7B72` / `#FF453A` @ 18 % |
| Pomodoro práce | `PomodoroWorkForeground` | `#FF9500` (text `#B83000`) | `#FF9F0A` (text `#FFB340`) |
| Sklo toolbaru | nový `ToolbarGlassBackground` / `…Border` | `#FFF` @ 92 % / `#000` @ 8 % | `#FFF` @ 8 % / `#FFF` @ 12 % |
| Pole | `InputBackground` / `InputBorder` | `#FFF` @ 85 % / `#000` @ 12 % | `#000` @ 25 % / `#FFF` @ 14 % |
| Oblíbená hvězda | nový `FavoriteStar` | `#F5B400` | `#FFD60A` |

Akcent podle systému se bere z `PlatformSettings.GetColorValues().AccentColor1` (ověř v F0 na Macu) a reaguje na `ColorValuesChanged`; odvozené barvy počítá `AccentPalette`.

Geometrie: rohy karet 12, polí a řádků 7–8, kapslí v toolbaru výška 30 / poloměr 15, sheetu 16. Písmo: tělo 13, titulky sekcí v sidebaru 11 bold sekundární (ne verzálky), titulek okna 15 semibold + podtitulek 11, časovač v sidebaru 36 semibold, celkový čas 24 semibold.

## Fáze

### F0 — Spike (bez merge do masteru)

Ověř v Avalonii 12.2 na macOS, než začneš stylovat. Výsledek zapiš sem do sekce *Zjištění*.

1. **Vibrancy jen pod sidebarem.** `TransparencyLevelHint="AcrylicBlur"` na okně, sidebar s průsvitným pozadím, obsah vpravo neprůhledný `AppBackground`. Funguje rozmazání plochy pod oknem (behind-window, jako `NSVisualEffectView`)? Jak se chová v neaktivním okně a při „Snížit průhlednost“ v Přístupnosti?
2. **Výška titlebaru 52 px.** `ExtendClientAreaTitleBarHeightHint=52` — posunou se nativní traffic lights svisle na střed 52px lišty, nebo zůstanou nahoře? Pokud ne, zvaž titlebar 28 + sidebar začínající pod ním (traffic lights pak sedí v sidebaru jako ve Finderu i tak).
3. `FontFeatures="+tnum"` na `TextBlock` se systémovým písmem.
4. Systémová barva zvýraznění přes `PlatformSettings` a událost změny.
5. Sheet: má Avalonia 12 nativní sheet (`NSWindow beginSheet`)? Pokud ne, viz F3.
6. Menu bar: dá `TrayIcon` na macOS pozici ikony nebo událost kliku bez otevření `NativeMenu`? Viz F4.
7. Text vedle ikony v menu baru (R3c): jde přes Avalonia `TrayIcon` nastavit `NSStatusItem.button.title`, nebo jen ikonu?

### F1 — Tokeny a nativní rámeček

Společné s Windows, viz F1 ve [windows-redesign.md](windows-redesign.md). Bez změny layoutu.

### F2 — Hlavní okno

Podle `Main.png` / `Main-Dark.png`. Jedno sdílené `MainWindow` pro obě platformy; rozdíly řeší tokeny, styly platformy a několik částí, které se liší obsahem.

- **Okno:** nativní rámeček, `CanResize="False"` zůstává (1100×720). Sidebar 264 px přes celou výšku s vibrancy a pravou hranou 0,5 px `SeparatorColor`.
- **Sidebar shora:** řádek s traffic lights (52 px) a ikonou skrytí sidebaru (jen vizuál, funkce mimo rozsah) → karta *Běží* (tečka + „Běží od HH:mm“, časovač, ticket mono akcentem, popis, tlačítko *Zastavit* v červeném tintu přes celou šířku) → *Nová práce* (stávající `WorkInput`, Enter spouští, glyf ⏎ vpravo v poli) → *Pomodoro* (kruh 48 px s průběhem a zbývajícím časem uvnitř, fáze, „2/4 · do 17:26“, kulatá tlačítka přeskočit/zastavit) → (R3a) *Oblíbené* → mezera → *Odeslat worklogy…*, *Nastavení* s `⌘,`.
- Karta *Dnes* ze sidebaru zmizí; celkový čas se přesune do přehledu dne (R3b) a do stavového řádku.
- **Toolbar (52 px):** vlevo titulek „Záznamy práce“ a podtitulek s dlouhým datem zvoleného dne („Středa 9. prosince 2026“, podle jazyka aplikace). Vpravo kapsle `‹ Dnes ›` (předchozí den, dnes, další den), kapsle [kalendář (otevře výběr data), obnovit, návrhy (jen s pluginem návrhů)] a kulaté akcentové `+` (nový záznam). `CalendarDatePicker` jako pole v toolbaru zmizí; výběr data otevře flyout s kalendářem.
- **Tabulka:** bez svislých čar, bez vodorovných čar mezi řádky, střídavé pozadí řádků, řádky 30 px se zaoblením 7 na okrajích, hlavička 11 semibold sekundární s linkou pod ní. Sloupce: Ticket (mono, semibold, barva projektu z přehledu dne: akcent, indigo a další barvy palety, bez ticketu „—“ sekundárně), Popis (ořez s výpustkou), Začátek, Konec (běžící: „běží“ sekundárně), Trvání (zarovnané vpravo, formát `30 min` / `1 h 45 min`, běžící `H:MM:SS` zeleně semibold), akce (▶ ✎ 🗑 jen na řádku pod myší a na vybraném). Sloupec *Stav* zmizí, běžící záznam se pozná zeleným tintem řádku a tečkou u ticketu. Vybraný řádek: akcentová výplň, veškerý text bílý.
- **Stavový řádek (30 px):** vlevo „8 záznamů · 1 běží“, vpravo „Celkem 7 h 42 min“.
- Formát trvání v tabulce je nový a platí na všech platformách. Lokalizace „h“/„min“ přes `Strings.resx` a `Strings.cs.resx`.
- Toasty (`NotificationHost`) restyluj do skleněné pilulky dole uprostřed; logika beze změny.

### F3 — Dialogy

- **Úprava záznamu (R4)** podle `Sheet-Dark.png`: sheet 480 px u horního okraje okna nad oknem, které neztmavuje (viz revize níže). Titulek + jednořádková poznámka, seskupený formulář (Ticket mono, Popis 3 řádky, Začátek datum+čas, přepínač *Nastavit konec*, Konec datum+čas), dole vlevo dopočtené trvání, vpravo tlačítka *Zrušit* a akcentové *Uložit*. Validace a dialog překryvu beze změny.
  - Pokud F0 ukáže, že nativní sheet nejde: implementuj jako overlay uvnitř `MainWindow` (panel nad obsahem) a rozšiř `DialogService` tak, aby na macOS vracel výsledek přes `TaskCompletionSource` místo `ShowDialog`. Kontrakt `IDialogService` se nemění. Stejný host použije i ContentDialog na Windows (W4 v [windows-redesign.md](windows-redesign.md)), navrhni ho od začátku pro obě šablony. Z tray menu nebo globální zkratky, když je okno skryté, se okno nejdřív ukáže.
- **Nastavení** podle `Settings.png`: okno 640 px, nahoře titulek aktivní záložky a toolbar se záložkami jako ikony s popiskem (Obecné, Oblíbené, Pomodoro, Pluginy, O aplikaci), vybraná má podklad a akcentovou ikonu. Obsah jako seskupený formulář (sekce s titulkem 11 bold, skupiny se zaoblením 10, řádek popisek vlevo / ovládací prvek vpravo, přepínače místo checkboxů, pop-up místo comboboxu, segment *Automaticky / Světlý / Tmavý*). Ostatní záložky ve stejném stylu podle obsahu. Tlačítka Uložit/Zrušit mizí (R1).
- `MessageBoxWindow` převeď jen na nové tokeny a nativní rámeček, bez změny layoutu. Dialog odeslání worklogů má vlastní návrh (F6), návrhy práce taky (F8, `SuggestionsWindow` jako okno zaniká).
- **Revize jednotného vzhledu (2026-12-15):**
  - *Rozhodnutí:* tlačítka dialogů a Nastavení mají jeden tvar, výška 24 a zaoblení 6 jako macOS do verze Sequoia, padding 0/12 (jeden styl `Button.dialogButton` a `settingButton` v `Platforms/MacOS/Styles.axaml`). Kapsle 30/15 u úpravy záznamu, překryvu a odeslání a 24/12 u licencí zanikly; kapsle v toolbaru zůstávají.
  - *Rozhodnutí:* sheet okno neztmavuje, stejně jako nativní sheet: `DialogSmoke` i `WideDialogSmoke` jsou průhledné, vrstva pod sheetem jen zachytává vstup.
  - *Rozhodnutí:* zaměřené textové pole vypadá všude stejně: okraj 1 px `InputBorder` a kolem něj prstenec akcentu @ 45 % široký 3 px, ať fokus přišel z klávesnice, nebo kliknutím. Platí pro pole formulářů, pluginů, hledání v návrzích, buňky odeslání, rychlý start i číslo Pomodora; dřívější varianty (akcentový okraj Fluent tématu, linka 0,5 px u pluginů, samostatný `Border.focusRing` u hledání) zanikly. Prstenec je `BoxShadow` okraje v šabloně pole z prostředku `InputFocusRing`, který odvozuje `AppearanceService` z akcentu. *Zjištění:* `TextBox` a jeho `DataValidationErrors` ořezávají na své hranice, styl jim to vypíná; stejně číselníku Pomodora a formuláři pluginu (`ItemsControl.pluginForm`), kde pole sahají k pravému okraji.

### F4 — Panel z menu baru (R5)

Podle `MenuBar.png`. Panel 340 px, skleněný (vibrancy), zaoblení 14: běžící práce s kulatým stop tlačítkem → rychlý start → *Oblíbené* → *Pokračovat* (poslední 2–3 dokončené záznamy s jiným ticketem než běžící, klik = `StartWorkFromHistory`) → Pomodoro → položky *Nový záznam… ⌃⇧W*, *Odeslat worklogy…*, *Otevřít WorkTracker*, *Nastavení… ⌘,*, *Ukončit WorkTracker ⌘Q*.

**Riziko:** Avalonia `TrayIcon` umí jen `NativeMenu`. Vlastní panel znamená bezokrajové okno umístěné pod ikonou, a k tomu je potřeba pozice `NSStatusItem` (nativní interop jako dnešní `Services/MacOS/CarbonHotKey.cs`). Interop je schválený. Dokud nebude hotový, zůstává na macOS `NativeMenu`.

### F5 — Nové funkce (R3)

Data pro přehled dne počítá `MainViewModel` (nebo nový malý helper v `Helpers/`) z `WorkEntries`: součty podle prefixu ticketu (`^([A-Za-z0-9]+)-`), bez ticketu zvlášť, a segmenty `(začátek, konec, kategorie)` jako podíl rozsahu dne. Rozsah osy 8–18, rozšíří se na celé hodiny, když záznamy začínají dřív nebo končí později. Barva kategorie: první projekt akcent, druhý indigo, další z pevné palety, bez ticketu šedá, běžící zelená. Unit testy na výpočet (hranice dne, překryv půlnoci, běžící záznam, prázdný den).

### F6 — Dialog odeslání worklogů

Podle `Submit.png` / `Submit-Dark.png` (časový režim, jeden den) a `Submit-Agg.png` / `Submit-Agg-Dark.png` (agregovaný režim, celý týden). Windows má vlastní vzhled ve stejném rozsahu, viz F6 ve [windows-redesign.md](windows-redesign.md); `SubmitWorklogViewModel` a jeho logika jsou společné.

- **Forma:** sheet 840 px nad hlavním oknem, které neztmavuje (revize u F3), zaoblení 16, padding 20. Používá stejný dialogový host jako úprava záznamu (R4), takže z menu baru nebo tray se nejdřív ukáže hlavní okno. Výška podle obsahu; dlouhý týden se posouvá uvnitř tabulky, sheet nepřesáhne okno.
- **Záhlaví:** „Odeslat worklogy“ 15 semibold a pod tím 12 sekundárně. Časový režim: „Úpravy tady jdou jen do cílového systému, záznamy v aplikaci se nezmění.“ Agregovaný: „Stejný ticket a popis se za každý den sečte do jednoho worklogu. Úpravy jdou jen do cílového systému.“
- **Řádek voleb:** pop-up s datem (den: „St 9. 12. 2026“, týden: „Týden 7.–13. 12.“) a ikonou `calendar`; přepínač *Celý týden*; segment *Časový / Agregovaný* (režim, který plugin neumí, je zašedlý jako dnes); vpravo „Odeslat do“ a pop-up s pluginem (`chevrons-up-down`).
- **Tabulka** ve skupině (pozadí `AppBackground`, zaoblení 10, linka 0,5 px), bez svislých i vodorovných čar, střídavé řádky se zaoblením 7. Sloupce:
  - Časový režim: checkbox 14 px (akcentový se zatržením), Ticket (mono semibold, barva podle prefixu jako v hlavním okně), Popis (výpustka), Začátek, Konec, Trvání vpravo. Řádek 32.
  - Agregovaný režim: checkbox, Ticket, Popis, *Záznamů* (vpravo, „3×“; „1×“ sekundárně) (R7), Trvání vpravo a editovatelné. Řádek 30. Začátek a Konec nejsou.
  - Celý týden: nad každým dnem nadpis 12 semibold („Úterý 8. prosince“) a vpravo „vybráno 7 h 15 min“ (součet vybraných řádků toho dne, s upravenými hodnotami). Dnešní položky `IsDateHeader`.
  - **Editace:** buňky jsou text, klik do Ticketu, Popisu, Začátku, Konce nebo (agregovaně) Trvání z nich udělá pole s focus ringem akcentu (ukázka u `DEMO-151`). Enter potvrdí úpravu, ne odeslání; Esc v poli úpravu zahodí. Trvání přijímá formáty jako dnes (`H:MM`, `Xh Ym`, `Xh`, `Ym`, minuty) a součty se přepočítají hned.
  - **Nevybraný řádek:** text v barvě `TextTertiary` (nový token, `#737378` světlý / `#94949A` tmavý, kontrast ≥4,5:1), ne průhledností. Dnešní `BoolToOpacityConverter` snižuje kontrast pod hranici, tady ho nepoužívej.
  - **Chyba řádku:** v buňce, které se týká, ikona `triangle-alert` a krátký text v `WarningText` (návrh: `#A05A00` / `#FFB340`, pokud se od stávající hodnoty liší, ověř kontrast), celé znění v tooltipu (`ErrorMessage`). Ukázka „⚠ Bez ticketu“ je případ R6; chyby z odeslání vypadají stejně a ukážou se u Ticketu, pokud plugin neřekne jinak.
- **Patička:** vlevo *Obnovit původní* (`rotate-ccw`, bez pozadí) a stav, např. „5 ze 7 vybráno · 2 bez ticketu“ (`StatusMessage`, počet chybných jen když nějaké jsou); vpravo „Celkem **5 h 45 min**“ (vybrané řádky, s úpravami), tlačítko *Zavřít* a akcentové tlačítko s `cloud-upload` a počtem: časový režim „Odeslat 5 záznamů“, agregovaný „Odeslat 8 worklogů“ (správné tvary čísla přes lokalizaci, i v angličtině).
- **Stavy, které návrh nekreslí, drž v tomto stylu:** načítání (místo tabulky malý indeterminate indikátor a „Načítání náhledu…“), odesílání (primární tlačítko ukazuje průběh a „Odesílání…“, ostatní ovládání je neaktivní), částečné selhání (neúspěšné řádky v chybovém stavu výše, primární tlačítko *Odeslat jen neúspěšné*, sekundární *Odeslat vše znovu* jako dnes), prázdný den („Na tento den nejsou žádné záznamy“ uprostřed tabulky, Odeslat neaktivní).
- **Klávesnice:** Tab prochází volby, tabulku a patičku; mezerník přepne checkbox na řádku s fokusem; Esc mimo pole zavře sheet. Klik a dvojklik na hlavičku sloupce s checkboxem fungují jako dnes (invertovat / vybrat vše).

U pluginu, který ticket nevyžaduje, zůstávají řádky bez ticketu vybrané a mají Ticket „—“ sekundárně.

### F7 — Denní cíl v přehledu dne

Podle `Goal.png` / `Goal-Dark.png` (cíl ještě nesplněný) a `Goal-Done.png` / `Goal-Done-Dark.png` (splněný, přesčas). Nastavení už existuje (`ApplicationSettings.DailyTargetHours`, `WorkTarget`, #240); F7 je jeho zobrazení v hlavním okně. Platí pro obě platformy, Windows liší jen tokeny a velikosti (viz F7 ve [windows-redesign.md](windows-redesign.md)).

- **Data:** počítá helper vedle `DayOverview` jako čistá data (žádné Avalonia typy), z položek zvoleného dne a cíle z nastavení. Do odpracovaného času se počítá i běžící záznam (aktualizuje se s časovačem) a záznamy bez ticketu. Výstup: odpracováno, cíl, zbývá / přesčas, čas splnění (skutečný, nebo odhad: teď + zbývá, jen když dnes něco běží), poměr pro lištu a pozice značky na ose.
- **Řádek celkového času:** velké „7 h 42 min“, vedle sekundárně „z 8 h“ (cíl ve stejném formátu jako trvání).
  - *Nesplněno:* lišta průběhu (96×6 px, zaoblení 3, pozadí `TimelineTrack`, výplň akcent) a text „zbývá **18 min** · cíl kolem 17:30“. Část „cíl kolem“ jen pro dnešek s běžící prací; jinak jen „zbývá …“.
  - *Splněno:* místo lišty štítek se zatržítkem „Splněno v 17:30“ (výška 22, plně zaoblený, pozadí nový token `AccentTint`, text `AccentText`) a vedle jantarově „+25 min přesčas“ (nový token `OvertimeText`). Bez přesčasu jen štítek.
- **Legenda projektů** se přesouvá z řádku celkového času do řádku nad osou (vlevo), tam je místo. Vpravo nad osou v místě cíle popisek „cíl 8 h“ (10 px, bold, `AccentText`).
- **Časová osa:**
  - Svislá čára cíle 2 px v akcentu, přesahuje osu o 6 px nahoru i dolů, v čase splnění (skutečném nebo odhadovaném). Když cíl není splněný a nic neběží, čára ani popisek nejsou.
  - *Nesplněno s běžící prací:* od čáry „teď“ k čáře cíle přerušovaný obrys 1,5 px v akcentu (zbývající práce).
  - *Přesčas:* část segmentů za čarou cíle má výplň nový token `OvertimeFill` místo své barvy (u běžícího záznamu tedy zelená do cíle, jantarová za ním).
  - Rozsah osy z nastavení (`TimelineRange`, #236); čára cíle ho rozšíří stejně jako záznamy.
- **Barvy:** zelená zůstává jen pro běžící práci. Nové tokeny v obou `Tokens.axaml`: `AccentTint` (`#007AFF` @ 12 % / `#0A84FF` @ 22 %), `OvertimeFill` (`#FF9500` / `#FF9F0A`), `OvertimeText` (`#B83000` / `#FFB340`, kontrast ověř ≥4,5:1 na pozadí přehledu).
- **Jiné dny než dnes:** minulé dny ukazují „z 8 h“ a buď štítek „Splněno v …“, nebo sekundárně „chybělo 45 min“, bez odhadu a bez přerušovaného obrysu. Budoucí dny cíl neukazují.
- **Upřesnění (potvrzeno 2026-12-10):**
  - Den bez záznamů cíl neukazuje vůbec (ani „z 8 h“, ani „chybělo …“), ať je minulý, nebo dnešní.
  - Zobrazení cíle jde vypnout přepínačem v Nastavení → Obecné → Práce (výchozí zapnuto). Vypnutý cíl se v hlavním okně neukazuje; hodnota cíle zůstává a externí ovladače (Stream Deck, MCP) ji dostávají dál.
  - Barvy `AccentTint`, čáry cíle a přerušovaného obrysu se odvozují ze zvolené barvy zvýraznění (`AppearanceService`), uvedené hodnoty platí pro výchozí modrou.
  - Když odhad splnění (teď + zbývá) vyjde na další den, čára cíle, popisek ani „cíl kolem“ se neukazují, zůstane jen „zbývá …“.
- **Stavový řádek** dole zůstává beze změny („Celkem …“).
- **Testy:** výpočet (nesplněno, přesně splněno, přesčas, běžící záznam přes cíl, prázdný den, cíl 0,5 h a 24 h, den s přechodem přes půlnoc) a pozice značky vůči rozsahu osy.
- **Zjištění (implementace):** cíl počítá `DayOverview.Build(…, target)` do `DayOverview.Goal` (`DayGoal`); vypnutý přepínač předá `null` a přehled je jako bez cíle. Odpracováno je `Total` bez částí záznamů, které jsou ještě před námi (každý záznam se počítá jen do teď), takže cíl se nikdy nesplní v okamžiku, který ještě nenastal; překryvy se počítají dvakrát. Liší-li se to od `Total`, je místo „z 8 h“ „2 h 00 min z 8 h“. Čas splnění je okamžik, kdy součet běžících záznamů ořezaných na den cíl dosáhl, zaokrouhlený na minuty stejně jako „cíl kolem“. Když ho dosáhne jen část záznamu za půlnocí, platí za splněný v 24:00 (štítek „Splněno v 0:00“). Den, ve kterém ještě běží záznam (přes půlnoc), ukazuje „zbývá …“ bez odhadu, ne „chybělo …“. Popisek „cíl 8 h“ se vynechá, když by zasahoval do legendy (`DayTimeline.HeaderInset`). Zbývající práce má přerušované jen horní a dolní hrany; zaoblení lišty průběhu je token `GoalBarCornerRadius` (polovina výšky). Lišta průběhu je i u nesplněného minulého dne (vedle „chybělo …“). „dnes“ vedle celkového času zůstává, jen když se cíl neukazuje. `AccentText` se teď odvozuje tak, aby měl 4,5:1 i na `AccentTint` přes kartu a střídavý řádek, proto je o odstín tmavší (světlý) / světlejší (tmavý) než dřív, např. `#0061CD` místo `#0070EB` na macOS. Ověřeno jen headless rendery, ne na Macu.

### F8 — Návrhy práce

Podle `Sugg.png` (kalendář) a `Sugg-Dark.png` (Jira s hledáním). Místo samostatného okna `SuggestionsWindow` se návrhy otevřou v **popoveru** u tlačítka se žárovkou v toolbaru. Windows má flyout ve stejném rozsahu (F8 ve [windows-redesign.md](windows-redesign.md)); `SuggestionsViewModel` a jeho logika jsou společné.

- **Forma:** popover 390 px se šipkou mířící na střed tlačítka, sklo (stejný materiál jako panel z menu baru), zaoblení 12, padding 12/10. Tlačítko se žárovkou má po dobu otevření stisknutý stav (výplň jako hover, zaoblení kapsle). Zavře ho klik mimo, `Esc` a výběr položky. Výška podle obsahu, seznam se posouvá nejvýš po 8 řádcích.
- **Záhlaví:** „Návrhy“ (13 semibold) a krátké datum zvoleného dne sekundárně („St 9. 12.“), vpravo tlačítko Obnovit (`rotate-cw`). Při načítání se ikona nahradí malým indikátorem.
- **Zdroje jako záložky:** segmentový přepínač přes celou šířku, segment = plugin (ikona z `IconHint`, název, počet sekundárně). Nahrazuje akordeon; `LastExpandedSuggestionPluginId` dál pamatuje naposledy otevřený zdroj. S jediným pluginem přepínač není. `IsSearching` ukazuje indikátor v poli hledání, ne v záložce.
- **Hledání** jen u pluginů se `SupportsSearch`: pole 28 px, lupa vlevo, křížek pro vymazání vpravo, fokus akcentovým prstencem. Prodleva 300 ms a minimum 3 znaky beze změny.
- **Řádky** 34 px, zaoblení 6: vlevo sloupec 96 px (u kalendáře čas `08:30–09:00` sekundárně s číslicemi stejné šířky, u Jiry klíč monospace semibold v barvě projektu jako v tabulce), vpravo název s výpustkou. Dnešní události, které už skončily, mají text v `TextTertiary`, dokud nejsou vybrané nebo pod myší (potvrzeno 2026-12-10: ne průhlednost, ta nesplní kontrast 4,5:1).
- **Klávesnice (nové):** po otevření má fokus pole hledání, nebo seznam, když pole není. `↑`/`↓` posouvá výběr (i z pole hledání), `Enter` vybere, `←`/`→` v seznamu přepíná zdroj. Vybraný řádek: akcentová výplň, bílý text a vpravo `corner-down-left`. Najetí myší výběr přesune.
- **Výběr** (klik nebo `Enter`) popover zavře a zavolá stávající `SelectCommand`: otevře se úprava záznamu s předvyplněným ticketem, popisem a časy.
- **Patička:** linka a 11 px sekundárně „Klik nebo Enter otevře nový záznam s předvyplněnými údaji.“
- **Stavy, které návrh nekreslí:** první načítání (místo seznamu malý indikátor a „Načítání návrhů…“), chyba pluginu (místo seznamu `triangle-alert` a text chyby ve `WarningText`, pod ním tlačítko „Zkusit znovu“), prázdný seznam („Žádné návrhy“ sekundárně na střed), hledání bez výsledku („Nic nenalezeno“).
- Odkud jinud se návrhy otevírají (klávesová zkratka, vzdálené ovládání), tam se nejdřív ukáže hlavní okno a popover se otevře u tlačítka.
- **Upřesnění (potvrzeno 2026-12-10, po zkoušce se skutečnými daty):** popover je větší než v návrhu, aby se vešly delší názvy: šířka 460 na macOS a 480 na Windows, seznam se posouvá až po 10 řádcích. Na Windows jsou nevybrané záložky sekundární barvou a akcentová čára pod vybranou je široká jako její popisek; dlouhé názvy zdrojů se krátí výpustkou.
- **Zjištění (implementace):** jeden `SuggestionsPopover` pro obě platformy v `Popup` hlavního okna s `ShouldUseOverlayLayer`; do okna se vejde posunem jen do stran, nahoru nikdy, na nízkém okně se místo toho zkrátí seznam. Dialog, který se otevře zvenku (zkratka, tray, Stream Deck), popover zavře. Sklo není: popup ve vrstvě okna nemá pod sebou nic, co by rozmazal, a samostatné okno popupu by rozmazalo celý svůj obdélník, ne jen zaoblený tvar se šipkou. Pozadí je proto neprůhledný token `PopoverBackground` (barvy z prototypů). Šipku kreslí popover sám a drží ji nad středem tlačítka i po posunutí. Popup ořezává obsah na své hranice, takže stín má místo v okraji kolem karty. Výběr se na konci seznamu i záložek zastaví, nepřeskočí na druhý konec. Počet v záložce je počet návrhů zdroje, při hledání se nemění (jako v návrhu „12“ u tří výsledků). U zdroje s chybou se schová pole hledání i počet. Ověřeno jen headless rendery, ne na Macu.

### F9 — Ostatní záložky Nastavení

Podle `Settings-Fav*.png`, `Settings-Pomo*.png`, `Settings-Plug*.png` a `Settings-About*.png`. Okno, záhlaví se záložkami a skupiny jsou stejné jako u *Obecné* (`Settings.png`); ikony záložek jsou Lucide jako v kódu, ne ručně kreslené z prvního návrhu. Výška okna se mění podle záložky jako v nativních Nastaveních (šířka 640 zůstává). Windows má totéž ve stylu Nastavení Windows 11 (F9 ve [windows-redesign.md](windows-redesign.md)); ViewModely jsou společné.

- **Oblíbené**
  - Seznam ve skupině, řádek 28, vlevo plná hvězdička (`star`, oranžová) nebo `file-pen` u šablony, vpravo ticket monospace sekundárně (`—` bez ticketu). Vybraný řádek: akcentová výplň, bílý text.
  - Pod seznamem lišta 26 px s `+` a `−` (nativní vzor macOS); tlačítka Posunout nahoru/dolů nejsou. Pořadí se mění přetažením řádku, z klávesnice `⌥⌘↑` / `⌥⌘↓` na vybraném řádku. Vpravo v liště 11 px sekundárně „Pořadí změníte přetažením · stejné pořadí má menu v liště“.
  - Pod tím skupina „Upravit „Název““ (u nové položky „Nová oblíbená položka“): Název, Tiket (monospace), Popis (víceřádkový, 48), přepínač „Zobrazit jako šablonu“ s popisem. Pole 300 px, zarovnaná vpravo. Zrušit a Uložit pod skupinou vpravo (oblíbená položka se dál ukládá tlačítkem, seznam hned, beze změny chování).
  - Prázdný seznam: místo řádků na středu skupiny „Zatím žádné oblíbené položky.“ sekundárně, lišta s `+` zůstává. Bez výběru se skupina úprav neukazuje.
- **Pomodoro**
  - Přepínač „Povolit Pomodoro časovač“ ve vlastní skupině; popisy přepínačů se na macOS nově ukazují taky (dnes `winOnly`), 11 px sekundárně pod titulkem.
  - „Intervaly“: číselné pole 44 px zarovnané vpravo + stepper 13×22 (`NumericUpDown` s vlastní šablonou), za ním jednotka „min“ sekundárně. Jednotka se z popisků odstraňuje („Délka práce“ místo „Délka práce (min)“).
  - **Náhled cyklu (nové):** poslední řádek skupiny je lišta jednoho cyklu (segmenty v poměru minut: práce akcent, krátká pauza `#7CC9A0` / `#4FAE7F`, dlouhá pauza zelená) s legendou a vpravo „Jeden cyklus 2 h 10 min“. Počítá se z hodnot ve ViewModelu (čistá funkce, testy), mění se hned při změně čísla.
  - „Při změně fáze“: tři přepínače s popisy. Nové kratší texty: „Spustit sledování práce s pracovní fází“ / „Obnoví naposledy sledovanou práci“, „Zastavit sledování při pauze“ / „Pauza se nezapočítá do odpracovaného času“, „Systémová oznámení“ / stávající popis.
  - Vypnuté Pomodoro: skupiny Intervaly a Při změně fáze jsou neaktivní (40 % jako dnes přes `IsEnabled`).
- **Pluginy** (master-detail místo karet s rozbalením)
  - Vlevo seznam 200 px (pozadí `SidebarBackground`, linka vpravo), seskupený podle druhu pluginu: „Odesílání worklogů“ (upload pluginy), „Návrhy práce“ (suggestion pluginy), „Ovládání a indikace“ (ostatní). Řádek 28: dlaždice 20×20 se zaoblením 5 v barvě pluginu a bílou ikonou Lucide, název s výpustkou, vpravo zelená tečka 7 px u zapnutého pluginu, nebo `triangle-alert` ve `WarningText`, když má `ApplyError`. Výběr: akcentová výplň, text, ikona varování a tečky v `AccentForeground` jako u ostatních seznamů (oblíbené, návrhy, záznamy). *Zjištění:* šablona řádku pojmenovala presenter `PART_ContentPresenter`, takže přes `AccentTint` kreslil výplň výběru a najetí Fluent; presenter je teď `Presenter` jako u ostatních seznamů.
  - Druh a dlaždici dodá Avalonia vrstva podle Id pluginu (slovník: Tempo `clock-arrow-up` #0B6BD3, Goran G3 `building-2` #7A5AF8, File Dump `file-json` #8E8E93, Jira Suggestions `lightbulb` #2684FF, Office 365 `calendar` #E8590C, MCP `bot` #1F9D8B, Stream Deck `layout-grid` #5B5B63, Luxafor `circle-dot` #E5484D); neznámý plugin `puzzle` šedě. Do pluginů ani `Plugin.Abstractions` se nesahá; druh plyne z rozhraní, které plugin implementuje.
  - Vpravo detail vybraného: dlaždice 40, název 15 semibold, popis 12 sekundárně, „Verze 1.2.0 · Autor“ 11 terciárně, vpravo přepínač zapnutí (dál platí hned). Chyba zapnutí (`ApplyError`) pod hlavičkou ve `WarningText`.
  - Pole konfigurace jako formulář: popisek zarovnaný vpravo, pole 250 px; tajné pole s tlačítkem `eye` (odhalit), popis pole pod ním 11 px sekundárně. Přepínačová pole: přepínač a text vedle sebe ve sloupci polí.
  - „Údaje pro připojení“ (MCP, Stream Deck): skupina, v řádku popisek 11 px sekundárně a hodnota monospace, vpravo tlačítko `copy` 24×22. Po kopírování se na 2 s změní na `check` s `AccentTint` a pod skupinou se objeví „Zkopírováno“. Tajná hodnota se jen kopíruje, ukazuje se tečkami jako dnes.
  - Patička detailu za linkou: vlevo „Otestovat připojení“ (jen `SupportsTestConnection`), vpravo „Neuložené změny“ 11 px sekundárně a Použít (akcent, neaktivní bez změn). Výsledek testu pod tím: `circle-check` + text v zelené, chyba `circle-x` + text ve `WarningText`, během testu malý indikátor a tlačítko neaktivní.
  - Bez pluginů: na střed „Nejsou k dispozici žádné pluginy“ jako dnes, bez seznamu.
- **O aplikaci** (přepracováno 2026-12-14; Klávesové zkratky a Stručný přehled odpadají)
  - **Hlavička:** ikona aplikace 84 px (z F10), „WorkTracker“ 20 semibold, „Verze 2.0.0-beta.4“ 12 sekundárně a pod tím 11 px terciárně „.NET 10.0.1 · macOS 26.1 (Apple silicon)“ (`RuntimeVersion` a `PlatformInfo` už ve ViewModelu jsou). Vpravo tlačítko „Kopírovat informace o verzi“ (`copy`): do schránky verzi, runtime a OS na jeden řádek, pro hlášení chyb.
  - **Data:** skupina se třemi řádky, každý titulek a pod ním cesta monospace 11,5 px sekundárně (zkrácená výpustkou uprostřed, celá v tooltipu), vpravo ikonové tlačítko `folder-open` 28×22 „Zobrazit ve Finderu“ (soubor označí, složku otevře):
    - Datová složka — `WorkTrackerPaths.AppDataDirectory` (na macOS `~/Library/Application Support/WorkTracker`, domovská složka jako `~`).
    - Databáze — skutečná cesta z nastavení (může být mimo datovou složku, pak celá), za ní velikost souboru („· 2,4 MB“).
    - Logy — složka `logs` v datové složce.
  - **Odkazy:** skupina řádků s akcentovou ikonou vlevo, titulkem, popisem a `arrow-up-right` vpravo; klik otevře prohlížeč:
    - Uživatelská příručka (`book-open`) → `docs/user-guide.md` na GitHubu.
    - Co je nového (`sparkles`), „Seznam změn verze 2.0.0-beta.4“ → GitHub release pro tag aktuální verze (`/releases/tag/v{verze}`), u buildu bez tagu seznam releasů.
    - Nahlásit chybu (`bug`), „Otevře GitHub s vyplněnou verzí a systémem“ → `/issues/new` s `body` předvyplněným textem z Kopírovat informace o verzi (URL-encoded, bez osobních dat, bez cest).
    - Zdrojový kód (`code`) → repozitář.
    - Odkazy na repozitář jsou na jednom místě (konstanta), ne rozeseté v XAML.
  - **Licence komponent třetích stran:** samostatná skupina s řádkem a `chevron-right`, popis „Avalonia, Lucide, SQLite a další“. Otevře list (sheet) se seznamem: název, verze, licence (MIT, ISC, …) a odkaz; rozkliknutí ukáže plný text licence. Seznam generovat při buildu z balíčků (`dotnet list package` / `THIRD-PARTY-NOTICES.txt` v balíčku aplikace), Lucide doplnit ručně (`Controls/Lucide-LICENSE.txt`). Licence Lucide (ISC) upozornění vyžaduje.
  - Klávesové zkratky dostanou vlastní nastavení s plnou customizací (samostatná fáze, zatím nenavržená); do O aplikaci se nevrací.
  - **Rozhodnuto 2026-12-14:** zkratky do té doby nikde jinde nebudou (na Windows je `Ctrl+Shift+W` vidět v nabídce ikony). Systém zůstává jako dosud bez edice a verze Windows („Windows 11 (build 26100)“, viz zjištění níže). Co je nového vede vždy na tag verze: veřejné buildy vznikají z tagu a u buildu z vývoje stránka neexistuje, což nevadí. Otevřít u databáze soubor nespouští, jen ho ve složce označí (na Linuxu otevře jen složku). Licence jsou ručně udržovaný soubor (seznam se negeneruje při buildu).
  - **Zjištění (implementace):** skutečnou cestu databáze (i z `Database:Path`) nese `DatabaseLocation`, kterou registruje `AddInfrastructure`; zdroj, který není soubor (`:memory:`, `file:` URI), řádek Databáze skryje. Zobrazení cest skládá `DataLocations` (čistá funkce): na Windows `%LOCALAPPDATA%\…` a co leží v datové složce, jen jménem (podle `Win-Settings-About.png`); jinde `~` a cesta celá, zkrácená výpustkou uprostřed (`TextTrimming="PathSegmentEllipsis"`), takže „…/WorkTracker/…“ z prototypu vznikne jen v úzkém okně. Velikost v kB do megabajtu, pak MB a GB s jedním desetinným místem (po 1024). Otevření je `IFileManagerService`: `explorer /select,` u souboru, `open -R` na macOS, `xdg-open` se složkou na Linuxu. Řádek odkazu je celý `HyperlinkButton` s tématem tlačítka. Ikony `folder`, `folder-open`, `database`, `scroll-text`, `sparkles`, `bug`, `code` a `arrow-up-right` jsou z Lucide 1.89.0; `keyboard` a `WholePartsConverter` (zalomení řádku verze na Windows) odpadly, verze a systém jsou teď i na Windows na dvou řádcích. Ověřeno jen headless rendery, ne na Macu.
  - **Zjištění (implementace, licence):** seznam je `Resources/Licenses/third-party.json` (komponenta: název, verze, licence, odkaz, copyright, soubor s textem, případně soubor dalších upozornění a balíčky NuGet) a texty licencí vedle něj, vložené jako prostředky `Licenses/…`; texty Lucide a JetBrains Mono se berou z jejich dosavadních souborů. Text MIT je jeden, copyright komponenty se dá nad něj. Test `ThirdPartyNoticesTests` čte `obj/project.assets.json` aplikace a vydávaných pluginů (bez FileDump) a hlídá, že každý balíček, který dá do publikovaného výstupu knihovnu, je v seznamu a naopak, a že verze komponenty je nejnovější verze jejího prvního balíčku; po přidání nebo povýšení balíčku tedy test řekne, co doplnit. EF Core Design s Roslynem a MSBuildem je v `bin` kvůli nástrojům migrací, ale publish soukromou referenci (`PrivateAssets="all"`) i to, co potřebuje jen ona, vynechá; test proto počítá jen balíčky dosažitelné z ostatních referencí, jak to dělá SDK. Dialog je `ThirdPartyLicensesView` v `DialogHost` okna Nastavení: na Windows karta uprostřed, na macOS list nahoře, jak určují styly platformy; `Esc` zavře jen dialog. Šířka 660, aby se vešlo 80 sloupců textu licencí. Na macOS řádek nemá ikonu (podle návrhu). Ikona `scale` je z Lucide 1.89.0. Ověřeno jen headless rendery, ne na Macu.
  - **Licence aplikace (mimo návrh, 2026-12-14):** WorkTracker je pod MIT (`LICENSE` v kořeni). Pod verzí a systémem je třetí řádek „© 2026 Petr Musil · Licence MIT“: copyright je `AssemblyCopyrightAttribute` z `Directory.Build.props` (`AboutInfo.Copyright`), „Licence MIT“ je odkaz, který otevře `LICENSE` (vložený jako prostředek) v `AppLicenseView` ve stejném dialogu jako licence komponent. Návrh pro řádek místo nemá, je to malá odchylka. Ověřeno jen headless rendery, ne na Macu.
- **Upřesnění (potvrzeno 2026-12-10):**
  - Dlaždici pluginu (ikonu a barvu) nese plugin ve svých metadatech (`PluginMetadata`: stávající `IconName` a nová volitelná barva), slovník podle Id v aplikaci se nedělá. Hodnoty z odrážky výše se zapíšou do jednotlivých pluginů; plugin bez nich má `puzzle` šedě. Druh pluginu dál plyne z rozhraní.
  - Popisy řádků se na macOS ukazují na všech stránkách Nastavení včetně *Obecné* (ne jen tam, kde je návrh kreslí). Jednotky a upřesnění, které kvůli chybějícímu popisu přešly do názvu řádku („Denní cíl (h)“), se vrací do popisu.
  - Tlačítko odhalení u tajného pole ukáže jen hodnotu, kterou uživatel právě píše. Uložená tajná hodnota se neodhaluje.
  - Texty v aplikaci tykají: „Pořadí změníš přetažením“.
  - Ikona aplikace a ikony v menu baru / oznamovací oblasti (F10) se zatím neřeší, včetně výběru konceptu a verze pro Linux.
- **Texty:** nové a změněné řetězce v obou resx; řetězce Klávesových zkratek a Stručného přehledu (`AboutGlobalHotkeyDesc`, `AboutEnterKeyDesc`, `QuickReference`, `AboutStartTracking*`, `AboutJiraFormat*`, `AboutFavoritesDesc`, `AboutSubmitWorklogs*`, `AboutSystemTray*`) se odstraní, pokud je nic jiného nepoužívá.
- **Testy:** náhled cyklu Pomodora (součet, pořadí segmentů, změna počtu pomodor), seskupení pluginů podle druhu, přesun oblíbené položky klávesou (první/poslední řádek), text pro kopírování verze.
- **Zjištění (implementace, Oblíbené, Pomodoro, popisy):** přetahování řádků je chování `ListReorder` (zachycení ukazatele, čára v adorner vrstvě, `Esc` ruší, tah začne až po 4 px), přesun dělá `FavoritesSettingsViewModel.MoveCommand` s cílovým indexem; zkratka je ⌥⌘↑/↓, na Windows a Linuxu `Alt+↑/↓`. Poznámka pod seznamem říká „stejné pořadí mají hlavní okno i panel v menu baru“: menu ikony v menu baru oblíbené nemá, má je panel. Čísla Pomodora jsou přestylovaný `NumericUpDown` (pole 44 × 22 a stepper 13 × 22 na macOS, 120 px se šipkami uvnitř na Windows), meze 1–999 min a 1–99 pomodor drží i ViewModel; hodnota se ukládá při psaní, ne až po opuštění pole. Náhled cyklu je `PomodoroCyclePreview` (čistá funkce) a `PomodoroCycleBar`; krátká pauza má nový token `PomodoroShortBreakFill`, dlouhá `SuccessFill` (na macOS tedy `#34C759`, ne `#34A868` z prototypu). Hvězda zůstává token `FavoriteStar` (`#F5B400`, prototyp `#FF9F0A`), sdílí ji hlavní okno i panel. Okno Nastavení má na macOS výšku podle stránky (`SizeToContent`, nejvýš 720). Popis u auto-startu je „Když nic neběží, obnoví naposledy sledovanou práci“ (podmínka z `PomodoroService`). Ověřeno jen headless rendery, ne na Macu.
- **Zjištění (implementace, O aplikaci):** ikona je dnešní `app-ico.png` přes `AppIconProvider.AppImage`, takže ji F10 vymění bez změny stránky. Řádek systému skládá `AboutInfo` (čistá funkce): `RuntimeInformation.OSDescription` dává na Windows „Microsoft Windows 10.0.x“ i na Windows 11, proto „Windows 11 (build 26100)“ podle buildu; edice a „24H2“ z návrhu by se musely číst z registru a nejsou. macOS „macOS 26.1 (Apple silicon)“ z `Environment.OSVersion`, Linux název distribuce z `/etc/os-release`. Kopírovaný řádek se nepřekládá („WorkTracker 1.6.0 · .NET 10.0.1 · …“), schránka jde přes `IClipboardService`, „Zkopírováno“ drží tlačítko 2 s (`TimeProvider`). Příručka je `HyperlinkButton` (na macOS s tématem tlačítka) na `docs/user-guide.md` ve větvi `master`. Klávesy jsou ve view: `HotkeyService` registruje Ctrl+Shift+W na všech třech platformách, každou jiným kódováním, takže společná definice k zobrazení není; na Linuxu ji jen navrhuje portálu a desktop může přiřadit jinou. Zkratka má na obou platformách název „Nový záznam práce“ a popis „Globální zkratka, funguje i se skrytým oknem“ (popisy se na macOS ukazují všude). Ikony přehledu jsou na Windows v barvě textu (podle `Win-Settings-About.png`), na macOS akcentové. Opravené texty přehledu: tiket se pozná jen na začátku vstupu, záznamy jdou do Tempa či jiného pluginu pro odesílání, oblíbené jsou na macOS v panelu z menu baru, ne v menu. Ověřeno jen headless rendery, ne na Macu.
- **Zjištění (implementace, Pluginy):** dlaždici kreslí `PluginTile` z `PluginMetadata.IconName` a nové `IconColor` (jen neprůhledné `#RRGGBB`/`#RGB`); druh určuje `PluginKinds.Of` a plugin se dvěma rozhraními je jen v první skupině (odesílání před návrhy). Každá platforma má vlastní view (`PluginSettingsPageMacOS`, `PluginSettingsPageWindows`) nad společným `PluginSettingsViewModel`; nadpisy skupin jsou v macOS seznamu nevybratelné řádky. Stránka pluginů má na macOS pevnou výšku 500 (okno kolem 590 jako v návrhu), patička s Použít je přišpendlená dole a delší plugin se posouvá nad ní. Uložené tajemství se do pole vůbec nedostane: pole je prázdné a tečky jsou jeho placeholder v barvě textu, první napsaný znak začíná novou hodnotu a oko odhalí jen hodnotu napsanou v tomto okně; vygenerovaný token MCP je tedy vidět jen přes kopírování v Údajích pro připojení. Kopírování (O aplikaci i Údaje pro připojení) sdílí `ClipboardCopy` a ukazuje i neúspěch („Nepodařilo se zkopírovat“). Průběh testu je `SelectableTextBlock`, aby šel kód z device code flow zkopírovat. Ikona Jiry zůstává `ticket` (návrh měl `lightbulb`, tu ale dostane i každý plugin návrhů bez vlastní ikony). Plugin s neuloženými změnami má v seznamu u názvu šedou tečku. Ověřeno jen headless rendery, ne na Macu.
- **Revize implementace (2026-12-15, podle Petrových screenshotů z Macu):**
  - *Pluginy — pole konfigurace:* mají pevnou šířku a dlouhé hodnoty (GUID tenantu) ořezávají, přitom vpravo zůstává ~160 px volného místa. Sloupec polí roztáhnout do pravého okraje detailu (pravá hrana zarovnaná s přepínačem v hlavičce); popisy pod poli ve stejné šířce.
  - *Pluginy — sidebar:* plná akcentová výplň vybraného řádku je v pořádku (jako sidebar Nastavení macOS), ale zelená tečka zapnutého pluginu na modré nemá kontrast — na vybraném řádku bílá. Název „Goran G3 Timeshe…“ je oříznutý: šířka sidebaru 220 místo 200, plný název v tooltipu.
  - *Licence:* sheet převzal Fluent `Expander` (karty téměř černé, `#0A0A0A`, šipka vpravo) — na macOS místo toho jedna skupina ve stylu Nastavení: zaoblení 10, pozadí `Group`, řádky 32 s `chevron-right` vlevo (po rozbalení otočený dolů), název, verze sekundárně a licence (SPDX) vpravo sekundárně; rozbalený obsah ve stejné skupině pod řádkem (odkaz, text licence monospace 11 na `MonoBackground`, max. ~12 řádků, dál posun).
  - *Licence — sheet:* je vyšší než okno a zakrývá ho až dolů; výška nejvýš okno − 2 × 28, seznam se posouvá uvnitř. Tlačítko **Hotovo** v normální velikosti (výška 24, padding 0/14) uvnitř paddingu sheetu 20, ne obří kapsle na okraji.
  - *Obecné — zavření okna:* volba „Ukončit aplikaci“ stála vedle „Schovat do menu baru“; na macOS má vlastní znění „Ukončit WorkTracker“ / „Quit WorkTracker“ (`ExitApplication_MacOS`), stejně jako položka menu baru.

### F10 — Ikona aplikace a ikona v menu baru

Podle `Icon.png`. Dnešní ikona (fialový blok s modrou tužkou) nemá tvar ani mřížku ikon macOS a nesedí k akcentu aplikace. **Rozhodnuto (2026-12-14):** stopky s obloukem dne a **jeden znak pro všechny systémy** — stejný tvar, barvy i proporce; macOS ho jen podloží zaobleným čtvercem, protože Dock (a macOS 26) jiný tvar nepřijme, Windows a Linux ho mají bez podkladu.

- **Zdroje** jsou hotové v [`macos-redesign/icons/`](macos-redesign/icons/) a nahrazují soubory v `resources/icons/`:
  - `glyph.svg` — **jediný zdroj znaku** (stopky v boxu 1024: korunka, boční tlačítko, stopa oblouku `#BFE0FF`, oblouk 5/6 kruhu, ručička a střed v přechodu `#3AA0FF` → `#0A5CC2`, jemný stín). Tvar se mění jen tady.
  - `app-macos.svg` — `glyph.svg` na 66 % na světlém zaobleném čtverci (`#FFFFFF` → `#E9EEF6`, mřížka 1024: čtverec 824, okraj 100, poloměr 185, stín v souboru); stopa oblouku jako v `glyph.svg` (světlejší `#CFE6FF` z přiloženého souboru se nedělá). Z ní nový `app-ico-macos.png` 1024: zdroj pro `.icns` (`build/macos/make-app-bundle.sh`) a obrázek stránky *O aplikaci* na macOS.
  - `app.svg` — `glyph.svg` na 94 % bez podkladu. Z ní `app-ico.ico` a `app-ico.png` 1024: Linux hicolor a stránka *O aplikaci* na Windows a Linuxu. `app-ico.png` má dnes všechny tři role (`.icns`, hicolor, *O aplikaci*), proto se dělí na dva soubory.
  - `app.svg` a `app-macos.svg` v `resources/icons/` znak nekopírují, vkládají `glyph.svg` přes `<image href>` se zmenšením (stejně dnes ikony do lišty vkládají `app.svg`); `render.py` nic neskládá. Přiložené `app-macos.svg` a `app.svg` jsou referenční vzhled.
  - Do `resources/icons/` jdou SVG bez bloku `<metadata>` (podpis původu má 8 kB, kresba 1 kB, a po první úpravě přestane platit).
  - Šablona do menu baru (jen alfa): prázdné stopky z přiloženého `tray-inactive-template.svg` (korunka, boční tlačítko, 24 px mřížka) nahradí `app-template.svg`. Stav nese **tečka** vpravo dole (rozhodnuto 2026-12-14): při běžící práci plné kolečko bez symbolu s výřezem kolem (maska), v klidu samotné stopky. Tvar stopek je pro oba stavy stejný. Přiložený `tray-active-template.svg` (vyplněný oblouk) se nepoužije.
  - `app-macos-dark.svg` — tmavá varianta pro macOS 26 (stejný znak na tmavém podkladu, stopa `#1F3B60`), použitelná jen z asset katalogu (Icon Composer / `actool`); s obyčejným `.icns` ji systém nepoužije. Volitelný krok, viz *Mimo rozsah*.
- SVG používají `feDropShadow` a `transform`, resvg je vykreslí (ověřeno resvg-py).
- **Menu bar:** uplynulý čas vedle ikony už `MenuBarIconService` ukazuje (Zjištění, bod 7); jen se vymění obrázky. Šablona se vykresluje 18 pt jako dnes. `Icon.png` kreslí menu bar ještě bez tečky.
- **Malé velikosti:** po prvním vykreslení zkontrolovat 16–24 px (prstenec má v 16 px asi 1,5 px, tečka zakrývá pravý dolní roh). Když znak nedrží, přidat zjednodušenou variantu pro malé velikosti (silnější tah, bez stínu a stopy).
- **Stream Deck:** `streamdeck-plugin/…/imgs/plugin.png` a `plugin@2x.png` nesou dnešní ikonu, vymění se za `app.svg`.
- **Zelená tečka v menu baru** (jako Teams): šablona barvu nést nemůže, takže tečku běžící práce kreslí zeleně druhý obrázek (`tray-active-dot.png`, `#34C759`) položený přes obrázek tlačítka `StatusItem`. Je stejně velký jako šablona a má tečku na stejném místě, o chlup větší, aby tečku šablony pod sebou zakryl; když se nepodaří, zůstane tečka v barvě ikony. Polohu bere z `imageRectForBounds:` a po rozložení lišty se srovná znovu; kliknutí jím prochází na tlačítko. Sonda na macOS v CI hlídá velikost a polohu, vzhled je ověřitelný jen pohledem na Macu.
- **Zjištění (implementace):** resvg ve vloženém SVG další vložené obrázky nenačte, takže `tray-active.svg` a `tray-inactive.svg` vkládají přímo `glyph.svg` (ne `app.svg`) se stejným zmenšením. Odznak zůstal v dnešní velikosti: menší už v 16 px neukáže trojúhelník ani pauzu. Minutový časovač je v `TrayIconServiceBase`, protože čas v tooltipu ho potřebuje i na Windows a Linuxu. `render.py` kreslí i ikonu Stream Deck pluginu. Na Macu neověřeno.
- **Testy:** žádné nové pro obrázky; ověřit na Macu Dock (světlý i tmavý), Finder, přepínač aplikací `⌘⇥`, menu bar v obou režimech a ostrost 16 pt.

### F12 — Dialogy (hlášky, potvrzení, překryv)

Podle `Dialogs.png` / `Dialogs-Dark.png`. Nahrazuje `MessageBoxWindow` (dnes jediné okno ve starém stylu). Windows má totéž jako ContentDialog (F12 ve [windows-redesign.md](windows-redesign.md)); ViewModely a texty jsou společné.

- **Mechanismus:** `IDialogService` dostane jednu metodu pro hlášky s popisem (titulek, text, druh *info / varování / chyba / destruktivní potvrzení*, texty tlačítek, volitelné podrobnosti) a samostatný dialog pro překryv. `ShowConfirmationAsync`, `ShowErrorAsync` a spol. se přepíšou na ni, `MessageBoxWindow` se pak odstraní. Hláška nad hlavním oknem je sheet v `DialogHost`, bez hlavního okna (start) samostatné okno.
- **Alert (macOS):** šířka 272–300, padding 20/16/16, vše na střed: ikona aplikace 64 (u varování a chyby s odznakem 26 px vpravo dole: `triangle-alert` na oranžové, `x` na červené, obrys v barvě alertu), titulek 13 bold, text 11, tlačítka vedle sebe stejně široká (pod sebou, když se nevejdou), primární vpravo akcentové. Destruktivní tlačítko má červený text (`RedText`), výchozí fokus a `Esc` je Zrušit.
- **Potvrzení smazání:** titulek „Smazat záznam DEMO-151?“ (bez ticketu „Smazat záznam „popis“?“), text „Code review · 9:30–11:10 (1 h 40 min)“ a „Smazání nejde vrátit zpět.“ Tlačítka Zrušit / Smazat. Nahrazuje `ConfirmDeleteMessage` s výčtem Ticket/Popis/Čas.
- **Překryv časů** (sheet 520, nahrazuje textový `BuildOverlapMessage`):
  - Titulek „Záznam se překrývá s jinými“ (15 semibold), pod ním 12 px „**CORE-88** 10:30–11:30 zasahuje do 3 záznamů. Po uložení se upraví takto:“ (1 → „do 1 záznamu“).
  - Časová osa (`role=img`, popis pro čtečku): dva řádky „Teď“ a „Po uložení“, popisky vpravo zarovnané 11 px. Osa od nejdřívějšího dotčeného začátku zaokrouhleného dolů na hodinu po nejpozdější konec nahoru, popisky hodin 10 px. Pruhy 20 px v barvách projektů jako v přehledu dne, ticket 10 px bold uvnitř (ořezaný). Nový záznam v řádku „Teď“ jen čárkovaný obrys 2 px `Orange` bez výplně, v řádku „Po uložení“ plný oranžový. Pod osou legenda „nový záznam CORE-88“.
  - Seznam úprav ve skupině, řádek na každou `OverlapAdjustment`: dlaždice 22 v barvě projektu s ikonou podle druhu (`scissors` TrimEnd, `move-horizontal` TrimStart, `trash-2` Delete, `split` Split), ticket monospace a popis sekundárně, pod tím 11 px detail („konec 11:10 → **10:30**“, „začátek 11:15 → **11:30**“, „10:45–11:00, celý pod novým záznamem“, „rozdělí se na 9:00–10:30 a 11:30–12:00“), vpravo sloveso („Zkrátí se“, „Posune se“, „Smaže se“, „Rozdělí se“).
  - Patička: vlevo 11 px „Úpravy nejde vrátit zpět.“, vpravo Zrušit a **Upravit a uložit**. Případ `IsOnlyClosingActiveEntry` dál bez dialogu.
  - Data pro dialog připraví čistý ViewModel z `OverlapResolutionPlan` a nového záznamu (rozsah osy, pruhy obou řádků, texty řádků) — testovatelné bez UI.
- **Databáze není dostupná** (při startu, samostatný alert uprostřed obrazovky): titulek „Databázi se nepodařilo otevřít“, text „Soubor není dostupný:“, cesta monospace 10,5 px sekundárně, „Je-li na externím disku, připoj ho a zkus to znovu.“ Tlačítka Ukončit / **Zkusit znovu**. Odkaz „Vybrat jiný soubor databáze…“ z návrhu se nedělá (rozhodnuto 2026-12-14): cestu má jen `Database:Path` v `appsettings.json` a CLI vlastní, takže jiný soubor uložený jen v nastavení GUI by GUI a CLI tiše rozdělil na dvě databáze.
- **Chyby:** titulek říká, co se nepovedlo („Práci se nepodařilo spustit“ — z dnešních `FailedTo*`), text je lidský a říká, co se stalo s daty. Dva zdroje:
  - *Neúspěch operace* (`Result` s `ResultError`, dnes `LocalizeError`): jeho přeložený text je už lidský („konec je před začátkem“) a je hlavním textem hlášky, bez podrobností.
  - *Neočekávaná výjimka* (dnes `FailedTo…: {ex.Message}`): obecný text podle operace, `ex.Message` jen ve sbaleném „Podrobnosti“ (monospace 10,5 v rámečku) s odkazem „Kopírovat podrobnosti“.
  - Jediné tlačítko OK. Příklad „Worklogy se nepodařilo odeslat … Záznamy zůstaly neodeslané“ z návrhu ukazuje jen vzhled: chyby odesílání ukazuje dialog odeslání (F6) u záznamů, `FailedToSubmitWorklogs` nastane jen při otevírání dialogu.
- **Testy:** ViewModel překryvu (rozsah osy, všechny čtyři druhy, 1 a více záznamů), výběr textu hlášky pro neúspěch operace a pro výjimku, texty potvrzení smazání s ticketem a bez.
- **Zjištění (implementace, překryv):** dialog je `OverlapResolutionView` nad `OverlapResolutionViewModel`; osu a pruhy počítá čistý `OverlapPreview`, kreslí je `OverlapTimeline`. Otevře se nad formulářem, ze kterého se ukládá: `DialogHost` umí dialog nad dialogem (`ShowOverAsync`), spodní po zavření horního vrátí i s fokusem, takže Zrušit vrátí do formuláře s hodnotami; zavření hlavního okna zavře všechny (`CloseAll`). Barvy projektů bere orchestrátor z přehledu dne záznamu (`DayOverview.CategoryIndexOf`), ViewModel skládá až `DialogService`, protože orchestrátory ViewModely nepoužívají. Nový záznam má token `NewEntryFill` (oranžová přesčasu každé platformy). Pruhy mají od kraje osy odsazení 4 px (`BarInset`) a čárkovaný obrys nového záznamu zabírá celou výšku osy, jako v návrhu. Ikony `scissors`, `move-horizontal` a `split` jsou z Lucide 1.89.0 (logicky `trim`, `shift`, `split`). Ověřeno jen headless rendery, ne na Macu.
- **Zjištění (implementace, hlášky):** jedna metoda `IDialogService.ShowAlertAsync(Alert)` (titulek, text, druh, tlačítka, volitelně `AlertNotice` s cestou a podrobnosti), texty skládá čistý `Helpers/Alerts`. `AlertView` jde do `DialogHost` hlavního okna nad otevřený dialog; se skrytým hlavním oknem je to samostatné `AlertWindow`, s otevřeným modálním oknem `AlertWindow` nad ním. `AlertWindow` ukazuje i chyby při startu. Titulky chyb jsou dosavadní `FailedTo…` bez výjimky. Text neočekávané výjimky je obecný („Nastala neočekávaná chyba. Podrobnosti jsou i v logu aplikace.“) a o datech nic netvrdí, protože po výjimce není jisté, jestli se změna uložila; v podrobnostech je „Typ: zpráva“. Ostatní chyba při startu má jen tlačítko Ukončit. Podrobnosti se rozbalují přepínačem (na Windows v rámečku s Kopírovat vpravo, na macOS s odkazem „Kopírovat podrobnosti“ pod textem); Expander z Fluent tématu má šipku vpravo a do návrhu nepasoval. Nové tokeny `DangerFill` a `DangerFillText` (červené tlačítko a ikona chyby). Ověřeno jen headless rendery, ne na Macu.

### F13 — Stavy hlavního okna

Podle `States-Empty*.png` (dnešek bez záznamů, nic neběží), `States-Calendar*.png` (otevřený kalendář) a `States-Loading.png` (načítání). Windows v F13 ve [windows-redesign.md](windows-redesign.md).

- **Nic neběží** (karta v sidebaru místo běžící práce): šedá tečka a „Nic neběží“ 12 semibold sekundárně, pod tím 11 px „Naposledy včera 16:30–17:45“ (dnes / včera / datum), ticket monospace akcentem a popis posledního záznamu, tlačítko **Pokračovat** (`play`, výplň `RowHover`) — spustí stejnou práci znovu přes stávající restart záznamu. Bez historie karta jen s „Nic neběží“ a nápovědou „Začni psát do pole Nová práce.“
- **Prázdný den:**
  - Přehled dne: „0 min“ sekundární barvou, prázdná osa, čára „teď“ jen dnes. Cíl se podle F7 neukazuje.
  - Místo tabulky na střed: `calendar-clock` 40 px sekundárně (70 %), titulek 15 semibold, text 12 px max. 380 px, tlačítka „Přidat záznam…“ (nový záznam pro zobrazený den) a „Návrhy“ (jen když je nějaký plugin návrhů).
  - Texty: dnes „Na dnešek zatím nic“ + „Napiš ticket nebo popis do pole Nová práce a stiskni Enter, spusť oblíbenou položku, nebo přidej záznam zpětně.“; minulý den „Na tento den nejsou žádné záznamy“ + jen Přidat záznam…; budoucí den „Tento den ještě nenastal“ bez tlačítek.
  - Stavový řádek „Žádné záznamy“ a „Celkem 0 min“.
- **Načítání** (start, přepnutí dne s pomalou databází): kostry v barvě `TimelineTrack` místo karty běžící práce, přehledu a šesti řádků tabulky, bez spinneru a bez animace. Ukazují se až po 300 ms, aby rychlé načtení neblikalo. Stavový řádek „Načítání…“.
- **Kalendář** (rozhodnuto 2026-12-14: bez vlastního ovládacího prvku, dokud nebude nezbytný): zůstává dnešní `CalendarDatePicker` / `Calendar` z Avalonie, jen styly a šablona podle návrhu.
  - Podle návrhu: záhlaví „Prosinec 2026“ 13 semibold a `chevron-left` / `chevron-right`, dny Po–Ne 10 px semibold, den 28×28 kruh (dnes plný akcent s bílým číslem, zvolený den `AccentTint` s `AccentText`, dny jiného měsíce sekundárně 50 %), stín a pozadí popoveru.
  - Nedělá se, protože to `Calendar` neumí: čísla týdnů, tečky u dnů se záznamy (a s nimi legenda i nový dotaz na dny se záznamy), šipka popoveru a odlišení víkendů, pokud na ně šablona dne nestačí. Tlačítko „Dnes“ zůstává v liště vedle data (už tam je).
  - Klávesnice a výběr dne zůstávají, jak je `Calendar` má.
- **Testy:** text „Naposledy …“ (dnes, včera, starší), výběr textu prázdného stavu podle dne.
- **Zjištění (implementace, Nic neběží a prázdný den):** poslední práce je první z nedávné práce, kterou už nabízí panel z menu baru (`RecentWorkFilter`, dokončená za 7 dní), takže Pokračovat je `StartWorkFromHistoryCommand`. Text „Naposledy …“ skládá `LastWorkText` podle začátku práce a počítá se z aktuálního času, o půlnoci se tedy „dnes“ změní na „včera“. Prázdný stav určuje čistý `EmptyDay` podle dne, jehož seznam se načetl, ne podle zvoleného dne, aby se při přepínání neukázal text cizího dne. U prázdného dne se schová i záhlaví sloupců a „dnes“ vedle „0 min“ (návrh ho nemá), stavový řádek říká „Žádné záznamy“. Ikona `calendar-clock` je z Lucide 1.91.0 (data stejná jako v 1.89.0). Ověřeno jen headless rendery, ne na Macu.
- **Zjištění (implementace, načítání):** při startu nahradily kostry progress bar uprostřed okna; ukáže je `DispatcherTimer` okna po 300 ms a `Initialize` je schová. Při načítání dne nastaví ViewModel `IsLoading`, když načtení trvá déle než 300 ms (časovač z `TimeProvider`); kostry má jen přehled a seznam (`DaySkeleton`), postranní panel zůstává, protože běžící práce je v tu chvíli známá. Kostry jsou tvary v barvě `TimelineTrack` se zaoblením 4. Ověřeno jen headless rendery, ne na Macu.
- **Zjištění (implementace, kalendář):** `Calendar` z Avalonie 12 čísla týdnů umí (`IsWeekNumberVisible`), takže se řídí návrhy: na macOS jsou, ve výběru data v liště na Windows nejsou; `CalendarFlyoutButton` (okno odeslání vybírá i týdny) je má na obou platformách. Šablona `CalendarItem` je styl každé platformy, kruh dne a jeho stavy jsou společné (tokeny `CalendarCellWidth`, `CalendarCellHeight`, `CalendarDaySize`, `CalendarDayFontSize`). `Calendar` dává názvům sloupců nejkratší jména dnů, česky jednopísmenná („P Ú S“), proto `CalendarDayTitle` píše zkratku dne podle sloupce („po“, na macOS „Po“); měsíc v záhlaví na macOS zvětšuje `CapitalizeConverter`. Flyout tlačítka kalendáře nemá vlastní rámeček (`FlyoutPresenter.calendar`), popover kreslí kalendář. Výběr měsíce a roku (klik na záhlaví) zůstal z Fluent tématu. Ověřeno jen headless rendery, ne na Macu.

### F14 — Klávesové zkratky

Podle `Settings-Keys.png` / `Settings-Keys-Dark.png`. Nová záložka **Zkratky** (`keyboard`) mezi Pomodoro a Pluginy; nahrazuje výpis zkratek, který z O aplikaci zmizel. Windows v F14 ve [windows-redesign.md](windows-redesign.md).

- **Rozhodnuto (2026-12-18):** přibyla druhá globální zkratka **Zobrazit okno odkudkoli**, protože okno schované v oznamovací oblasti nebo menu baru `Alt+Tab` ani `⌘Tab` nenajde. Vždy ukáže hlavní okno (ne panel podle nastavení kliku na ikonu) a druhý stisk nic nedělá. Výchozí klávesy nemá. Nastavení drží mapu `GlobalShortcuts` (název akce → klávesy, `null` = odebraná, chybějící = výchozí); starý klíč `GlobalShortcut` se při načtení přenese k novému záznamu. Klíče mapy jsou názvy, ne výčet, aby soubor z pozdější verze s další akcí nezahodil celé nastavení. Při nahrávání samotný `⌫`/`Backspace` zkratku odebere (obě zkratky), shoda s druhou akcí se odmítne červeným textem a čeká se dál. Záložka Zkratky dál nevzniká, jsou to dva řádky v Obecné, Zobrazit okno nad Novým záznamem. Rozhodnutí z 2026-12-14 níže platí, kromě počtu globálních akcí, odebrání a shody.
- **Rozhodnuto (2026-12-14):** záložka Zkratky nevznikla, globální zkratka je jediná a záložka s jedním řádkem nemá smysl. Je to řádek **Nový záznam odkudkoli** v Obecné (vpravo klávesy a Změnit). Nové globální akce (Zastavit nebo pokračovat, Otevřít panel, Zobrazit WorkTracker) nejsou. Zkratky v aplikaci jsou pevné (tabulka výše s Zastavit práci ⇧⌘. místo ⌘.), na macOS v nabídkách Soubor a Zobrazení menu baru, na Windows v tooltipech („Nový záznam (Ctrl+N)“). Globální zkratka je měnitelná na Windows a macOS; na Linuxu řádek ukazuje jen klávesy, které přiřadil desktop. Shoda s jinou akcí, odebrání zkratky, Obnovit výchozí ani zamčené zkratky nejsou, protože není co měnit kromě jedné zkratky.
- **Původně otevřené (2026-12-14):** Petr chce zkratky podle konvencí systémů. Na macOS jsou zkratky aplikace pevné v nabídkách (mění je Nastavení systému → Klávesnice → Zkratky aplikací) a ve Windows malé aplikace v aplikaci zkratky nepřenastavují (PowerToys jen globální), takže nejspíš: zkratky v aplikaci pevné, ukázané v nabídkách a tooltipech, a přenastavitelné jen globální. Dále: ⌘. pro Zastavit práci koliduje s macOS „⌘. = Zrušit“; na Linuxu přiřazuje globální zkratky desktop přes portál `GlobalShortcuts`, takže nahrávání zkratky v aplikaci tam nedává smysl; konflikt s jinou aplikací spolehlivě hlásí jen Windows (`RegisterHotKey`), Carbon obvykle ne; zamčené Ctrl+, je konvence jen na macOS. Níže je původní návrh.

- **Akce a výchozí zkratky** (macOS / Windows):
  - *Globální* (fungují i na pozadí, registruje `HotkeyService`): Nový záznam ⌃⇧W / Ctrl+Shift+W; Zastavit nebo pokračovat v práci (nová akce: běží-li práce, zastaví ji, jinak pokračuje v poslední) — bez výchozí; Otevřít panel v menu baru / rychlý panel — bez výchozí; Zobrazit WorkTracker — bez výchozí.
  - *V aplikaci:* Nový záznam ⌘N / Ctrl+N; Zastavit práci ⌘. / Ctrl+.; Návrhy práce ⌘L / Ctrl+L; Předchozí den ⌘[ / Alt+←; Další den ⌘] / Alt+→; Dnes ⌘T / Ctrl+T; Odeslat worklogy… ⇧⌘S / Ctrl+Shift+S; Nastavení ⌘, / Ctrl+, (zamčená, systémová konvence).
- **Pole zkratky (macOS):** 132×22, zaoblení 6, zkratka v pořadí ⌃⌥⇧⌘ s mezerami 1 px; prázdné „Nastavit“ terciárně; po najetí křížek 14 px vpravo (odebrat). Klik → nahrávání: akcentový okraj a prstenec, „Stiskni zkratku…“ akcentem; `Esc` zruší, `⌫` zkratku odebere. Zamčená zkratka má čárkovaný okraj a `lock`.
- **Pravidla:** zkratka musí mít modifikátor (výjimka F1–F12); globální aspoň dva modifikátory. Shoda s jinou akcí → pod řádkem oranžový řádek „⌘N už má **Nový záznam**. Přiřadit ji Návrhům?“ s Zrušit / **Nahradit** (Nahradit ji jinde odebere). Když globální zkratku nejde zaregistrovat (obsazená systémem nebo jinou aplikací), pod názvem červeně „Zkratku používá jiná aplikace, zvol jinou.“ a uloží se předchozí.
- Pod skupinami „Obnovit výchozí“ (`rotate-ccw`) a nápověda 11 px.
- **Kde se zkratky projeví:** menu aplikace na macOS (#254) a nabídka v oznamovací oblasti (F11) ukazují aktuální zkratky; uživatelská příručka nemá pevný seznam.
- **Model:** v `ApplicationSettings` mapa akce → zkratka (text ve formátu `KeyGesture`, `null` = bez zkratky), výchozí hodnoty podle platformy; starší nastavení bez mapy dostane výchozí.
- **Testy:** serializace a načtení, výchozí hodnoty podle platformy, detekce shody, pravidla modifikátorů, akce Zastavit nebo pokračovat (běží / neběží / bez historie).
- **Zjištění (implementace, zkratky v aplikaci):** klávesy definuje `AppShortcuts` (akce → `KeyGesture` podle platformy) a zapisuje je jako systém (`⇧⌘S`, `Ctrl+Shift+S`). Na Windows a Linuxu je chytá hlavní okno při tunelování, dřív než textové pole, takže `Alt+←` jde na předchozí den i z pole Nová práce; na macOS je berou položky menu (`NativeMenuItem.Gesture`) a hlavní okno je nechytá, aby se akce nespustila dvakrát. Dokud je otevřený dialog v `DialogHost`, nedělají nic. Tooltip skládá `{markup:Localize …, Shortcut=…}`, na macOS je klávesa v tooltipu taky. Menu Soubor a Zobrazení má jen hlavní okno, Nastavení dál jen Úpravy a Okno. Že menu na Macu klávesy opravdu převezme, je neověřené.
- **Zjištění (implementace, globální zkratka):** v nastavení je `GlobalShortcut` jako text `KeyGesture`, výchozí `Ctrl+Shift+W` na všech systémech (na macOS tedy ⌃⇧W jako dřív); klávesy, které pravidla nepustí, spadnou na výchozí. Pravidla a převod na virtuální klávesu Windows a kód klávesy Carbonu (podle polohy na US klávesnici) jsou v `GlobalShortcut`: aspoň dva modifikátory a písmeno, číslice nebo F1–F12. Změnit zkratku uvolní, aby šla zvolit znovu a nespustila nový záznam; `Esc`, Zrušit i zavření okna vrátí předchozí. `HotkeyService.TryChange` při odmítnutí (`RegisterHotKey` vrátí chybu, Carbon ji vrátí jen někdy) zaregistruje zpět předchozí klávesy. Nabídka v oznamovací oblasti na Windows a panel v menu baru ukazují aktuální klávesy (`ShortcutChanged`). Na Linuxu je `trigger_description` z odpovědí portálu `ListShortcuts` a `BindShortcuts`; změnu v nastavení desktopu (`ShortcutsChanged`) aplikace nesleduje, ukáže ji až po restartu. Ikona `keyboard` je z Lucide 1.89.0. Ověřeno jen headless rendery a testy, ne na Macu ani na desktopu s portálem.
- **Zjištění (implementace, zkratka okna):** `HotkeyService` drží klávesy a registraci pro každou `GlobalShortcutAction`. Na Windows má každá akce vlastní id `RegisterHotKey` (9000 + akce) na jednom háčku okna, na macOS vlastní `CarbonHotKey` se stejným id, na Linuxu jdou obě do jednoho `BindShortcuts` (`show-main-window` bez navržených kláves, popis „Otevřít WorkTracker“). Stisk volá `IMainWindowAccessor.BringForward`. Každý řádek v Nastavení má `GlobalShortcutSettingsViewModel`; čeká vždy jen jeden: začne-li čekat druhý, první se nejdřív vzdá a zaregistruje zkratky zpátky, teprve pak se uvolní. Nabídka ikony na Windows ukazuje klávesy i u Otevřít WorkTracker, panel na macOS dál jen u Nového záznamu (`⌘O` u Otevřít je zkratka v aplikaci). Ověřeno jen testy na Windows, ne na Macu ani na desktopu s portálem.

### F15 — Časová osa dne v panelu z menu baru

Podle `MenuBar-Day.png` / `MenuBar-Day-Dark.png` (běží práce) a `MenuBar-Idle.png` / `MenuBar-Idle-Dark.png` (nic neběží). Windows flyout má totéž, viz F15 ve [windows-redesign.md](windows-redesign.md). Rozhodnuto 2026-12-17: tenká čárka s textovým řádkem, samotná čárka bez textu byla zamítnutá. Po vyzkoušení v aplikaci změněno 2026-12-18 na pruh 6 px: čárka 2 px vypadala divně.

- **Umístění:** v kartě běžící práce pod ticketem a popisem, mezera 10. Panel tím vyroste asi o 24 px, jinak se nic nemění.
- **Textový řádek** 11 px: vlevo sekundárně „Dnes **7 h 42 min**“ (číslo semibold v barvě textu, číslice stejné šířky), vpravo sekundárně „zbývá 18 min“. Po splnění cíle „+25 min přesčas“ v `OvertimeText`; splněno bez přesčasu a bez cíle jen levá část. Formát trvání jako v F7.
- **Pruh** pod textem, mezera 6: výška 6, zaoblení 3, přes celou šířku karty. Bloky práce jsou hranaté, zaoblené jsou jen konce pruhu. Podklad `TimelineTrack`, hotová práce `Accent`, běžící `SuccessFill` (jako osa hlavního okna). Barvy projektů, přesčas, hodiny, popisky ani legenda tu nejsou; segment kratší než 2 px se kreslí 2 px.
- **Značka cíle:** 2×14 px (přesahuje pruh o 4 px nahoru i dolů), barva textu s průhledností 55 %, na `DayGoal.Position`. Ukazuje se ve stejných případech jako čára cíle v hlavním okně (F7): nesplněný cíl bez běžící práce značku nemá.
- **Rozsah osy** jako hlavní okno (`Timeline`, rozšíření na celé hodiny dělá `DayOverview`), ale vždy **dnešek**, ne den zvolený v hlavním okně.
- **Data:** `DayOverview.Build` pro dnešek s `DailyTarget`, nová vlastnost např. `TodayOverview` v `MainViewModel`. Počítá se tam, kde dnes vzniká `TodayTotalDisplay` (načtení nedávné práce), a s časovačem se obnovuje jako `UpdateRunningRows`, aby běžící segment a „zbývá“ šly s časem. Žádný nový výpočet; kreslení buď `DayTimeline` v kompaktním režimu (bez hodin, štítků a barev projektů), nebo malý vlastní control.
- **Nic neběží** (`MenuBar-Idle.png`): karta „Nic neběží“ už ukazuje dnešní celkový čas velkým písmem, textový řádek by ho opakoval. „Zbývá …“ / „+… přesčas“ se připojí k popisku („Dnes celkem · zbývá 18 min“) a pruh je pod ním (mezera 10, Windows 12). Celá je v `Accent`, nic na ní neběží; značka cíle není (nesplněný cíl bez běžící práce, F7), po splnění je. Ikona v menu baru je bez času, v oznamovací oblasti bez zelené tečky jako dnes. Den bez záznamů: pruh ani doplněk popisku nejsou.
- **Přístupnost:** pruh je dekorace, informaci nese textový řádek. Tooltip na pruhu „Dnes 7 h 42 min · zbývá 18 min“.
- **Testy:** `TodayOverview` počítá dnešek i při jiném zvoleném dni v hlavním okně; prázdný den dá `null` / nic se neukáže.
- **Zjištění (implementace):** pruh kreslí malý control `DayStrip` (podklad, segmenty, značka cíle), ne `DayTimeline`: kompaktní režim by v něm musel vypnout skoro všechno. `MainViewModel.TodayOverview` se staví z položek, které načte „Pokračovat“, a obnovuje se v `UpdateRunningRows`, tedy každou sekundu, když práce běží, každou minutu, když neběží, a po změně nastavení. Text vpravo je `TodayGoalDisplay`, přesčas má `OvertimeText`. Na nečinné kartě má přesčasovou barvu celý doplněk popisku i s tečkou. Ověřeno jen headless testy, ne vizuálně na Windows ani na Macu.

## Akceptační kritéria

- macOS: světlý i tmavý vzhled odpovídá screenshotům (rozměry ±2 px, barvy z tokenů). Přepnutí vzhledu systému se projeví bez restartu.
- Windows a Linux podle [windows-redesign.md](windows-redesign.md).
- `dotnet build` bez warningů (`TreatWarningsAsErrors`), `dotnet test` zelený včetně `WorkTracker.Architecture.Tests`.
- Ovladatelné klávesnicí: Tab projde toolbar, pole a tabulku; Enter v poli spustí práci; Esc zavře sheet; `⌘,` otevře Nastavení.
- Kontrast textu min. 4,5:1 (sekundární texty v tokenech na to jsou vybrané, neměň je na světlejší).
- `docs/user-guide.md` popisuje nový vzhled na macOS (sekce Avalonia GUI) a nový formát trvání.

## Mimo rozsah

- Liquid Glass efekty s lomem světla, animace pozadí, vlastní shadery.
- Skrývání sidebaru (ikona je jen vizuál), změna velikosti okna.
- U denního cíle: systémové oznámení při splnění, týdenní cíl v hlavním okně, cíl podle dne v týdnu.
- Jakékoli změny v Application, Domain, Infrastructure a pluginech, kromě R6 a R7.
- Lokalizace názvů, popisků a polí pluginů (texty pluginů zůstávají anglicky; české popisy v návrhu Pluginů jsou jen ilustrace, použij `Description` z pluginu).
- Tmavá a tónovaná varianta ikony macOS 26 přes asset katalog (`app-macos-dark.svg` je připravená pro pozdější krok).

## Zjištění

Spike F0 jako samostatný krok neproběhl. Body 2, 6 a 7 jsou ověřené čtením zdrojáků Avalonie níže; zbytek kód řeší takto a na Macu je neověřený:

- **1 — vibrancy:** okna mají `TransparencyLevelHint="AcrylicBlur"` (styl `Window` v `Resources/Platforms/MacOS/Styles.axaml`), sidebar má poloprůhledný `SidebarBackground` a obsah neprůhledný `AppBackground`. Neaktivní okno a „Snížit průhlednost“ se nezkoušely.
- **3 — `+tnum`:** číslice stejné šířky nastavuje třída `TextBlock.num` ve sdílených stylech, písmo těla je `.AppleSystemUIFont`.
- **4 — barva zvýraznění:** `AppearanceService` bere `PlatformSettings.GetColorValues().AccentColor1` a překreslí akcent při `ColorValuesChanged`; když systém barvu nedá, použije výchozí modrou macOS.
- **5 — sheet:** nativní sheet se nezkoušel. Úprava záznamu i odeslání worklogů jsou v `DialogHost` hlavního okna (záložní řešení z F3), list u horního okraje je věc stylů macOS.

### F6: dialog odeslání worklogů

Obsah je stejný `SubmitWorklogForm` jako na Windows (viz *Zjištění* v [windows-redesign.md](windows-redesign.md)); na macOS ho `DialogService` dá do `DialogHost` hlavního okna s třídou `wide` (sheet 840, zaoblení 16, bez ztmavení) a hlavní okno předtím přenese do popředí. Dokud je sheet otevřený, `ShowSettingsDialogAsync` Nastavení neotevře (mohla by vyměnit plugin uprostřed odesílání). Segment módu je `RadioButton` s vlastní šablonou, pop-up pluginu sdílí styl s Nastavením (`ComboBox.popUp`). Počet řádků bez ticketu ve stavovém řádku je zvláštní vlastnost `MissingFieldsStatus`, `StatusMessage` je jen počet vybraných (Windows ho má v InfoBaru). `WarningText` je nově `#A05A00` / `#FFB340`: kontrast 5,3:1 na bílé a 4,8:1 na `DialogBackground`. `TextTertiary` je ve světlém vzhledu `#707075`, ať má kontrast aspoň 4,5:1 i na střídavém řádku: 4,9:1 na bílé a 4,5:1 na `#F5F5F7` (předtím `#737378` jen 4,3:1); tmavé `#94949A` má 5,5:1 na `#1E1E21` a 4,9:1 na střídavém řádku. Editovaná buňka má focus ring 3 px jako ostatní pole (revize u F3). Sheet odesílání má odsazení shora 46 (ostatní sheety 60), obyčejná tlačítka dialogů mají slabou výplň jako `--btn` v prototypu (`RowSelectedBackground`). Dokud odesílání běží, sheet nezavře `Esc` ani zavření hlavního okna. Tučnost ticketů je v prototypu 600 a tak je i ve stylu; vypadá-li ticket tučněji, je to písmo: bez SF Mono (mimo Mac) se bere JetBrains Mono, které má jen Regular a Bold.

Neověřeno, ověř na Macu: sheet v reálném okně (výška podle obsahu, dlouhý týden se posouvá v tabulce), vzhled segmentu a pop-upu proti `Submit.png`, klávesnice (Tab, mezerník, Enter/Esc v buňce, Esc zavře sheet), `⌘,` při otevřeném sheetu.

### Bod 2: výška titlebaru a semafor

Ověřeno čtením zdrojáků Avalonie na tagu `release/12.2.1`: `ExtendClientAreaTitleBarHeightHint` jen řekne obsahu, jak vysoký má titlebar být (`AutoFitContentView SetTitleBarHeightHint`); tlačítka semaforu Avalonia neposouvá a zůstávají ve výšce běžného titlebaru. Hlavní okno si proto po otevření nastaví prázdný `NSToolbar` ve stylu `NSWindowToolbarStyleUnified` bez oddělovací linky (`Services/MacOS/UnifiedTitleBar.cs`): titlebar s unified toolbarem je vysoký 52 bodů a semafor v něm vystředí systém.

Neověřeno, ověř na Macu: semafor je svisle na středu 52px lišty; horních 52 bodů okna dál reaguje na klik (tlačítka toolbaru) a okno jde za lištu přetáhnout; pod lištou není linka; chování při skrytí do menu baru a opětovném zobrazení.

### Body 6 a 7: menu bar

Ověřeno čtením zdrojáků Avalonie na tagu `release/12.2.1` (`native/Avalonia.Native/src/OSX/`) a dekompilací `Avalonia.Native.dll` 12.2.1. Na Macu zatím nic z toho neběželo.

- **6 — klik a pozice:** `AvnTrayIcon` (`trayicon.mm`) vytvoří `NSStatusItem` s `NSSquareStatusItemLength` a nastavuje mu jen obrázek, menu, viditelnost, tooltip a příznak šablony (`IAvnTrayIcon`: `SetIcon`, `SetMenu`, `SetIsVisible`, `SetToolTipText`, `SetIsTemplateIcon`). Tlačítku nenastaví target ani action, takže `TrayIcon.Clicked` na macOS nepřijde, a pozici ikony ani nativní handle Avalonia nevydá. Proto vlastní `NSStatusItem` přes Objective-C runtime (`Services/MacOS/StatusItem.cs`) a `TrayIcon` se na macOS vůbec nevytváří (`MenuBarIconService`).
- **7 — text vedle ikony:** přes `TrayIcon` nejde, rozhraní žádný titulek nemá. Vlastní `NSStatusItem` ho umí (`button.title`), položka má proměnnou šířku (`NSVariableStatusItemLength`). Při probíhající práci ukazuje `MenuBarIconService` vedle ikony uběhlý čas (`0:42`) číslicemi stejné šířky a přepisuje ho, když přeskočí minuta.
- **Souřadnice:** Avalonia.Native má obrazovky i polohu oken v bodech: `Screens.mm` vrací `frame`/`visibleFrame` s osou Y otočenou podle `NSMaxY` první obrazovky z `[NSScreen screens]` a `Scaling = 1`, `TopLevelImpl.DesktopScaling` je `1.0` a `SetPosition` volá `setFrameTopLeftPoint` se stejným převodem. Rámeček položky (`button.window.frame`) se proto převede jen otočením osy Y (`TrayFlyoutPlacement.FromCocoaScreen`).
- **Rámeček okna panelu:** `WindowDecorations="None"` dává okno `NSWindowStyleMaskBorderless` s `setHasShadow:NO` (hranaté rohy, rozmazání by vyplnilo i rohy), `BorderOnly` okno s titulkem a `NSWindowStyleMaskFullSizeContentView`, se stínem, skrytým titulkem a bez semaforu. `AcrylicBlur` ukáže pod obsahem `NSVisualEffectView` s `NSVisualEffectBlendingModeBehindWindow` a materiálem `NSVisualEffectMaterialHUDWindow`. Panel proto používá `BorderOnly`; zaoblení pak dělá systém, takže poloměr 14 ze specifikace platí jen přibližně.

Neověřeno, ověř na Macu:

- Položka se objeví v menu baru s šablonovým obrázkem 18 bodů, přepíná ikonu podle běžící práce a ukazuje tooltip.
- Klik (levý i pravý, na stisk) otevře panel přímo pod ikonou, vodorovně na jejím středu a uvnitř obrazovky; na druhém monitoru pod jeho menu barem. Druhý klik ho zavře a hned znovu neotevře.
- Panel dostane fokus do pole rychlého startu, zavře ho `Esc` a klik mimo něj; `⌘,` otevře Nastavení. `⌘Q` panel sám neobsluhuje: výchozí aplikační menu Avalonie má položku Quit s touto zkratkou (`AvaloniaNativeMenuExporter`), ověř, že aplikaci ukončí.
- Okno s `BorderOnly`: zaoblené rohy, stín, sklo ořízlé do rohů, bez titulku; nejde přetáhnout za horní pruh, kde by byl titulek.
- Materiál `HUDWindow` pod `FlyoutTint` ve světlém i tmavém vzhledu odpovídá `MenuBar.png` / `MenuBar-Dark.png`.
- Po zavření panelu klávesou `Esc` nebo druhým klikem se skrytým hlavním oknem se aplikace skryje (`[NSApp hide:]`), aby klávesnici dostala zpět předchozí aplikace; ověř, že se to stane a že další klik na ikonu panel zase otevře.
- Panel nad aplikací na celé obrazovce a na jiné ploše (Spaces): Avalonia nastavuje `NSWindowCollectionBehaviorCanJoinAllSpaces | FullScreenAuxiliary` jen dialogům, panel si po zobrazení nastaví `MoveToActiveSpace | FullScreenAuxiliary` (`Services/MacOS/MenuBarPanel.cs`). Ověř, že se otevře na aktuální ploše a nepřepne na plochu hlavního okna.
- `StatusItemProbeTests` na `macos-latest` (vlastní proces kvůli hlavnímu vláknu) projde: položka, obrázek, tooltip, rámeček, akce, skrytí a uvolnění.
