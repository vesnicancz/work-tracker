# macOS nativní vzhled

**Stav:** rozhodnutí R1–R5 potvrzena 2026-12-09, dialog odeslání (F6) přidán 2026-12-10 a jeho rozhodnutí R6 a R7 potvrzena tentýž den. Všechny části *Pořadí dodávky* (viz [windows-redesign.md](windows-redesign.md)) jsou dodané (2026-12-10). Petr odložil: znění Pomodora v panelu z menu baru, kulaté tlačítko stop a akcentový hover v panelu a zvýraznění položky menu baru, dokud je její panel otevřený. Mechanismus tokenů a stylů popisuje tamtéž sekce *Mechanismus vzhledu*. Odkazy do kódu ověř proti aktuálnímu stavu.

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

## Proč

Petr přechází z Windows na Mac. WorkTracker na macOS před redesignem vypadal jako Windows aplikace s vlastním titlebarem a jedenácti barevnými motivy. Cíl je, aby na MacBooku působil jako nativní aplikace: průsvitný sidebar, sjednocený toolbar, systémové písmo a barvy, chování ovládacích prvků jako v macOS. Windows má sesterský plán [windows-redesign.md](windows-redesign.md) se stejným obsahem a stejnými novými funkcemi; Linux přebírá vzhled Windows.

## Principy

- **Převzít principy, ne kostým.** Materiály (vibrancy), hierarchie písma, systémové barvy, rozestupy a chování. Žádné kreslené imitace systémových prvků tam, kde je dá OS nativně (traffic lights, menu bar, systémové menu).
- **Platforma přes tokeny a styly.** macOS má vlastní `Resources/Platforms/MacOS/Tokens.axaml` a `Styles.axaml`; views jsou sdílené s Windows. Větvení podle `OperatingSystem.IsMacOS()` jen pro nativní interop.
- **Systémové písmo, nebalit SF Pro.** SF Pro se nesmí distribuovat s aplikací. Na macOS je `$Default` systémové písmo, takže `FontFamilyBody` pro macOS motiv bude `$Default` (ne Inter). Mono pro tickety: `SF Mono` přes `ui-monospace`/systém, fallback stávající JetBrains Mono.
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
| Ticket CORE (indigo) | nový `AccentSecondaryText` | `#4B49C4` | `#9D9BFF` |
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
- **Tabulka:** bez svislých čar, bez vodorovných čar mezi řádky, střídavé pozadí řádků, řádky 30 px se zaoblením 7 na okrajích, hlavička 11 semibold sekundární s linkou pod ní. Sloupce: Ticket (mono, semibold, barva podle prefixu: akcent / indigo, bez ticketu „—“ sekundárně), Popis (ořez s výpustkou), Začátek, Konec (běžící: „běží“ sekundárně), Trvání (zarovnané vpravo, formát `30 min` / `1 h 45 min`, běžící `H:MM:SS` zeleně semibold), akce (▶ ✎ 🗑 jen na řádku pod myší a na vybraném). Sloupec *Stav* zmizí, běžící záznam se pozná zeleným tintem řádku a tečkou u ticketu. Vybraný řádek: akcentová výplň, veškerý text bílý.
- **Stavový řádek (30 px):** vlevo „8 záznamů · 1 běží“, vpravo „Celkem 7 h 42 min“.
- Formát trvání v tabulce je nový a platí na všech platformách. Lokalizace „h“/„min“ přes `Strings.resx` a `Strings.cs.resx`.
- Toasty (`NotificationHost`) restyluj do skleněné pilulky dole uprostřed; logika beze změny.

### F3 — Dialogy

