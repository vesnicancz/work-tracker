# Windows 11 nativní vzhled

**Stav:** F12 (dialogy), F13 (stavy hlavního okna) a F14 (klávesové zkratky, v rozsahu rozhodnutém 2026-12-14, viz F14 v [macos-redesign.md](macos-redesign.md)) dodané 2026-12-14. F11 (nabídka v oznamovací oblasti) přidána 2026-12-14, zatím nedodaná. F9 (ostatní záložky Nastavení) a F10 (ikona) přidány 2026-12-10, zatím nedodané. Ikona: koncept A potvrzen 2026-12-14, jeden znak pro všechny systémy; ikona v oznamovací oblasti zůstává barevná, při běžící práci se zelenou tečkou. F7 (denní cíl) a F8 (návrhy práce) přidány 2026-12-10. Rozhodnutí W1–W5 potvrzena 2026-12-09, dialog odeslání (F6) přidán 2026-12-10 s rozhodnutími R6 a R7 z macOS plánu (potvrzena tentýž den). Všechny části *Pořadí dodávky* jsou dodané (2026-12-10). Petr odložil: znění Pomodora v panelu z oznamovací oblasti a rozdělení kliků na ikonu v oznamovací oblasti (levý klik okno, pravý klik flyout); odložené body macOS jsou ve [stavu macOS plánu](macos-redesign.md). Odkazy do kódu ověř proti aktuálnímu stavu.

Sesterský plán k [macos-redesign.md](macos-redesign.md). Obě platformy mají stejný obsah a stejné nové funkce, liší se jazykem ovládání. Co je společné, je popsané tam a tady se na to jen odkazuje — **implementuje se jednou pro obě platformy**.

Vizuální návrh je na canvasu na stránce *Windows* (soukromý, otevře ho jen Petr): https://claude.ai/artifact/7H7qgBVZef2dpZu3MNn7rk. Pro implementaci máš v [`windows-redesign/`](windows-redesign/):

- `screenshots/*.png` — obrazovky 1:1 (okno 1100×720 na ploše s hlavním panelem). Na ty se dívej jako první.
- `prototype/*.dc.html` — zdroj návrhu (HTML s inline styly). Samostatně se nevykreslí, ale jsou v něm přesné rozměry, barvy a texty. Barvy pro světlou a tmavou variantu jsou na konci souboru v `renderVals()` (objekty `L` a `D`).

| Soubor | Obrazovka |
|---|---|
| `Win-Main.png`, `Win-Main-Dark.png` | Hlavní okno |
| `Win-Tray.png`, `Win-Tray-Dark.png` | Flyout z oznamovací oblasti |
| `Win-Dialog-Dark.png` | Úprava záznamu jako ContentDialog |
| `Win-Settings.png`, `Win-Settings-Dark.png` | Okno Nastavení |
| `Win-Submit.png`, `Win-Submit-Dark.png` | Odeslání worklogů, časový režim, jeden den |
| `Win-Submit-Agg.png`, `Win-Submit-Agg-Dark.png` | Odeslání worklogů, agregovaný režim, celý týden |
| `Win-Goal.png`, `Win-Goal-Dark.png` | Denní cíl v přehledu dne, ještě nesplněný |
| `Win-Goal-Done.png`, `Win-Goal-Done-Dark.png` | Denní cíl splněný, přesčas |
| `Win-Sugg.png`, `Win-Sugg-Dark.png` | Návrhy práce ve flyoutu, Jira s hledáním / kalendář |
| `Win-Settings-Fav.png`, `Win-Settings-Fav-Dark.png` | Nastavení → Oblíbené |
| `Win-Settings-Pomo.png`, `Win-Settings-Pomo-Dark.png` | Nastavení → Pomodoro s náhledem cyklu |
| `Win-Settings-Plug.png`, `Win-Settings-Plug-Dark.png` | Nastavení → Pluginy, seznam |
| `Win-Settings-Plug-Tempo.png` | Nastavení → Pluginy › Tempo, výsledek testu připojení |
| `Win-Settings-Plug-Mcp-Dark.png` | Nastavení → Pluginy › MCP Server, údaje pro připojení |
| `Win-Settings-About.png`, `Win-Settings-About-Dark.png` | Nastavení → O aplikaci |
| `Win-Icon.png` | Ikona aplikace, hlavní panel a oznamovací oblast |
| `Win-TrayMenu.png` | Nabídka v oznamovací oblasti (pravé tlačítko), nic neběží / běží práce |
| `Win-Dialogs.png`, `Win-Dialogs-Dark.png` | Dialogy: překryv časů, potvrzení smazání, databáze není dostupná, chyba |
| `Win-States-Empty.png`, `Win-States-Empty-Dark.png` | Hlavní okno: dnešek bez záznamů, nic neběží |
| `Win-States-Calendar.png`, `Win-States-Calendar-Dark.png` | Hlavní okno: otevřený kalendář |
| `Win-States-Loading.png` | Hlavní okno: načítání |
| `Win-Settings-Keys.png`, `Win-Settings-Keys-Dark.png` | Nastavení → Zkratky |
| `Win-Tray-Day.png`, `Win-Tray-Day-Dark.png` | Flyout s časovou osou dne (F15) |
| `Win-Tray-Idle.png`, `Win-Tray-Idle-Dark.png` | Flyout, nic neběží, s časovou osou dne (F15) |

## Proč

Před redesignem WorkTracker na Windows kreslil vlastní titlebar, vlastní rámeček se stínem a měl jedenáct barevných motivů. Cíl je, aby na Windows 11 působil jako aplikace psaná ve WinUI: Mica, Fluent ovládací prvky, Segoe UI Variable, systémová barva zvýraznění a světlý/tmavý režim podle systému. Linux dostane stejný vzhled bez Mica a s rámečkem prostředí.

## Principy

- **Fluent, ne kopie konkrétní aplikace.** Materiály (Mica pod oknem, akrylový flyout), vrstvy (obsah na světlejší ploše se zaobleným levým horním rohem), typografie a velikosti ovládacích prvků Windows 11 (výška 32, zaoblení 4, karty 6–8).
- **Platforma přes tokeny a styly, ne přes větvení ve views.** Viz *Mechanismus vzhledu*. `OnPlatform` jen tam, kde se liší obsah (např. text klávesové zkratky).
- **Systémová písma.** `Segoe UI Variable Text` / `Segoe UI Variable Display` (Windows 11), fallback `Segoe UI`, `$Default`. Tickety `Cascadia Mono`, fallback stávající JetBrains Mono. Nic nebalit.
- **Čísla tabulková** (`FontFeatures="+tnum"`), stejně jako na macOS.
- **ViewModely beze změny pravidel**, stejně jako na macOS.

## Mechanismus vzhledu

Původní motivy (11 souborů v `Resources/Themes`, `ThemeManager`, `ThemeCatalog`, vlastní kreslený rámeček) jsou pryč. Nahradilo je:

- **Tokeny na platformu:** `Resources/Platforms/Windows/Tokens.axaml` a `Resources/Platforms/MacOS/Tokens.axaml`. Barvy jsou v `ThemeDictionaries` (Light/Dark), takže světlou a tmavou variantu přepíná Avalonia sama přes `RequestedThemeVariant`, včetně sledování systému. Oba soubory definují stejné klíče (hlídá to test).
- **Styly na platformu:** `Resources/Platforms/<platforma>/Styles.axaml` (rámeček okna, materiál pozadí, později vzhled ovládacích prvků). Sdílené třídy zůstávají v `Resources/Styles/Styles.axaml`.
- **Výběr platformy:** `PlatformDesign.Load` při startu. Views jsou sdílené a odkazují jen na tokeny.
- **Režim a akcent:** `AppearanceService` nastaví variantu (Podle systému / Světlý / Tmavý) a z barvy zvýraznění (systémová nebo pevná z `AccentColorCatalog`) dopočítá `Accent`, `AccentForeground` a `AccentText` tak, aby byly čitelné v obou variantách.
- **Nastavení:** `Appearance` a `AccentColor` místo `Theme`, `FollowSystemTheme`, `LightTheme`, `DarkTheme`. Starý soubor se převede při načtení (`AppearanceMode.Read`).
- **Linux:** bere Windows tokeny, okno je neprůhledné a rámeček včetně titulku kreslí prostředí. Vlastní návrh pro Linux není; kdyby vznikl, je to další složka v `Resources/Platforms`.

