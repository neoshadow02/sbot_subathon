# ⏱️ Streamer.bot Subathon Core (`sbot_subathon`)

🌐 **Języki:** [🇩🇪 Deutsch](README.de.md) · [🇺🇸 English](README.en.md) · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português (BR)](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · **🇵🇱 Polski**

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Języki](https://img.shields.io/badge/J%C4%99zyki-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Wskazówka:** Tę wtyczkę można również zainstalować i aktualizować jednym kliknięciem przez **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

Wielojęzyczny, odporny na restarty system **Subathon** dla **Streamer.bot v1.0.7+** z natywnym **wielojęzycznym ciemnym interfejsem WPF**, elastycznym sterowaniem czasem przez czat lub zdarzenia Twitch, gotowymi zmiennymi OBS, **8 wbudowanymi językami + `custom`** oraz **dwukanałowym aktualizatorem GitHub (`Stable` / `Dev` + Rollback)**.

---

## ✨ Najważniejsze funkcje

- **🖥️ Wielojęzyczny ciemny interfejs WPF (5 kart):** Automatycznie wykrywa język Windows (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; domyślnie `en`), zapamiętuje wybór i używa angielskiego jako bazy w trybie `custom`.
- **🛡️ Odporność na awarie:** Wszystkie stany (`Stopped`, `Running`, `Paused`, `Ended`) i znaczniki UTC są zapisywane trwale.
- **⏱️ Elastyczny format czasu:** Obsługuje kombinacje `d`, `h`, `m`, `s` (np. `1h30m`, `5d12h`, `300s`).
- **💾 Centralny zapis JSON i kopie zapasowe:** Atomowy zapis w `plugins\sbot_subathon\data\settings.json` z rotacją 10 kopii.
- **🔄 Dwukanałowy aktualizator (tylko Broadcaster):** `!subathonUpdate [stable|dev]` i `!subathonGetUpdate` z weryfikacją `SHA256SUMS` i cofaniem zmian.

---

## 🚀 Szybki start (import 1 kliknięciem)

1. Skopiuj zawartość [`import.sb`](../import.sb) → **Streamer.bot** → **Import** → **Ctrl+V** → **Import**.
2. Otwórz **`[Subathon] - Core - Main Engine`** → **Execute C# Code** → zakładka **References** → **Find Refs** → **Save and Compile**.
3. Otwórz **`[Subathon] - Settings GUI - Open GUI`** → prawy klik → **Test Trigger** → dostosuj ustawienia → **💾 Zapisz**.
4. Włącz polecenia w grupie `[sbot_subathon] Subathon`.

*(Do aktualizacji używaj [`update.sb`](../update.sb) z opcją **Overwrite Existing**.)*

---

## 📄 Licencja

Projekt jest udostępniany na licencji **Apache-2.0** — szczegóły w [LICENSE](../LICENSE).