- **Úprava záznamu (R4)** podle `Sheet-Dark.png`: sheet 480 px u horního okraje okna nad ztmaveným oknem (černá @ 38 %). Titulek + jednořádková poznámka, seskupený formulář (Ticket mono, Popis 3 řádky, Začátek datum+čas, přepínač *Nastavit konec*, Konec datum+čas), dole vlevo dopočtené trvání, vpravo kapsle *Zrušit* a akcentové *Uložit*. Validace a dialog překryvu beze změny.
  - Pokud F0 ukáže, že nativní sheet nejde: implementuj jako overlay uvnitř `MainWindow` (panel nad obsahem) a rozšiř `DialogService` tak, aby na macOS vracel výsledek přes `TaskCompletionSource` místo `ShowDialog`. Kontrakt `IDialogService` se nemění. Stejný host použije i ContentDialog na Windows (W4 v [windows-redesign.md](windows-redesign.md)), navrhni ho od začátku pro obě šablony. Z tray menu nebo globální zkratky, když je okno skryté, se okno nejdřív ukáže.
- **Nastavení** podle `Settings.png`: okno 640 px, nahoře titulek aktivní záložky a toolbar se záložkami jako ikony s popiskem (Obecné, Oblíbené, Pomodoro, Pluginy, O aplikaci), vybraná má podklad a akcentovou ikonu. Obsah jako seskupený formulář (sekce s titulkem 11 bold, skupiny se zaoblením 10, řádek popisek vlevo / ovládací prvek vpravo, přepínače místo checkboxů, pop-up místo comboboxu, segment *Automaticky / Světlý / Tmavý*). Ostatní záložky ve stejném stylu podle obsahu. Tlačítka Uložit/Zrušit mizí (R1).
- Ostatní okna (`SuggestionsWindow`, `MessageBoxWindow`) převeď jen na nové tokeny a nativní rámeček, bez změny layoutu. Samostatný návrh pro ně není. Dialog odeslání worklogů má vlastní návrh, viz F6.

### F4 — Panel z menu baru (R5)

Podle `MenuBar.png`. Panel 340 px, skleněný (vibrancy), zaoblení 14: běžící práce s kulatým stop tlačítkem → rychlý start → *Oblíbené* → *Pokračovat* (poslední 2–3 dokončené záznamy s jiným ticketem než běžící, klik = `StartWorkFromHistory`) → Pomodoro → položky *Nový záznam… ⌃⇧W*, *Odeslat worklogy…*, *Otevřít WorkTracker*, *Nastavení… ⌘,*, *Ukončit WorkTracker ⌘Q*.

**Riziko:** Avalonia `TrayIcon` umí jen `NativeMenu`. Vlastní panel znamená bezokrajové okno umístěné pod ikonou, a k tomu je potřeba pozice `NSStatusItem` (nativní interop jako dnešní `Services/MacOS/CarbonHotKey.cs`). Interop je schválený. Dokud nebude hotový, zůstává na macOS `NativeMenu`.

### F5 — Nové funkce (R3)

Data pro přehled dne počítá `MainViewModel` (nebo nový malý helper v `Helpers/`) z `WorkEntries`: součty podle prefixu ticketu (`^([A-Za-z0-9]+)-`), bez ticketu zvlášť, a segmenty `(začátek, konec, kategorie)` jako podíl rozsahu dne. Rozsah osy 8–18, rozšíří se na celé hodiny, když záznamy začínají dřív nebo končí později. Barva kategorie: první projekt akcent, druhý indigo, další z pevné palety, bez ticketu šedá, běžící zelená. Unit testy na výpočet (hranice dne, překryv půlnoci, běžící záznam, prázdný den).

### F6 — Dialog odeslání worklogů

Podle `Submit.png` / `Submit-Dark.png` (časový režim, jeden den) a `Submit-Agg.png` / `Submit-Agg-Dark.png` (agregovaný režim, celý týden). Windows má vlastní vzhled ve stejném rozsahu, viz F6 ve [windows-redesign.md](windows-redesign.md); `SubmitWorklogViewModel` a jeho logika jsou společné.