## Rozhodnutí (potvrzeno 2026-12-09)

| | Téma | Návrh | Před redesignem |
|---|---|---|---|
| [x] W1 | Nastavení bez Uložit/Zrušit | Jako v Nastavení Windows: každá změna se projeví a uloží hned. Pokud Petr potvrdí R1 pro macOS, dává smysl totéž tady, ať se `SettingsViewModel` nevětví podle platformy. | Změny se ukládají tlačítkem ULOŽIT, motiv a jazyk mají náhled s vrácením. |
| [x] W2 | Motivy na Windows | *Režim aplikace* (Podle systému / Světlý / Tmavý) a *Barva zvýraznění* (Podle Windows nebo pevná barva). Jedenáct motivů je zrušeno na všech platformách. | 11 motivů, „Sledovat systém“ s volbou motivu pro den a noc. |
| [x] W3 | Nové prvky | Totéž co R3a (oblíbené v panelu) a R3b (přehled dne) v macOS plánu. Ekvivalent R3c (čas vedle ikony) na Windows **není**: ikona v oznamovací oblasti text neumí, zůstane odznak stavu a tooltip s časem. | — |
| [x] W4 | Úprava záznamu jako ContentDialog | Dialog se vykreslí uvnitř hlavního okna nad ztmaveným obsahem (smoke layer), viz F3. Stejný mechanismus jako záložní řešení sheetu v macOS plánu (R4) — jeden `DialogHost`, dva vzhledy. | Samostatné modální okno. |
| [x] W5 | Flyout z oznamovací oblasti | **Levý klik** na ikonu otevře flyout (běžící práce, rychlý start, oblíbené, „Pokračovat“, Pomodoro, spodní lišta s akcemi). **Pravý klik** dál otevře stávající kontextové menu. | Levý klik schová/ukáže hlavní okno (`TrayIconService`: `_trayIcon.Clicked += … ToggleMainWindow()`), pravý klik menu. |

## Ikony (potvrzeno 2026-12-09)

