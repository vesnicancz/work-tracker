# WorkTracker pro Stream Deck

Doplněk pro aplikaci Stream Deck (TypeScript), protějšek pluginu `plugins/WorkTracker.Plugin.StreamDeck`, se kterým mluví přes named pipe. Jak se doplněk instaluje a používá, popisuje [docs/plugins/stream-deck.md](../docs/plugins/stream-deck.md).

## Vývoj

Testy spouštějí TypeScript přímo, použij proto Node.js 24 jako CI; stejnou verzi uvádí manifest pro běh doplňku.

```bash
cd streamdeck-plugin
npm ci
npm test
npm run build
npx streamdeck link com.vesnicancz.worktracker.sdPlugin   # jednou, napojí složku do aplikace Stream Deck
npm run watch                                             # build a restart doplňku při každé změně
```

WorkTracker plugin se v Debug buildu načítá z `plugins/WorkTracker.Plugin.StreamDeck/bin/Debug/net10.0`. Zapnout ho je potřeba i tady, protože Debug běh má vlastní nastavení.

Logy doplňku jsou v `streamdeck-plugin/com.vesnicancz.worktracker.sdPlugin/logs/`.

Přibalené profily jsou v `com.vesnicancz.worktracker.sdPlugin/profiles/`. `WorkTracker.streamDeckProfile` vzniká exportem z aplikace Stream Deck. `WorkTrackerFavorites.streamDeckProfile` je jeho kopie s novými UUID profilu, stránek a akcí, ve které jsou akce návrhů nahrazené akcemi oblíbených. Změnu rozložení je tedy potřeba udělat v obou. Ovladač Worked time je v obou profilech doplněný na druhou pozici ovladačů přímo v JSON manifestu stránky. Pomocné akce jsou v manifestu skryté přes `VisibleInActionsList`, takže pro novou úpravu rozložení je potřeba je dočasně zapnout. Export je ZIP: než ho přidáš do repa, zkontroluj v manifestu profilu klíč `AppIdentifier`. Pokud je profil navázaný na aplikaci, je v něm absolutní cesta z tvého počítače a musí se odstranit.

## Protokol

Named pipe `worktracker-streamdeck` (na macOS a Linuxu socket `worktracker-streamdeck.sock` v dočasném adresáři), přístupná jen aktuálnímu uživateli. Klient je vždy jeden, nový se připojí, až se ten předchozí odpojí. Zprávy jsou JSON objekty, jeden na řádek.

Protokol je popsaný na dvou místech, která je potřeba udržovat v souladu: `RemoteControlProtocol.cs` a `streamdeck-plugin/src/protocol.ts`. Hlídají je ukázkové zprávy v `streamdeck-plugin/test/fixtures/protocol`, které čtou testy obou stran. Změna, kterou druhá strana nezvládne, zvyšuje číslo verze protokolu (`Version` v `RemoteControlProtocol.cs`, `PROTOCOL_VERSION` v `client.ts`). Server ji posílá ve zprávě se stavem a klient jiné číslo odmítne s hláškou, že je potřeba aktualizovat obě části.

Načítání návrhů běží mimo čtení příkazů, takže stisk ovladače na něj nečeká. Odpovědi se k příkazům párují podle `id` a můžou přijít v jiném pořadí.

**Příkaz od klienta:**

```json
{"id":1,"command":"shiftStart","minutes":-5}
```