- **Forma:** sheet 840 px nad ztmaveným hlavním oknem (černá @ 18 % ve světlém, @ 38 % v tmavém), zaoblení 16, padding 20. Používá stejný dialogový host jako úprava záznamu (R4), takže z menu baru nebo tray se nejdřív ukáže hlavní okno. Výška podle obsahu; dlouhý týden se posouvá uvnitř tabulky, sheet nepřesáhne okno.
- **Záhlaví:** „Odeslat worklogy“ 15 semibold a pod tím 12 sekundárně. Časový režim: „Úpravy tady jdou jen do cílového systému, záznamy v aplikaci se nezmění.“ Agregovaný: „Stejný ticket a popis se za každý den sečte do jednoho worklogu. Úpravy jdou jen do cílového systému.“
- **Řádek voleb:** pop-up s datem (den: „St 9. 12. 2026“, týden: „Týden 7.–13. 12.“) a ikonou `calendar`; přepínač *Celý týden*; segment *Časový / Agregovaný* (režim, který plugin neumí, je zašedlý jako dnes); vpravo „Odeslat do“ a pop-up s pluginem (`chevrons-up-down`).
- **Tabulka** ve skupině (pozadí `AppBackground`, zaoblení 10, linka 0,5 px), bez svislých i vodorovných čar, střídavé řádky se zaoblením 7. Sloupce:
  - Časový režim: checkbox 14 px (akcentový se zatržením), Ticket (mono semibold, barva podle prefixu jako v hlavním okně), Popis (výpustka), Začátek, Konec, Trvání vpravo. Řádek 32.
  - Agregovaný režim: checkbox, Ticket, Popis, *Záznamů* (vpravo, „3×“; „1×“ sekundárně) (R7), Trvání vpravo a editovatelné. Řádek 30. Začátek a Konec nejsou.
  - Celý týden: nad každým dnem nadpis 12 semibold („Úterý 8. prosince“) a vpravo „vybráno 7 h 15 min“ (součet vybraných řádků toho dne, s upravenými hodnotami). Dnešní položky `IsDateHeader`.
  - **Editace:** buňky jsou text, klik do Ticketu, Popisu, Začátku, Konce nebo (agregovaně) Trvání z nich udělá pole s focus ringem akcentu (ukázka u `DEMO-151`). Enter potvrdí úpravu, ne odeslání; Esc v poli úpravu zahodí. Trvání přijímá formáty jako dnes (`H:MM`, `Xh Ym`, `Xh`, `Ym`, minuty) a součty se přepočítají hned.
  - **Nevybraný řádek:** text v barvě `TextTertiary` (nový token, `#737378` světlý / `#94949A` tmavý, kontrast ≥4,5:1), ne průhledností. Dnešní `BoolToOpacityConverter` snižuje kontrast pod hranici, tady ho nepoužívej.
  - **Chyba řádku:** v buňce, které se týká, ikona `triangle-alert` a krátký text v `WarningText` (návrh: `#A05A00` / `#FFB340`, pokud se od stávající hodnoty liší, ověř kontrast), celé znění v tooltipu (`ErrorMessage`). Ukázka „⚠ Bez ticketu“ je případ R6; chyby z odeslání vypadají stejně a ukážou se u Ticketu, pokud plugin neřekne jinak.
- **Patička:** vlevo *Obnovit původní* (`rotate-ccw`, bez pozadí) a stav, např. „5 ze 7 vybráno · 2 bez ticketu“ (`StatusMessage`, počet chybných jen když nějaké jsou); vpravo „Celkem **5 h 45 min**“ (vybrané řádky, s úpravami), kapsle *Zavřít* a akcentová kapsle s `cloud-upload` a počtem: časový režim „Odeslat 5 záznamů“, agregovaný „Odeslat 8 worklogů“ (správné tvary čísla přes lokalizaci, i v angličtině).
- **Stavy, které návrh nekreslí, drž v tomto stylu:** načítání (místo tabulky malý indeterminate indikátor a „Načítání náhledu…“), odesílání (primární tlačítko ukazuje průběh a „Odesílání…“, ostatní ovládání je neaktivní), částečné selhání (neúspěšné řádky v chybovém stavu výše, primární tlačítko *Odeslat jen neúspěšné*, sekundární *Odeslat vše znovu* jako dnes), prázdný den („Na tento den nejsou žádné záznamy“ uprostřed tabulky, Odeslat neaktivní).
- **Klávesnice:** Tab prochází volby, tabulku a patičku; mezerník přepne checkbox na řádku s fokusem; Esc mimo pole zavře sheet. Klik a dvojklik na hlavičku sloupce s checkboxem fungují jako dnes (invertovat / vybrat vše).