Stejná sada jako na macOS: **Lucide**, stroke 1,75 v mřížce 24, kulaté konce a spoje. Pravidla, mapa názvů a srovnání s Material Symbols jsou v sekci *Ikony* v [macos-redesign.md](macos-redesign.md#ikony-potvrzeno-2026-12-09). Na Windows se nepoužívají Fluent UI System Icons ani Segoe Fluent Icons, aby aplikace měla jednu sadu ikon na všech platformách.

## Tokeny

Barvy podle Windows 11 (WinUI 3 výchozí paleta). Žijí v `Resources/Platforms/Windows/Tokens.axaml`; klíč přidaný tam musí dostat i macOS soubor. Sloupec *Klíč* níže vznikl nad starým kontraktem: `TextBright` a `TextMuted` splynuly s `TextPrimary` a `TextSecondary`, `AccentBlue` je `Accent`, `AccentButtonFg` je `AccentForeground`, `TitleBarBackground` je `WindowBackground` a `SidebarBackground` je na Windows průhledné. Klíče, které zatím nic nepoužívá, přidej až s prvním použitím.

| Význam | Klíč | Light | Dark |
|---|---|---|---|
| Pozadí okna (Mica fallback) | `SidebarBackground`, `TitleBarBackground` | `#EEF1F6` | `#1D2129` |
| Vrstva obsahu | `AppBackground` | `#F9F9FB` + linka `#000` @ 6 % | `#272A31` + linka `#000` @ 25 % |
| Karta | `CardBackground` / `CardBorder` | `#FFF` @ 72 % / `#000` @ 6 % | `#FFF` @ 5 % / `#FFF` @ 7 % |
| Text | `TextPrimary`, `TextBright` | `#1A1A1A` | `#FFFFFF` |
| Sekundární text | `TextSecondary`, `TextMuted` | `#5E5E5E` | `#C5C5C5` |
| Oddělovač hlavičky / řádků | `SeparatorColor` / nový `RowSeparator` | `#000` @ 8 % / 5 % | `#FFF` @ 8 % / 5 % |
| Vybraný řádek | `RowSelectedBackground` + nový `SelectionIndicator` | `#000` @ 4,5 % + proužek akcent 3×16 | `#FFF` @ 7 % + proužek akcent |
| Akcent (výplň / text na výplni) | `AccentBlue` / `AccentButtonFg` | `#005FB8` / `#FFFFFF` | `#60CDFF` / `#000000` |
| Akcent (text) | `AccentText` | `#005FB8` | `#60CDFF` |
| Ticket CORE a další projekty | `CategoryText2`–`CategoryText6`, odvozuje `AppearanceService` z `CategoryFill2`–`CategoryFill6` | — | — |
| Ovládací prvek | `InputBackground` / `InputBorder` | `#FFF` @ 75 % / `#000` @ 8 %, spodní linka `#000` @ 45 % | `#FFF` @ 6 % / `#FFF` @ 8 %, spodní linka `#FFF` @ 55 % |
| Zelená / text / tint | `SuccessGreen` / `SuccessText` | `#0F7B0F` / `#0F7B0F` / `#DFF6DD` | `#6CCB5F` / `#6CCB5F` / `#6CCB5F` @ 16 % |
| Červená (tlačítko Zastavit) | `DangerRed` | `#C42B1C`, text bílý | `#C42B1C`, text bílý; ikony `#FF99A4` |
| Pomodoro práce | `PomodoroWorkForeground` | `#F7630C` (text `#9D4100`) | `#F7630C` (text `#FFB066`) |
| Hvězda oblíbených | `FavoriteStar` | `#E8A200` | `#FFB900` |

Akcent podle Windows se bere z `PlatformSettings.GetColorValues().AccentColor1` a reaguje na `ColorValuesChanged`. Ve tmavém režimu Windows pro výplně používá světlejší odstín akcentu (u výchozí modré `#60CDFF`) s černým textem; odstíny dopočítává `AccentPalette` posunem světlosti (výchozí `#0078D4` dá zhruba `#005FB8` a `#60CDFF`).

Typografie: tělo 14, popisky a sekundární text 12, titulek stránky 20 semibold (Nastavení 28), časovač v panelu 38 semibold, celkový čas 24 semibold. Rozměry: titlebar 48, ovládací prvky 32, řádek tabulky 38, položka navigace 34–36, zaoblení prvků 4, karet 6–8, okna 8.

## Fáze

### F0 — Spike (bez merge do masteru)

Ověř v Avalonii 12.2 na Windows 11 (a co se stane na Windows 10). Výsledek zapiš sem do sekce *Zjištění*.

1. **Mica a nativní rámeček.** `TransparencyLevelHint="Mica"` + `WindowDecorations="Full"` + `ExtendClientAreaToDecorationsHint="True"` s výškou titlebaru 48. Dostaneme nativní zaoblené rohy, stín, Mica a nativní tlačítka minimalizovat/zavřít (bez maximalizovat, `CanMaximize="False"`)? Pak odpadá dnešní vlastní rámeček (`WindowOuterMargin`, `WindowBoxShadow`, vlastní `MinimizeButton`/`CloseButton`) — pro Windows obdobně jako `App.ApplyNativeWindowChrome()` na macOS. Na Windows 10 Mica není: ověř fallback na neprůhledné `#EEF1F6` / `#1D2129`.
2. **Fluent ovládací prvky.** Stávající `FluentTheme` v Avalonii je blízko WinUI. Zvaž knihovnu FluentAvaloniaUI (ContentDialog, NavigationView, SettingsExpander, InfoBadge) — **jen pokud má verzi pro Avalonia 12**; jinak postav z běžných prvků a stylů. Rozhodnutí zdůvodni.
3. `FontFeatures="+tnum"` se Segoe UI Variable.
4. Systémová barva zvýraznění a její odstíny přes `PlatformSettings`.
5. **Flyout (W5):** pozice nad ikonou v oznamovací oblasti. Avalonia nedává polohu ikony; použij roh pracovní plochy podle `Screens` (rozdíl `Bounds` a `WorkingArea` prozradí, na které hraně je hlavní panel) na obrazovce, kde je kurzor. Okno bez dekorací, `Topmost`, zavře se při ztrátě fokusu, akrylové pozadí (`TransparencyLevelHint="AcrylicBlur"`).

### F1 — Tokeny a nativní rámeček

Nový mechanismus (viz výše), nativní rámeček s Mica, zrušení starých motivů a převod nastavení. Bez změny layoutu. Hotovo, když stávající okna vypadají čistě ve světlé i tmavé variantě.

### F2 — Hlavní okno

Podle `Win-Main.png` / `Win-Main-Dark.png`. Layout sdílej s macOS tam, kde to jde (stejný `MainViewModel`, stejné sekce); liší se jen vzhled a pár prvků níže.

- **Titlebar 48:** ikona aplikace 16 + „WorkTracker“ 12, nativní tlačítka vpravo. Celá plocha titlebaru jde chytit a táhnout.
- **Levý panel 280 px přímo na Mice:**
  - Karta *Běží*: odznak „● Běží od 16:30“ (zelený tint, výška 22, plně zaoblený), časovač, ticket a popis, plné červené tlačítko *Zastavit práci*.
  - *Nová práce*: popisek nad polem, pole, pod ním akcentové tlačítko *Zahájit práci* (na Windows je tlačítko vidět, ne jen Enter).
  - Karta *Pomodoro*: kroužek 44 s „2/4“ uvnitř, „Pomodoro“ a pod tím „Práce · 14:07“, ikonová tlačítka přeskočit a zastavit.
  - (W3) *Oblíbené*.
  - Dole položky *Odeslat worklogy* a *Nastavení* ve stylu NavigationView.
- **Vrstva obsahu:** pozadí `AppBackground`, linka nahoře a vlevo, zaoblení 8 jen vlevo nahoře.
- **Záhlaví:** titulek „Záznamy práce“ 20 semibold a pod ním dlouhé datum 12. Vpravo `‹` [datum s ikonou kalendáře = `CalendarDatePicker`] `›`, tlačítko *Dnes*, svislý oddělovač, ikonová tlačítka *Obnovit* a *Návrhy*, akcentové *+ Nový záznam*.
- (W3) **Přehled dne** jako karta, data a pravidla viz F5 v macOS plánu.
- **Tabulka:** bez svislých čar, mezi řádky jemná linka `RowSeparator`, řádek 38. Ticket mono semibold (v barvě projektu z přehledu dne, bez ticketu „—“), popis s výpustkou, Začátek, Konec (běžící „běží“), Trvání vpravo (`30 min`, `1 h 45 min`, běžící `H:MM:SS` zeleně). Akce (▶ zeleně, ✎, 🗑 červeně) na řádku pod myší a na vybraném. Vybraný řádek: jemná výplň a akcentový proužek vlevo. Běžící řádek: zelená tečka u ticketu a tučný popis. Sloupec *Stav* zmizí.
- **Spodní řádek 36:** „8 záznamů · 1 běží“ vlevo, „Celkem 7 h 42 min“ vpravo.
- Toasty restyluj na InfoBar (proužek se stavovou barvou, ikona, text) dole uprostřed. Logika beze změny.

### F3 — Dialogy

- **Úprava záznamu (W4)** podle `Win-Dialog-Dark.png`: šířka 480, zaoblení 8, nad smoke vrstvou (černá @ 30 %, `SmokeFillColorDefault` WinUI v obou variantách) uprostřed okna. Titulek 20 semibold; popisky nad poli; DatePicker jako tři segmenty (den / měsíc / rok) a TimePicker dva segmenty (hodiny / minuty); checkbox *Nastavit čas ukončení*; pod koncem „Trvání …“. Spodní pruh tmavší (`#202020` / `#F3F3F3`) s tlačítky stejné šířky *Uložit* (akcent) a *Zrušit*. Enter = Uložit, Esc = Zrušit. Validace a dialog překryvu beze změny.
  - Implementace: overlay uvnitř `MainWindow` řízený z `DialogService` přes `TaskCompletionSource`, kontrakt `IDialogService` beze změny. **Jeden host pro macOS sheet i Windows ContentDialog**, liší se jen šablonou. Když je okno skryté (globální zkratka, tray), nejdřív se ukáže.
- **Nastavení** podle `Win-Settings.png`: okno 820×660, titlebar 48 s „Nastavení“ a jen tlačítkem zavřít. Vlevo navigace 220 (Obecné, Oblíbené, Pomodoro, Pluginy, O aplikaci; vybraná položka má výplň a akcentový proužek). Vpravo vrstva obsahu s titulkem stránky 28 semibold, skupinami (14 semibold) a kartami 56+ px: ikona 20, název 14, popis 12 sekundárně, ovládací prvek vpravo (ComboBox min. 200 px, ToggleSwitch s textem Zapnuto/Vypnuto vlevo). Ostatní stránky ve stejném stylu (Pluginy: karta na plugin s rozbalováním, jako SettingsExpander). Tlačítka Uložit/Zrušit mizí (W1).
- `MessageBoxWindow`: jen nové tokeny a nativní rámeček, bez změny layoutu; může na Windows rovnou použít ContentDialog host z W4. Dialog odeslání worklogů má vlastní návrh (F6), návrhy práce taky (F8, `SuggestionsWindow` jako okno zaniká).
- **Revize jednotného vzhledu (2026-12-15):**
  - *Rozhodnutí:* smoke pod dialogem je `SmokeFillColorDefault` WinUI, černá @ 30 % (`#4D000000`) ve světlém i tmavém, místo dřívějších 42 %.
  - *Rozhodnutí:* zaměřené textové pole vypadá všude stejně jako ve WinUI: tenký okraj `InputBorder` se spodní hranou tmavší (`InputBorderRest`, `#000` @ 45 % / `#FFF` @ 55 % podle tabulky tokenů), při fokusu spodní hrana 2 px v akcentu (`InputFocusBorder`, odvozuje `AppearanceService`). Platí pro formuláře, pole pluginů, hledání v návrzích, buňky odeslání, rychlý start, Oblíbené i číselník Pomodora; plný akcentový okraj a samostatné prvky `Border.focusLine` a `Border.cellUnderline` zanikly. *Zjištění:* hrana je přechod s absolutními souřadnicemi otočený transformací (jako `TextControlElevationBorderBrush` ve WinUI), drží tedy při každé výšce pole.
  - *Rozhodnutí:* zatržítka, přepínače a akcentová tlačítka berou výplň a popředí z tokenů `Accent` / `AccentForeground` (`AppearanceService` přepisuje klíče Fluent tématu). *Zjištění:* Fluent je kreslil zvolenou barvou s bílou, v tmavém tedy `#0078D4` s bílou vedle akcentu `#60CDFF` s černou; u akcentového tlačítka Fluent v klidu přebíjel styl aplikace v šabloně.
  - *Zjištění:* hlavní okno (1100×720, nemění velikost) se na 1920×1080 při 150 % (pracovní plocha asi 672 bodů) nevešlo nad hlavní panel. Hlavní okno i Nastavení (820×660, na Linuxu navíc titulek systému) se po otevření omezí na pracovní plochu obrazovky bez rámečku a případně posunou dovnitř (`ScreenFit`, sdílené s dialogem odeslání).

### F4 — Flyout z oznamovací oblasti (W5)

Podle `Win-Tray.png`. Šířka 360, zaoblení 8, akrylové pozadí, 12 px nad hlavním panelem u jeho pravého okraje.

- Obsah: karta běžící práce (odznak, čas 28, ticket a popis, červené *Zastavit*) → pole rychlého startu s akcentovým ▶ → *Oblíbené* (hvězda = start, tužka = šablona, otevře dialog) → *Pokračovat* (poslední 2–3 dokončené záznamy s jiným ticketem než běžící, klik = `StartWorkFromHistory`) → Pomodoro → spodní lišta: *+ Nový záznam* vlevo, vpravo ikony Otevřít WorkTracker, Odeslat worklogy, Nastavení, Ukončit.
- Bez běžící práce karta ukáže „Nic neběží“ a celkový čas za dnešek (návrh pro tento stav není, drž se stylu karty).
- Časovou osu dne v kartě přidává F15.
- Klávesnice: Esc zavře, Tab prochází prvky, Enter v poli spustí práci.
- Data a příkazy z `MainViewModel` / tray orchestrace, žádná nová logika. „Pokračovat“ je sdílené s macOS panelem z menu baru (F4 v macOS plánu).
- Pravý klik a kontextové menu (`NativeMenu`) zůstávají, jen ikony v něm převeď na Lucide ikony místo Material ikon z `RenderMenuIcon`; barva podle významu položky zůstává (rozhodnuto 2026-12-10, jednobarevné menu se hůř četlo) (viz *Ikony* v [macos-redesign.md](macos-redesign.md#ikony-potvrzeno-2026-12-09)).

### F5 — Nové funkce (W3)

Viz F5 v macOS plánu. Implementace je společná; na Windows je jen jiný vzhled karty.

### F6 — Dialog odeslání worklogů

Podle `Win-Submit.png` / `Win-Submit-Dark.png` (časový režim, jeden den) a `Win-Submit-Agg.png` / `Win-Submit-Agg-Dark.png` (agregovaný režim, celý týden). Obsah, chování, stavy, klávesnice a rozhodnutí **R6** (záznamy bez ticketu předem) a **R7** (počet sloučených záznamů) jsou společné a popisuje je F6 v [macos-redesign.md](macos-redesign.md); tady jsou jen rozdíly vzhledu.

- **Forma: samostatné okno, ne ContentDialog.** ContentDialog je ve Windows pro krátký obsah a tabulka se do něj nevejde. Okno 880×600 (s týdnem až 880×720), Mica, zaoblení 8, modální k hlavnímu oknu a posunuté přes něj, titlebar 48 s ikonou `cloud-upload` a „Odeslat worklogy“, jen tlačítko zavřít. Bez podtitulku; vysvětlení jde do InfoBaru.
- **Řádek voleb:** `CalendarDatePicker` (den „9. 12. 2026“, týden „7.–13. 12. 2026“), `CheckBox` *Celý týden*, `RadioButton` *Časový* / *Agregovaný* vedle sebe, vpravo „Odeslat do“ a `ComboBox` min. 190 px.
- **InfoBar (warning)** pod volbami, jen když jsou v náhledu chybné řádky: tučně počet („2 záznamy nemají ticket.“) a vysvětlení („Tempo je nepřijme, proto nejsou vybrané. Ticket můžeš doplnit přímo v tabulce.“, název pluginu z `SelectedProvider`). V agregovaném režimu přidává větu o sčítání. Pozadí `WarningTint`, ikona v kruhu, zaoblení 4.
- **Tabulka** na vrstvě obsahu (karta, zaoblení 8): checkbox 20 px (akcentový, zatržení v `AccentForeground`), linky mezi řádky `RowSeparator`, žádné střídání. Řádek 36 (agregovaně 34), hlavička 12 semibold sekundární. Prázdný ticket (R6) je rovnou `TextBox` „Doplň ticket“ s červeným okrajem (`DangerText`), editovaná buňka `TextBox` s akcentovou spodní linkou 2 px (jednotný fokus polí, revize u F3). Nadpis dne 14 semibold, „vybráno …“ 12 vpravo.
- **Patička** jako u dialogů Windows: tmavší pruh (`DialogFooterBackground`), padding 16/24. Vlevo *Obnovit* (`rotate-ccw`, bez pozadí) a stav „5 ze 7 vybráno“, vpravo „Celkem **5 h 45 min**“, standardní tlačítko *Zavřít* a akcentové *Odeslat 5 záznamů* / *Odeslat 8 worklogů* s `cloud-upload`, obě min. 110 px.

### F7 — Denní cíl v přehledu dne

Podle `Win-Goal.png` / `Win-Goal-Dark.png` a `Win-Goal-Done.png` / `Win-Goal-Done-Dark.png`. Data, chování, stavy a testy popisuje F7 v [macos-redesign.md](macos-redesign.md); tady jen rozdíly.

- Lišta průběhu 96×4 px, štítek „Splněno v …“ se zaoblením 4 (styl InfoBadge), číslice celkového času písmem `Segoe UI Variable Display`.
- Tokeny: `AccentTint` (`#005FB8` @ 10 % / `#60CDFF` @ 16 %), `OvertimeFill` `#F7630C` v obou variantách, `OvertimeText` (`#9D4100` / `#FFB066`). Čára cíle a přerušovaný obrys v barvě `Accent` (`#005FB8` / `#60CDFF`).
- Osa má výšku 20 a segmenty zaoblení 3, jako dnes na Windows.

### F8 — Návrhy práce

Podle `Win-Sugg.png` (Jira s hledáním) a `Win-Sugg-Dark.png` (kalendář). Obsah, chování, klávesnice a stavy popisuje F8 v [macos-redesign.md](macos-redesign.md); tady jen rozdíly vzhledu.

- **Forma:** Fluent flyout 400 px pod tlačítkem se žárovkou, bez šipky, akrylové pozadí (`FlyoutBackground`), zaoblení 8, stín flyoutu, padding 14/12/10. Tlačítko se žárovkou je po dobu otevření ve stisknutém stavu (výplň jako hover).
- **Záhlaví:** „Návrhy“ 14 semibold a datum „9. 12. 2026“ 12 sekundárně, vpravo Obnovit 32×28.
- **Zdroje:** SelectorBar: položka s ikonou, názvem a počtem, výška 36; vybraná je semibold s akcentovou čárkou 16×3 pod sebou.
- **Hledání:** TextBox 32 px, vpravo křížek a lupa, fokus akcentovou spodní linkou 2 px.
- **Řádky** 38 px, zaoblení 4, písmo 14; sloupec vlevo 100 px; vybraný řádek má jemnou výplň (`RowHoverBackground`) a akcentový proužek 3×16 vlevo jako navigace (ne plnou akcentovou výplň jako na Macu).
- Patička 12 px.

### F9 — Ostatní záložky Nastavení

Podle `Win-Settings-Fav*.png`, `Win-Settings-Pomo*.png`, `Win-Settings-Plug*.png` a `Win-Settings-About*.png`. Obsah, data a nové funkce (náhled cyklu Pomodora, seskupení pluginů, kopírování verze, texty) popisuje F9 v [macos-redesign.md](macos-redesign.md); tady jen rozdíly vzhledu. Stránky používají stejné karty (`SettingsCard`, min. výška 56–64, ikona 20, titulek 14 a popis 12) jako *Obecné*.

- **Oblíbené**
  - Nad seznamem vpravo ikonová tlačítka 32×32 Posunout nahoru, Posunout dolů, Odebrat (`arrow-up`, `arrow-down`, `trash-2`) a akcentové „Přidat“ s `plus`. Na Windows tlačítka pro pořadí zůstávají (přetažení funguje taky, `Alt+↑/↓` jako zkratka).
  - Seznam v kartě, řádek 40, vybraný řádek má jemnou výplň a akcentový proužek 3×16 vlevo jako navigace.
  - Úprava jako karty: Název, Tiket (monospace), Popis (víceřádkový 64), přepínač šablony se stavem „Zapnuto“. TextBox 280 px, fokus akcentovou spodní linkou 2 px. Zrušit a Uložit pod kartami vpravo.
- **Pomodoro:** `NumberBox` 120 px se spin tlačítky uvnitř (inline), jednotka „min“ za ním. Náhled cyklu jako samostatná karta pod intervaly (segmenty výšky 8 se zaoblením 4, legenda 12 px, souhrn 14 px vpravo).
- **Pluginy** (seznam a podstránka jako Nastavení Windows 11)
  - Úvodní stránka: karty seskupené pod nadpisy druhů. Karta 64: dlaždice 32×32 se zaoblením 6, název a popis, vpravo „Zapnuto/Vypnuto“ s přepínačem (platí hned) a `chevron-right`. Chyba zapnutí nahrazuje popis: `triangle-alert` a text ve `WarningText`.
  - Klik na kartu (mimo přepínač) otevře podstránku: nadpis jako BreadcrumbBar „Pluginy › Tempo Timesheets“ (28 px, „Pluginy“ sekundárně a klikací zpět). `Esc` a `Alt+←` vrací na seznam. Volba jiné záložky v navigaci podstránku zavře.
  - Podstránka: hlavička karty (dlaždice 40, název 16 semibold, popis, verze a autor, přepínač) a pod ní spojená karta s poli (řádek 56, popisek s případným popisem vlevo, TextBox / PasswordBox s tlačítkem odhalení 280 px vpravo). Výsledek testu jako InfoBar (úspěch: `okBg` a `circle-check`, chyba: InfoBar Error). Patička: „Otestovat připojení“ vlevo, „Neuložené změny“ a „Použít“ vpravo.
  - Údaje pro připojení: karta s řádky, hodnota monospace, vpravo tlačítko „Kopírovat“ s `copy`; po kopírování na 2 s „✓ Zkopírováno“ v zelené. Pod kartou 12 px „Token se nikdy nezobrazuje, jen kopíruje.“
- **O aplikaci** (přepracováno 2026-12-14, obsah viz F9 v macOS plánu): hlavička jako karta s ikonou 56 px, „WorkTracker“ 20 semibold Display, pod tím dva řádky 12 px sekundárně „Verze 2.0.0-beta.4“ a „.NET 10.0.1 · Windows 11 Pro 24H2“, vpravo „Kopírovat“ (jako O systému ve Windows). Pod nadpisy *Data* a *Odkazy* spojené karty s řádky 56 (ikona 20, titulek, popis; u dat cesta monospace): Data mají vpravo tlačítko „Otevřít“ (Průzkumník, soubor označí přes `/select,`), cesta datové složky se ukazuje jako `%LOCALAPPDATA%\WorkTracker`. Odkazy mají vpravo `arrow-up-right`. Licence jako samostatná karta s `chevron-right`, otevře ContentDialog se seznamem. Rozhodnutí a zjištění z implementace (systém bez edice a „24H2“, licence v samostatném PR, Otevřít u databáze soubor jen označí) viz F9 v macOS plánu.
- **Revize implementace (2026-12-15, podle Petrových screenshotů z Windows):**
  - *Podstránka pluginu:* TextBox je zhruba 420 px široký, takže popisy polí vlevo se lámou do tří až čtyř řádků („Azure AD App Registration Client ID (requires …)“). Podle návrhu 280 px (`Win-Settings-Plug-Tempo.png`); sloupec popisku dostane zbytek. Jinak odpovídá návrhu. *Zjištění:* pole už 280 px má, screenshot je při škálování 150 % (420 fyzických px); beze změny.
  - *Licence:* `Expander` má výchozí pozadí Fluent tématu, v tmavém skoro černé (`#0A0A0A`) a s ostrým kontrastem vůči dialogu. Hlavička i obsah jako ostatní karty: pozadí `CardBackground`, okraj `CardBorder`, rozbalený obsah `CardFooterBackground`, mezera mezi kartami 4. Patička se Zavřít je v pořádku.

### F10 — Ikona aplikace a ikona v oznamovací oblasti

Podle `Win-Icon.png`. Znak je stejný jako na macOS (`glyph.svg`, jediný zdroj); rozhodnutí a skládání v `render.py` popisuje F10 v [macos-redesign.md](macos-redesign.md).

- **Zdroje** v [`windows-redesign/icons/`](windows-redesign/icons/):
  - `glyph.svg` — společný znak (kopie z `macos-redesign/icons/`).
  - `app.svg` — `glyph.svg` na 94 % bez podkladu. Z ní `app-ico.ico` ve všech velikostech z `render.py` (každá velikost zvlášť, jako dnes).
  - Jednobarevné `tray-*-light.svg` a `tray-*-dark.svg` se **nepoužijí** (rozhodnuto 2026-12-14): ikony aplikací v oznamovací oblasti Windows jsou běžně barevné, jednobarevné jsou jen systémové. `Win-Icon.png` je v dolní části kreslí ještě jednobarevně.
- **Oznamovací oblast:** barevný znak, při běžící práci se zelenou tečkou vpravo dole (kolečko bez symbolu, výřez kolem maskou), v klidu bez ní (rozhodnuto 2026-12-14). `resources/icons/tray-active.svg` a `tray-inactive.svg` vkládají `glyph.svg`; motiv hlavního panelu se nečte.
- Tooltip ikony: „WorkTracker · DEMO-151 · 1:25“, když běží práce, jinak „WorkTracker“.
- Linux používá `app.svg` (hicolor) a stejné ikony do lišty jako Windows. `LinuxDesktopIntegrationService.InstallIcon` dnes existující soubor nepřepisuje, takže by stávající instalace zůstaly u staré ikony: přepsat, když se obsah liší.
- **Testy:** text tooltipu (běží / neběží) a přepsání starší ikony na Linuxu.
- **Ověřit:** měřítko 100/125/150/200 % (16, 20, 24, 32 px), čitelnost na světlém i tmavém hlavním panelu.

### F11 — Nabídka v oznamovací oblasti (pravé tlačítko)

Podle `Win-TrayMenu.png` (světlá i tmavá, nic neběží / běží práce). Na Windows není nabídka nativní Win32 menu: Avalonia 12.2.1 (`TrayIconImpl.OnRightClicked`) otevře vlastní okno bez rámečku (`TrayPopupRoot`, průhledné, `Topmost`) s `MenuFlyoutPresenter` a z každé `NativeMenuItem` udělá běžný `MenuItem` (`NativeMenuBarPresenter.CreateContainerForNativeItem`). **Styly aplikace na ni tedy platí.** Přenáší se jen nadpis (text), ikona (bitmapa), zkratka (`Gesture`), zaškrtnutí, `IsEnabled`, `IsVisible`, tooltip a podnabídka; vlastní obsah položky nejde. Na Linuxu jde nabídka přes DBus a styly se jí netýkají, platí tam jen změny obsahu.

- **Vzhled** (styly ve `Resources/Platforms/Windows/Styles.axaml`, selektory `:is(Window) > MenuFlyoutPresenter` a pod ním `MenuItem`; *Zjištění:* původní selektor `MenuFlyoutPresenter` bral i kontextovou nabídku textového pole (Fluent `TextBox` má `MenuFlyout` s Vyjmout / Kopírovat / Vložit), která pak měla okraj 8 a stín pro bezrámečkové okno i v popupu. Nabídka oznamovací oblasti je obsahem vlastního okna, kontextová nabídka obsahem popupu, selektor teď bere jen tu první):
  - Panel: zaoblení 8, padding 4/0, `MinWidth` 240, pozadí `#F9F9F9` / `#2C2C2C` (nový token `MenuBackground`), okraj 1 px `rgba(0,0,0,.10)` / `rgba(0,0,0,.35)`, stín flyoutu jako u ostatních vyskakovacích prvků. Akryl ne (viz *Mimo rozsah*).
  - Položka: výška 32, okraj 0/4, padding 0/12, zaoblení zvýraznění 4 (hover `RowHoverBackground`), sloupec ikony 16 a mezera 12, text 14. Zkratka vpravo 12 px `TextSecondary` s odstupem 28. Šipka podnabídky `chevron-right` 14.
  - Oddělovač 1 px `Separator` token, okraje 4 nahoře a dole, přes celou šířku.
- **Ikony:** jednobarevné v barvě textu jako kontextové nabídky Windows 11. Barvu mají jen hvězdička oblíbených (`#E5A50A` / `#FCE100`) a Zastavit (`#E0581F` / `#FF8A5C`); zelená pro Nový záznam a červená pro Ukončit z #239 odpadají. Protože nabídka bere jen bitmapu, kreslí se ikony pro aktuální motiv aplikace a při `ActualThemeVariantChanged` se vymění (cache podle symbolu a motivu).
  - **Ostrost (chyba dnes):** `RenderMenuIcon` kreslí `RenderTargetBitmap` 16×16 px při 96 DPI, takže na 150 % a 200 % je ikona rozmazaná. Kreslit v rozlišení podle `DesktopScaling` (např. 32 px s DPI 192 pro 200 %), aby měla 16 DIP a ostré hrany.
- **Obsah a pořadí:**
  1. *Jen když běží práce:* „Zastavit DEMO-151 · 1:25“ (bez ticketu „Zastavit práci · 1:25“, popis se nepřidává). Čas se aktualizuje po minutě i v otevřené nabídce (nadpis je vázaný). Za ní oddělovač. Když nic neběží, položka i oddělovač z nabídky zmizí (dnes je položka šedá). `Separator` z `NativeMenuItemSeparator` nemá vazbu na viditelnost, proto obojí vkládat a odebírat jako oblíbené, ne přes `IsVisible`.
  2. „Nový záznam…“ se zkratkou `Ctrl+Shift+W` (`Gesture`, jen zobrazení; globální zkratka zůstává, jak je).
  3. „Otevřít rychlý panel“ (`panel-bottom-open`), „Otevřít WorkTracker“ (`app-window`).
  4. Oddělovač a oblíbené: hvězdička, u šablony `file-pen` a tři tečky v nadpisu (otevře dialog). Do 6 položek přímo v nabídce, při více prvních 5 a podnabídka „Další oblíbené“ se zbytkem.
  5. Oddělovač, „Nastavení…“ (`settings`, nové; jako `TrayPanelAction.Settings`) a „Ukončit WorkTracker“ (`power`).
- Tři tečky v nadpisech jen u položek, které otevřou okno nebo dialog k dalšímu zadání (Nový záznam…, Nastavení…, šablona…), ne u Otevřít.
- **Linux (rozhodnuto 2026-12-14):** nabídku kreslí desktop přes DBus ve svém motivu, který aplikace nezná, takže ikony v barvě textu podle motivu aplikace by mohly zmizet (světlá aplikace, tmavý panel). Ikony jsou tam středně šedé `#808080`, hvězda a Zastavit si nechávají dnešní střední tóny (`#E5A50A`, `#F06A2B`). Položka „Otevřít rychlý panel“ na Linuxu není (panel tam není) a zkratka u Nového záznamu taky ne (desktop může globální zkratce přiřadit jinou klávesu).
- **Texty:** „Nový záznam…“, šablona „Název…“, „Další oblíbené“ a obě podoby Zastavit mají vlastní klíče (`TrayNewEntry`, `TrayFavoriteTemplate`, `TrayMoreFavorites`, `TrayStopTicket`, `TrayStopWorkRunning`); `NewEntry` bez tří teček sdílí tlačítko v okně, panel i menu na macOS. „Nastavení…“ je `MenuSettings` z nabídky aplikace na macOS. `TrayStopWork` odpadl.
- **Ostrost:** ikony se kreslí pro měřítko hlavní obrazovky, jejíž hlavní panel má oznamovací oblast, pixel na pixel; kreslení pro největší měřítko a zmenšení v položce tah rozmazalo a ikony vypadaly větší. Kreslí se znovu i při změně stavu práce, kdyby hlavní okno vzniklo až po nabídce. Tah je 1,5 jako v návrhu (kontextové nabídky Windows 11), ne 1,75 jako jinde v aplikaci. Zastavit je jako v návrhu plný čtverec 14 × 14 jednotek se zaoblením 2,5 bez obrysu, menší než obrysový `square` ze sady ikon.
- **Testy:** sestavení nabídky (neběží / běží, 0, 6 a 7 oblíbených), text položky Zastavit s ticketem a bez, výměna ikon při změně motivu.
- **Zjištění (implementace):** ověřeno dekompilací Avalonie 12.2.1: `TrayIconImpl.OnRightClicked` dává do `TrayIconMenuFlyoutPresenter` přímo `NativeMenu.Items`, takže otevřená nabídka sleduje přidané a odebrané položky; `NativeMenuItemPresenter` má styl `MenuItem` a nadpis, ikonu, zkratku i viditelnost má vázané. Nabídku sestavuje `TrayMenu` (testovatelná bez ikony v liště); položky vkládá znovu jen při změně jejich sady, minuta mění jen nadpis. Okno nabídky je bez rámečku a průhledné, takže panel kreslí stín sám do okraje 8 px. Šipku podnabídky šablona Fluent nastavuje napevno, zmenšuje ji transformace. Ikona je bitmapa se 96 DPI a počtem pixelů podle měřítka, kterou rámeček ikony položky (16 bodů) zmenší: bitmapu s vyšším DPI `Image` v položce ukázal jen z části a zvětšenou. Hvězda bere token `FavoriteStar` (jako panel a okno), ne `#E5A50A` / `#FCE100` z návrhu; ikona Zastavit nový token `StopIcon`, panel `MenuBackground` a `MenuBorder` (v macOS tokenech jen kvůli stejné sadě klíčů). Ikona rychlého panelu zůstala `panel-bottom` (`panel-bottom-open` v sadě ikon není). Styly ověřeny jen headless renderem stejných ovládacích prvků, ne v oznamovací oblasti.
- **Ověřit na Windows:** měřítko 100/150/200 %, světlý i tmavý motiv aplikace, otevření u ikony v rozbalené oblasti (`^`), klávesnice (šipky, Enter, Esc).

### F12 — Dialogy (hlášky, potvrzení, překryv)

Podle `Win-Dialogs.png` / `Win-Dialogs-Dark.png`. Obsah, texty, mechanismus a testy popisuje F12 v [macos-redesign.md](macos-redesign.md); tady jen vzhled.

- **ContentDialog:** šířka 440–540 (překryv 540), zaoblení 8, padding 24, titulek 20 semibold Display (u varování a chyby vlevo ikona 28: ikona aplikace, nebo červený kruh s `x`), text 14 sekundárně. Patička 24 px na `foot` (`#F3F3F3` / `#202020`) s linkou nahoře, tlačítka 32 px stejně široká, primární vlevo akcentové. Destruktivní Smazat je vlevo červené (`#C42B1C` / `#FF99A4` s tmavým textem), výchozí fokus a `Esc` je Zrušit. Smoke přes okno jako u ostatních dialogů.
- **Překryv:** osa s popisky 12 px, řádky úprav 24px dlaždice se zaoblením 4, ticket Cascadia Mono 13, detail 12. Tlačítka **Upravit a uložit** / Zrušit.
- **Databáze:** cesta v InfoBaru Warning (`triangle-alert`, `cautionBg`). Tlačítka **Zkusit znovu** / Ukončit. Samostatné okno s ikonou aplikace, protože hlavní okno ještě není. Odkaz na výběr jiného souboru se nedělá (viz F12 v macOS plánu).
- **Chyba:** podrobnosti jako sbalený Expander (řádek 40 s „Podrobnosti“ a vpravo „Kopírovat“ s `copy`), obsah Cascadia Mono 12.
- **Zjištění (implementace):** hláška je karta 460, překryv 540. Podrobnosti nejsou Expander z Fluent tématu (ten má šipku vpravo, kde má být Kopírovat), ale rámeček s přepínačem a šipkou vlevo. Červené tlačítko je token `DangerFill` / `DangerFillText` (`#C42B1C` s bílým textem, v tmavém `#FF99A4` s černým). Samostatné okno hlášky má prázdný titulek okna a pozadí dialogu. Mechanismus a texty popisují zjištění u F12 v [macos-redesign.md](macos-redesign.md).

### F13 — Stavy hlavního okna

Podle `Win-States-Empty*.png`, `Win-States-Calendar*.png` a `Win-States-Loading.png`. Chování a texty viz F13 v [macos-redesign.md](macos-redesign.md).

- **Nic neběží:** štítek „Nic neběží“ (výška 22, plně zaoblený, `TimelineTrack`, sekundární text, šedá tečka), Naposledy…, ticket a popis, tlačítko **Pokračovat** standardní (ne akcentové — akcentové je „Zahájit práci“ pod ním).
- **Prázdný den:** `calendar-clock` 48 px sekundárně, titulek 20 semibold Display, text 14 max. 420 px, tlačítka 32 px.
- **Načítání:** kostry se zaoblením 4, řádky 36.
- **Kalendář:** dnešní `CalendarDatePicker` / `Calendar` z Avalonie ve flyoutu pod tlačítkem s datem, jen styly a šablona podle návrhu (viz F13 v [macos-redesign.md](macos-redesign.md)): záhlaví 48 „prosinec 2026“ 14 semibold s `chevron-up` / `chevron-down` 32×32, dny „po … ne“ 12, buňky 36 kruh (dnes akcent s `AccentFg`). Čísla týdnů, tečky a legenda se nedělají.
- **Zjištění (implementace):** výběr data v liště zůstal `CalendarDatePicker` s polem pro datum; jeho popup je kalendář sám, bez stínu. Čísla týdnů vynechává jen ten, kalendář okna odeslání je má. Mechanismus a ostatní stavy popisují zjištění u F13 v [macos-redesign.md](macos-redesign.md).

### F14 — Klávesové zkratky

Podle `Win-Settings-Keys.png` / `Win-Settings-Keys-Dark.png`. Akce, výchozí zkratky, pravidla a model viz F14 v [macos-redesign.md](macos-redesign.md). Rozsah rozhodnutý 2026-12-14 a 2026-12-18 viz tamtéž: záložka Zkratky nevznikla, globální zkratky (Zobrazit okno, Nový záznam) jsou řádky v Obecné a zkratky v aplikaci jsou pevné. Níže je původní návrh.

- Skupiny jako spojené karty s řádky 56, u nadpisu *Globální* vpravo 12 px „Fungují i tehdy, když je WorkTracker na pozadí.“
- **Zkratka jako u PowerToys:** klávesy jako akcentové čipy 28 px (zaoblení 4, mezera 4) a vpravo ikonové tlačítko `pencil` „Změnit zkratku“. Bez zkratky „Nenastaveno“ sekundárně a tlačítko „Nastavit“. Nahrávání přímo v řádku: rámeček s akcentovou spodní linkou 2 px, stisknuté modifikátory jako neutrální čipy a „+ …“, vedle `x` Zrušit. Zamčená zkratka neutrální čipy a `lock`.
- Shoda: řádek pod zkratkou s oranžovým nádechem, `triangle-alert`, text a tlačítka **Nahradit** / Zrušit. Neregistrovatelná globální zkratka: červený text pod názvem (`RegisterHotKey` vrátí chybu).
- Dole „Obnovit výchozí“ s `rotate-ccw` a nápověda 12 px.
- **Zjištění (implementace):** řádek globální zkratky ukazuje klávesy textem („Ctrl+Shift+W“) a vedle tlačítko Změnit, ne čipy a `pencil`; při nahrávání je místo kláves akcentově „Stiskni zkratku…“ a tlačítko Zrušit, chyba je červený řádek pod popisem. Na Linuxu je popis jiný (klávesy přiřazuje desktop) a tlačítko chybí. Zkratky v aplikaci ukazují tooltipy tlačítek lišty a postranního panelu. Mechanismus popisují zjištění u F14 v [macos-redesign.md](macos-redesign.md).

### F15 — Časová osa dne ve flyoutu

Podle `Win-Tray-Day.png` / `Win-Tray-Day-Dark.png` (běží práce) a `Win-Tray-Idle.png` / `Win-Tray-Idle-Dark.png` (nic neběží). Obsah, data, stavy a rozhodnutí viz F15 v [macos-redesign.md](macos-redesign.md); tady jen rozdíly.

- Karta běžící práce se mění na sloupec: dosavadní řádek (čas, ticket, Zastavit), pod ním mezera 12 a časová osa. Odsazení karty 12/14/14 (dole o 2 víc). Flyout vyroste asi o 26 px.
- Textový řádek 12 px, mezera k pruhu 6. Tokeny `TimelineTrack`, `Accent`, `SuccessFill`, `OvertimeText` z Windows sady.

## Akceptační kritéria

- Windows 11: světlý i tmavý vzhled odpovídá screenshotům (rozměry ±2 px, barvy z tokenů). Přepnutí režimu i barvy zvýraznění ve Windows se projeví bez restartu.
- Windows 10: aplikace funguje, Mica a akryl spadnou na neprůhledné barvy, nic se nerozbije.
- Linux: aplikace funguje s Windows tokeny, neprůhledným oknem a rámečkem prostředí.
- Měřítko 100 %, 150 % a 200 %: nic se neořízne, ikony jsou ostré.
- Vysoký kontrast Windows: text zůstane čitelný (aspoň nezmizí do pozadí).
- `dotnet build` bez warningů, `dotnet test` zelený včetně `WorkTracker.Architecture.Tests`.
- Ovladatelné klávesnicí: Tab projde záhlaví, panel a tabulku; Enter v poli spustí práci; Esc zavře dialog i flyout; `Ctrl+Shift+W` beze změny.
- Kontrast textu min. 4,5:1.
- `docs/user-guide.md` popisuje nový vzhled na Windows a změnu levého kliku na ikonu (W5).

## Mimo rozsah

- Vlastní vzhled pro Linux, flyout z oznamovací oblasti na Linuxu (zůstává kontextové menu).
- Maximalizace a změna velikosti okna, Snap Layouts.
- Widgety, Jump List, notifikace s tlačítky.
- Jakékoli změny v Application, Domain, Infrastructure a pluginech, kromě R6 a R7 z macOS plánu.
- Lokalizace textů pluginů (viz *Mimo rozsah* v macOS plánu).
- Akryl pod nabídkou v oznamovací oblasti: okno nabídky má v Avalonii pevně `TransparencyLevelHint = Transparent` a jde poznat jen podle názvu, obcházet to nestojí za to.

## Pořadí dodávky

Společné pro oba plány, každý bod je samostatný PR:

1. Mechanismus tokenů, nativní rámeček, zrušení starých motivů, převod nastavení (F1).
2. Hlavní okno včetně přehledu dne a oblíbených (F2, F5).
3. Dialogový host a úprava záznamu (F3).
4. Nastavení včetně ukládání bez Uložit/Zrušit (F3).
5. Flyout z oznamovací oblasti na Windows (F4).
6. Spike a menu bar na macOS (F0 a F4 v macOS plánu).
7. Dialog odeslání worklogů na obou platformách (F6 v obou plánech). R6 a R7 každé jako samostatný PR před ním.
8. Denní cíl v přehledu dne na obou platformách (F7). Nastavení cíle už je hotové (#240).
9. Návrhy práce jako popover / flyout na obou platformách (F8), včetně odstranění `SuggestionsWindow`.
10. Ostatní záložky Nastavení na obou platformách (F9), Pluginy jako samostatný PR.
11. Ikona aplikace a ikony v menu baru / oznamovací oblasti (F10).
12. Nabídka v oznamovací oblasti (F11).
13. Dialogy na obou platformách (F12); překryv časů jako samostatný PR, potom ostatní hlášky a odstranění `MessageBoxWindow`.
14. Stavy hlavního okna (F13); styly kalendáře jako samostatný PR.
15. Klávesové zkratky (F14): pevné zkratky v aplikaci, potom měnitelná globální zkratka.
16. Stream Deck plugin podle [streamdeck-redesign.md](streamdeck-redesign.md): paleta, ikony druhu na klávesách, nové ikony akcí.
17. Časová osa dne ve flyoutu a v panelu z menu baru (F15 v obou plánech).

## Zjištění

- **Rozšířená klientská oblast (Windows):** Avalonia 12 si do ní kreslí vlastní titulek (`WindowDrawnDecorations`) s názvem, neprůhledným pozadím a tlačítky. Styl pro Windows z něj nechává jen minimalizovat a zavřít. Šablona nastavuje viditelnost názvu a pozadí lišty jako lokální hodnoty, takže je styl přebije jen přes průhlednost a přes zdroj `TitleBarBackgroundBrush`.
- **Tažení okna:** na Windows stačí `WindowDecorationProperties.ElementRole="TitleBar"`; macOS podle něj okno netáhne, takže `WindowTitleBar` a `WindowDragArea` volají `BeginMoveDrag` samy.
- **Ikony Lucide:** `wt:Icon` kreslí cesty z `Controls/LucideIcons.cs` jako čáru s kulatými konci a spoji, škálovanou z mřížky 24 do `Size`; tloušťka v mřížce je konstanta `Icon.StrokeThickness` (1,75 na všech platformách). Cesty jsou převedené z SVG Lucide 1.89.0 z repozitáře lucide-icons (kruhy, obdélníky a čáry přepsané na cesty), licence leží vedle v `Lucide-LICENSE.txt`. NuGet balíček s Lucide pro Avalonia 12 žádný použitelný není. Nová ikona = řádek v `LucideIcons.PathData` a logický název v registru `Icon`; `IconSmokeTests` hlídá, že každý `Symbol="…"` v pohledech a kódu existuje a jeho cesta leží v mřížce. Při spojování cest z SVG pozor: úvodní `m` atributu `d` je absolutní a dvojice za ním relativní, takže se přepisuje na `M x y l …`. `Filled` vyplní tvar barvou čáry (play, stop, skip-next, hvězda oblíbených).
- **Ikony v nativním menu:** `NativeMenuItem` bere jen bitmapu, kterou systém kreslí beze změny na světlém i tmavém menu, proto `TrayIconService` kreslí Lucide ikony do `RenderTargetBitmap` ve středních tónech čitelných na obou: nový záznam zeleně, zastavení oranžově, oblíbené zlatě, oblíbené s úpravou modře, ukončení červeně, ostatní šedě. Šablonový obrázek macOS (`MacOSProperties.IsTemplateIcon`) Avalonia umí jen pro samotnou `TrayIcon`, ne pro položky menu.
- **Šablony s `PART_ContentPresenter`:** stavové styly Fluent tématu hledají prezentér podle tohoto jména a přebarví ho i ve vlastní šabloně. `Button.flat` a řádky seznamu záznamů proto prezentér pojmenovávají jinak.
- **Seznam záznamů:** `ListBox` místo `DataGrid`. Řádek se zaoblením, značkou výběru, akcemi jen pod myší a střídavým pozadím na macOS se v `DataGrid` stylovat nedá bez zásahů do jeho šablon.
- **Dialog v okně:** `DialogHost` v hlavním okně, jeden pro obě platformy; karta uprostřed (Windows) nebo list u horního okraje (macOS) je věc stylů. Formulář záznamu je jeden: pole je popisek a ovládací prvek v mřížce a styly platformy určují, jestli popisek sedí nad prvkem, nebo vlevo od něj. Kde se liší samotný prvek (výběr data po částech vs. kalendář), jsou ve view oba a styl jeden skryje. Prvek s vlastní vázanou viditelností musí být v obalu s třídou platformy, jinak lokální hodnota styl přebije. Nativní sheet na macOS se nezkoušel.
- **Navigace Nastavení:** `ListBox` s `AlwaysSelected`, ne `TabControl`/`TabStrip`. `TabStrip` při přesunu fokusu šipkami nevybírá, `ListBox` ano; stránky jsou panely s viditelností vázanou na `IsSelected` položky. Na macOS stejný `ListBox` vodorovně v liště, titulek okna je `Tag` vybrané položky.
- **ToggleSwitch s textem vlevo:** vlastní šablona se jmény částí Fluent šablony (`OuterBorder`, `SwitchKnobBounds`, `PART_MovingKnobs`…), aby platily stavové styly Fluent tématu. Jezdec se posouvá o šířku `PART_SwitchKnob`. Lokalizované `OnContent`/`OffContent` patří do stylů okna: styly aplikace se načtou dřív, než existuje instance lokalizace.
- **Karty pluginů:** `Expander` s vlastní šablonou. Výběr pluginu se řídí událostí `Expanding`, ne `Expanded`: ta přijde až po přechodu obsahu, tedy o snímek později. Šablona má `IsChecked` hlavičky jako `TemplateBinding … Mode=TwoWay`.
- **Flyout z oznamovací oblasti:** obsah je `Views/TrayPanel` (UserControl nad `MainViewModel`, styly `tray*` ve sdílených `Styles.axaml`, tokeny `FlyoutTint`, `FlyoutBackground`, `FlyoutFooterBackground` jsou i v macOS souboru), okno `TrayFlyoutWindow` ho ukazuje na Windows a na macOS (tam pod položkou menu baru, viz F4 v [macos-redesign.md](macos-redesign.md)). Panel své okno nezná: akce, které potřebují hlavní okno, hlásí událostí `ActionRequested` a vyřizuje je `TrayIconServiceBase` (zavře flyout, pak `BringForward`). *Pokračovat* a dnešní součet jsou `MainViewModel.RecentWork` a `TodayTotalDisplay`, obnovuje je `RefreshRecentWorkAsync` (při otevření a při změně běžící práce). Časovač `MainViewModel` stojí, dokud je hlavní okno schované, takže hostitel panelu volá při otevření `ResumeTimer` a při zavření `PauseTimer`, pokud hlavní okno není vidět.
- **Okno flyoutu na Windows:** akryl Avalonie má odstín podle režimu systému, ne aplikace, proto přes něj leží `FlyoutTint`. Zaoblení a rámeček kreslí systém (`Win32Properties.WindowCornerPreference="Round"` u okna bez dekorací). Polohu ikony Avalonia nedává; `TrayFlyoutPlacement` bere roh pracovní plochy obrazovky pod kurzorem. Klik na ikonu otevřený flyout nejdřív zavře ztrátou fokusu, proto ho `Toggle` do 500 ms po zavření znovu neotevře.
- **Dialog odeslání worklogů:** obsah je jeden `Views/SubmitWorklogForm` (UserControl nad `SubmitWorklogViewModel`); na Windows a Linuxu ho ukazuje okno `SubmitWorklogWindow` (`WindowTitleBar` s `IconSymbol="cloud-upload"`, výška 600/720 přes třídu `week` vázanou na `IsWeekly`), na macOS `DialogHost` hlavního okna s třídou `wide`. Rozhoduje `DialogService` podle `PlatformDesign.Current`. Kde se platformy liší prvkem (zaškrtávátko vs. přepínač týdne, InfoBar vs. počet ve stavovém řádku), jsou ve view oba v obalu s `winOnly`/`macOnly`. Texty, které dialog říká (datum, počty, tvary čísla, „ze“/„z“, součty dnů, InfoBar), skládá ViewModel přes `Helpers/DisplayText`. Řádky jsou `ItemsControl`, ne `DataGrid`: buňka je text a nad ní `TextBox` s nulovou průhledností, který se ukáže při fokusu (`:focus-within`); vazby jsou `UpdateSourceTrigger=LostFocus`, Enter zapíše přes `UpdateSource`, Esc vrátí přes `UpdateTarget`. Datum je `CalendarFlyoutButton` (tlačítko s kalendářem ve flyoutu, sdílené s hlavním oknem na macOS) místo `CalendarDatePicker`, protože ten neumí ukázat rozsah týdne. Pozadí patičky okna má vlastní token `WindowFooterBackground` (`#E8ECF2` / `#191C23` podle prototypu), `DialogFooterBackground` patří kartě v hlavním okně. Okno jde zvětšovat (nejméně 650×450) a na menší obrazovce je nejvýš tak vysoké jako její pracovní plocha; dokud odesílání běží, nezavře ho `Esc`, zavírací tlačítko ani `Alt+F4` (`OnClosing`). Fluent šablona kreslí posuvník přes obsah, proto mají řádky i hlavička vpravo 12 px místa. Upravovaná buňka má fokus jako ostatní pole: tenký rámeček a spodní hranu 2 px v akcentu (revize u F3). Obyčejná tlačítka dialogů (`Button.dialogButton` bez `accent`) mají světlou výplň a tenký okraj jako ve WinUI; výchozí šedé tlačítko Fluent tématu působilo jako vypnuté. Odchylky od návrhu: hlavička sloupců je v týdnu jednou nahoře, ne pod nadpisem prvního dne; v hlavičce zůstává ikona pro invertování/výběr všech; InfoBar jmenuje plugin celým názvem („Tempo Timesheets“).