| Příkaz | Argumenty | Akce |
|--------|-----------|------|
| `toggleWork` | | Zastaví běžící práci nebo ukončí probíhající záznam s pevným časem, jinak znovu spustí poslední práci |
| `startWork` | `ticketId`, `description` | Spustí novou práci |
| `stopWork` | | Zastaví práci, a když žádná neběží, ukončí teď probíhající záznam s pevným časem |
| `resumeWork` | | Znovu spustí poslední dokončenou práci. Probíhající záznam s pevným časem ukončí a obnoví práci před ním. Selže, když se už nějaká sleduje |
| `shiftStart` | `minutes` | Posune začátek běžící práce, kolize s jiným záznamem skončí chybou |
| `addWork` | `ticketId`, `description`, `startTime`, `endTime` | Vloží záznam s daným časem (`startTime` je povinný, bez `endTime` práce běží dál), běžící práce začatá před ním skončí na jeho začátku, každá jiná kolize skončí chybou |
| `getSuggestions` | | Vrátí dnešní návrhy v poli `suggestions` odpovědi |
| `getFavorites` | | Vrátí oblíbené položky v poli `favorites` odpovědi. Položka má i `id`, které doplněk nepoužívá a starší WorkTracker ho neposílá |
| `getWorkedTime` | `date` (`2026-11-16`), `period` (`day`, `week`) | Vrátí odpracovaný čas dne nebo týdne od pondělí, do kterého den patří, v poli `workedTime` odpovědi: `firstDay`, `lastDay`, `seconds` a `targetSeconds` s cílem období. Počítá se stejně jako `workedTime` ve stavu, u dneška a tohoto týdne do teď |
| `showNewWorkDialog` | `ticketId`, `description` | Otevře v aplikaci dialog nového záznamu s těmito hodnotami, odpověď nečeká na jeho zavření |
| `startPomodoro`, `stopPomodoro`, `skipPomodoro` | | Ovládá Pomodoro, start selže, když je Pomodoro v Nastavení vypnuté |

Neznámý příkaz vrátí chybu `Unknown command '…'`.

**Odpověď na příkaz:**

```json
{"type":"result","id":1,"success":false,"error":"..."}
```

**Stav**, posílaný po připojení a při každé změně:

```json
{
  "type": "state",
  "protocol": 1,
  "activeWork": null,
  "scheduledWork": { "ticketId": null, "description": "Standup", "startTime": "2026-11-04T10:00:00+01:00", "endTime": "2026-11-04T10:30:00+01:00" },
  "lastWork": { "ticketId": "PROJ-1", "description": "Coding", "startedAt": "2026-11-04T09:30:00+01:00", "endedAt": "2026-11-04T10:00:00+01:00" },
  "workedTime": { "todaySeconds": 20520, "weekSeconds": 116100, "running": true, "dailyTargetSeconds": 28800, "weeklyTargetSeconds": 144000 },
  "pomodoro": { "phase": "shortBreak", "remainingSeconds": 90, "completedPomodoros": 2, "pomodorosBeforeLongBreak": 4 }
}
```

`scheduledWork` je záznam s pevným začátkem i koncem, jehož čas zahrnuje tuto chvíli. Během sledované práce je `null` a `lastWork` taky. `lastWork` je poslední dokončená práce, stejně jako u **Pokračovat** v okně, takže to nikdy není probíhající záznam s pevným časem ani záznam naplánovaný na později. Pole `scheduledWork` přibylo bez zvýšení verze protokolu: starší klient ho ignoruje, a když ho starší WorkTracker nepošle, klient ho bere jako `null`.

`endedAt` u `activeWork` a `lastWork` říká, kdy práce skončila, u běžící práce je `null`. Přibylo také bez zvýšení verze, klient bez něj ukáže `Stopped` jako dřív.

`workedTime` je odpracovaný čas dnes a od pondělí v sekundách k okamžiku odeslání, `running` říká, jestli dál přibývá. Cíle pochází z nastavení **Denní cíl** aplikace, týdenní je pětinásobek denního. Změnu cíle server ohlásí novým stavem. Pole přibylo stejně jako `scheduledWork` bez zvýšení verze protokolu, klient ho od staršího WorkTrackeru bere jako `null` a ukáže pomlčku.

Plynutí času se neposílá, klient si ho počítá sám, u `workedTime` od chvíle, kdy stav přijal. Začátek a konec záznamu s pevným časem a půlnoc server ohlásí novým stavem.

Ovladač Work používá `toggleWork` a `shiftStart`, ovladač Worked time stav a `getWorkedTime`, tlačítka návrhů `getSuggestions`, `addWork`, `startWork` a `stopWork`, tlačítka oblíbených `getFavorites`, `showNewWorkDialog`, `startWork` a `stopWork`. Ostatní příkazy a stav Pomodora jsou připravené pro další akce.
