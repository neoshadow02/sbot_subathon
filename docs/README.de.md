# ⏱️ Streamer.bot Subathon Core (`sbot_subathon`)

🌐 **Sprachen:** **🇩🇪 Deutsch** · [🇺🇸 English](README.en.md) · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português (BR)](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Sprachen](https://img.shields.io/badge/Sprachen-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Tipp:** Dieses Plugin lässt sich auch per 1-Klick über das **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)** installieren und aktuell halten.

Ein mehrsprachiges, absturz- und neustartsicheres **Subathon-System** für **Streamer.bot v1.0.7+** mit nativer **mehrsprachiger WPF Dark-Mode Settings-GUI**, flexibler Zeitsteuerung per Chat oder Events (Subs, Bits, Donations, Kanalpunkte), fertigen OBS-/Overlay-Variablen, **8 eingebauten Sprachen + `custom`** sowie gehärtetem **Dual-Channel GitHub-Updater (`Stable` / `Dev` & Rollback)**.

---

## ✨ Highlights

- **🖥️ Native mehrsprachige Dark-Mode WPF Settings-GUI (5 Tabs):** Startet automatisch in deiner Windows-Anzeigesprache (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; Fallback `en`), speichert deine gewählte Sprache dauerhaft und nutzt im `custom`-Modus Englisch als GUI-Basis bei eigenen Chat-Texten (Rechtsklick → *Test Trigger* auf `[Subathon] - Settings GUI - Open GUI`).
- **🛡️ Absturz- & Neustartsicher:** Alle Zustände (`Stopped`, `Running`, `Paused`, `Ended`) und UTC-Zeitstempel werden persistent und Thread-sicher in globalen Streamer.bot-Variablen gespeichert.
- **⏱️ Flexibles Zeitformat:** Unterstützt Kombinationen aus `d`, `h`, `m`, `s` (z. B. `1h30m`, `5d12h`, `300s`).
- **⏯️ Pause, Resume, Cap & Auto-Revive:** Pausiere jederzeit ohne Zeitverlust, begrenze die Maximaldauer optional über ein Cap und belebe beendete Subathons automatisch wieder.
- **💾 Zentrale JSON-Persistenz & Auto-Backups:** Atomares Speichern unter `plugins\sbot_subathon\data\settings.json` inkl. Backup-Rotation (letzte 10).
- **🔄 Dual-Channel GitHub Auto-Updater (Broadcaster-only):** `!subathonUpdate [stable|dev]` & `!subathonGetUpdate [force] [full] [stable|dev]` inkl. `SHA256SUMS`-Prüfung & Rollback.

---

## 🚀 Schnellstart & Installation (1-Klick-Import)

1. Kopiere den kompletten Import-String aus [`import.sb`](../import.sb) → **Streamer.bot** → **Import** → **Strg+V** → **Import**.
2. Öffne **`[Subathon] - Core - Main Engine`** → **Execute C# Code** → Tab **References** → **Find Refs** → **Save and Compile**.
3. Öffne **`[Subathon] - Settings GUI - Open GUI`** → Rechtsklick → **Test Trigger** → Einstellungen anpassen → **💾 Speichern**.
4. Aktiviere unter **Commands** die Befehle in der Gruppe `[sbot_subathon] Subathon`.

*(Für Updates bevorzugt [`update.sb`](../update.sb) mit **Overwrite Existing** verwenden — alle Einstellungen und Trigger bleiben erhalten.)*

---

## 🎮 Wichtige Chat-Befehle

| Befehl | Berechtigung | Beschreibung |
| :--- | :--- | :--- |
| `!subathonStart [Zeit]` | Broadcaster / Mod | Startet den Subathon (Standard: konfigurierte Startdauer). |
| `!subathonPause` / `!subathonResume` | Broadcaster / Mod | Pausiert oder setzt den Countdown fort. |
| `!subathonAdd <Zeit>` / `!subathonRemove <Zeit>` | Broadcaster / Mod | Fügt Zeit hinzu oder zieht Zeit ab. |
| `!subathonCancel` | Broadcaster / Mod | Beendet & setzt den Subathon zurück (Bestätigung in 30s). |
| `!subathon` / `!subathonTime` | Alle | Zeigt verstrichene, verbleibende und gesamte Zeit. |
| `!subathonUpdate [stable\|dev]` | Broadcaster | Prüft GitHub auf neue Versionen. |
| `!subathonGetUpdate [force] [full] [stable\|dev]` | Broadcaster | Lädt das Update-Paket herunter & kopiert es in die Zwischenablage. |

---

## 🌍 Mehrsprachigkeit (8 Sprachen + `custom`)

- **OS-Spracherkennung:** Startet beim ersten Öffnen automatisch in der Betriebssystem-Sprache (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; Fallback `en`).
- **Dauerhafte Speicherung:** Umstellen in Tab **2. Sprache & Texte** aktualisiert die GUI sofort live und wird beim Speichern gesichert.
- **`custom`-Modus:** Zeigt die GUI auf Englisch (`en`) als Basis, während Chat-Nachrichten deine benutzerdefinierten Texte verwenden.

---

## 📄 Lizenz

Dieses Projekt steht unter der **Apache-2.0**-Lizenz – Details siehe [LICENSE](../LICENSE).