U pluginu, který ticket nevyžaduje, zůstávají řádky bez ticketu vybrané a mají Ticket „—“ sekundárně.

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
- Jakékoli změny v Application, Domain, Infrastructure a pluginech, kromě R6 a R7.

## Zjištění

Spike F0 jako samostatný krok neproběhl. Body 2, 6 a 7 jsou ověřené čtením zdrojáků Avalonie níže; zbytek kód řeší takto a na Macu je neověřený:

- **1 — vibrancy:** okna mají `TransparencyLevelHint="AcrylicBlur"` (styl `Window` v `Resources/Platforms/MacOS/Styles.axaml`), sidebar má poloprůhledný `SidebarBackground` a obsah neprůhledný `AppBackground`. Neaktivní okno a „Snížit průhlednost“ se nezkoušely.
- **3 — `+tnum`:** číslice stejné šířky nastavuje třída `TextBlock.num` ve sdílených stylech, písmo těla je `.AppleSystemUIFont`.
- **4 — barva zvýraznění:** `AppearanceService` bere `PlatformSettings.GetColorValues().AccentColor1` a překreslí akcent při `ColorValuesChanged`; když systém barvu nedá, použije výchozí modrou macOS.
- **5 — sheet:** nativní sheet se nezkoušel. Úprava záznamu i odeslání worklogů jsou v `DialogHost` hlavního okna (záložní řešení z F3), list u horního okraje je věc stylů macOS.

### F6: dialog odeslání worklogů

Obsah je stejný `SubmitWorklogForm` jako na Windows (viz *Zjištění* v [windows-redesign.md](windows-redesign.md)); na macOS ho `DialogService` dá do `DialogHost` hlavního okna s třídou `wide` (sheet 840, zaoblení 16, slabší ztmavení `WideDialogSmoke`) a hlavní okno předtím přenese do popředí. Dokud je sheet otevřený, `ShowSettingsDialogAsync` Nastavení neotevře (mohla by vyměnit plugin uprostřed odesílání). Segment módu je `RadioButton` s vlastní šablonou, pop-up pluginu sdílí styl s Nastavením (`ComboBox.popUp`). Počet řádků bez ticketu ve stavovém řádku je zvláštní vlastnost `MissingFieldsStatus`, `StatusMessage` je jen počet vybraných (Windows ho má v InfoBaru). `WarningText` je nově `#A05A00` / `#FFB340`: kontrast 5,3:1 na bílé a 4,8:1 na `DialogBackground`. `TextTertiary` je ve světlém vzhledu `#707075`, ať má kontrast aspoň 4,5:1 i na střídavém řádku: 4,9:1 na bílé a 4,5:1 na `#F5F5F7` (předtím `#737378` jen 4,3:1); tmavé `#94949A` má 5,5:1 na `#1E1E21` a 4,9:1 na střídavém řádku. Focus ring 3 px kolem editované buňky není, pole má akcentový okraj Fluent tématu. Sheet odesílání má odsazení shora 46 (ostatní sheety 60), obyčejná tlačítka dialogů mají slabou výplň jako `--btn` v prototypu (`RowSelectedBackground`). Dokud odesílání běží, sheet nezavře `Esc` ani zavření hlavního okna. Tučnost ticketů je v prototypu 600 a tak je i ve stylu; vypadá-li ticket tučněji, je to písmo: bez SF Mono (mimo Mac) se bere JetBrains Mono, které má jen Regular a Bold.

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
