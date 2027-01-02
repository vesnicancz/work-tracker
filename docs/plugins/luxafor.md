# Plugin: Luxafor LED

Plugin **Luxafor LED** rozsvěcuje LED indikátor Luxafor barvou podle fáze [Pomodora](../user-guide.md#pomodoro), aby bylo tobě i okolí vidět, jestli pracuješ, nebo máš pauzu. Když Pomodoro neběží, LED nesvítí. Na sledování práce plugin nereaguje, jen na Pomodoro.

Zapnutí, uložení a test připojení fungují u všech pluginů stejně, viz [Konfigurace pluginů](../user-guide.md#konfigurace-pluginů). Názvy polí jsou v Nastavení anglicky.

---

## Nastavení

| Pole | Výchozí | Popis |
|------|---------|-------|
| **Work color** | `#FF0000` (červená) | Barva pracovní fáze |
| **Short break color** | `#00FF00` (zelená) | Barva krátké pauzy |
| **Long break color** | `#0000FF` (modrá) | Barva dlouhé pauzy |
| **Turn off on startup** | vypnuto | Při startu aplikace LED zhasne, aby nesvítila barvou, která na ní zůstala z dřívějška |

Barvy se zadávají jako hex kód `#RRGGBB`, například `#FF8000` oranžová, `#FFFF00` žlutá, `#00FFFF` azurová, `#8000FF` fialová nebo `#FFFFFF` bílá. Prázdné pole použije výchozí barvu, jiný tvar Nastavení odmítne.

---

## Podporovaná zařízení

- **Luxafor Flag** (USB).
- **Luxafor Bluetooth Pro** — bezdrátové; počítač s ním komunikuje přes přiložený USB dongle, takže párování v OS není potřeba.
- **Luxafor Mute Button**, **Smart Button** a **Colorblind**.

Plugin počítá s jedním připojeným zařízením. Nemusí být připojené při startu aplikace: zapojené později se rozsvítí při nejbližší změně fáze Pomodora.

### Ovladače

- **Windows**: HID class driver je v systému — nic neinstaluj.
- **Linux**: zařízení `/dev/hidraw*` je ve výchozím stavu přístupné jen rootovi. Přidej udev pravidlo pro `04d8:f372`:

  ```
  # /etc/udev/rules.d/99-luxafor.rules
  KERNEL=="hidraw*", ATTRS{idVendor}=="04d8", ATTRS{idProduct}=="f372", MODE="0666"
  ```

  Po vytvoření: `sudo udevadm control --reload-rules && sudo udevadm trigger`.

- **macOS**: HID class driver je v systému — nic neinstaluj, ale aplikaci musíš povolit **Input Monitoring** (System Settings → Privacy & Security), jinak zařízení nepůjde otevřít.

---

## Otestovat připojení

Test rozsvítí LED na 1 sekundu barvou z pole **Work color**, i když ještě není uložená, takže vidíš, že zařízení odpovídá a jak barva vypadá. Před tím LED krátce zhasne a po testu se vrátí do stavu podle běžícího Pomodora.

Když zařízení nejde otevřít, test řekne proč: nic není zapojené, aplikace k zařízení nemá přístup (viz [Ovladače](#ovladače)), nebo ho drží jiná aplikace.

---

## Časté chyby

| Symptom | Příčina | Řešení |
|---------|---------|--------|
| Plugin je načtený, ale LED nereaguje | Zařízení není připojené nebo k němu aplikace nemá přístup | Spusť **Otestovat připojení** — řekne, která z těch dvou možností to je. Na Linuxu zkontroluj udev pravidlo, na macOS Input Monitoring. |
| V logu `Luxafor device unavailable: …` | Zařízení je zapojené, ale OS ho nepustil — chybějící udev pravidlo, macOS Input Monitoring, nebo ho drží jiná aplikace (např. oficiální software Luxafor) | Hláška uvádí konkrétní důvod. Zavři druhou aplikaci, nebo doplň oprávnění podle sekce [Ovladače](#ovladače). |
| LED svítí, ale pořád stejnou barvou | Zařízení si drží barvu z doby před spuštěním aplikace (zapni **Turn off on startup**), příkaz se nedoručil (viz log), nebo jsou v konfiguraci všechny barvy stejné. Zastavení Pomodora LED zhasne. | Zkontroluj konfiguraci a log. |
| Bluetooth Pro se připojuje a hned odpojuje | Slabá baterie nebo interference s donglem | Nabij zařízení, dongle připoj blíž. |

Úspěšné připojení je v logu jako `Luxafor device connected: …`. Kde logy leží, říká [Kde najdu logy](../user-guide.md#kde-najdu-logy).
