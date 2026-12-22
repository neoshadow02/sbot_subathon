# ⏱️ Streamer.bot Subathon Core (`sbot_subathon`)

🌐 **Languages:** [🇩🇪 Deutsch](README.de.md) · **🇺🇸 English** · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português (BR)](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Languages](https://img.shields.io/badge/Languages-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Tip:** This plugin can also be installed and kept up to date with 1 click via the **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

A multilingual, crash- and restart-safe **Subathon system** for **Streamer.bot v1.0.7+** with a native **multilingual Dark-Mode WPF Settings GUI**, flexible time control via chat or Twitch events (subs, bits, donations, channel points), ready-to-use OBS/overlay variables, **8 built-in languages + `custom`**, and a hardened **Dual-Channel GitHub Auto-Updater (`Stable` / `Dev` & Rollback)**.

---

## ✨ Highlights

- **🖥️ Native Multilingual Dark-Mode WPF Settings GUI (5 Tabs):** Automatically starts in your Windows display language (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; fallback `en`), remembers your saved choice, and uses English as GUI base in `custom` mode while chat messages use your custom templates (Right-click → *Test Trigger* on `[Subathon] - Settings GUI - Open GUI`).
- **🛡️ Crash- & Restart-Safe:** All states (`Stopped`, `Running`, `Paused`, `Ended`) and UTC timestamps are persisted thread-safely in Streamer.bot global variables.
- **⏱️ Flexible Duration Format:** Supports any combination of `d`, `h`, `m`, `s` (e.g. `1h30m`, `5d12h`, `300s`).
- **⏯️ Pause, Resume, Cap & Auto-Revive:** Pause anytime without losing time, set an optional maximum duration cap, and automatically revive ended subathons when new time is added.
- **💾 Central JSON Persistence & Auto-Backups:** Atomic saves under `plugins\sbot_subathon\data\settings.json` with backup rotation (latest 10).
- **🔄 Dual-Channel GitHub Auto-Updater (Broadcaster-only):** `!subathonUpdate [stable|dev]` & `!subathonGetUpdate [force] [full] [stable|dev]` with `SHA256SUMS` verification & rollback.

---

## 🚀 Quick Start & Installation (1-Click Import)

1. Copy the full import string from [`import.sb`](../import.sb) → **Streamer.bot** → **Import** → **Ctrl+V** → **Import**.
2. Open **`[Subathon] - Core - Main Engine`** → **Execute C# Code** → **References** tab → **Find Refs** → **Save and Compile**.
3. Open **`[Subathon] - Settings GUI - Open GUI`** → right-click → **Test Trigger** → adjust settings → **💾 Save**.
4. Under **Commands**, enable the commands in the `[sbot_subathon] Subathon` group.

*(For updates, prefer [`update.sb`](../update.sb) with **Overwrite Existing** — all settings and triggers are preserved.)*

---

## 🎮 Key Chat Commands

| Command | Permission | Description |
| :--- | :--- | :--- |
| `!subathonStart [time]` | Broadcaster / Mod | Starts the subathon (default: configured start duration). |
| `!subathonPause` / `!subathonResume` | Broadcaster / Mod | Pauses or resumes the countdown. |
| `!subathonAdd <time>` / `!subathonRemove <time>` | Broadcaster / Mod | Adds or removes time. |
| `!subathonCancel` | Broadcaster / Mod | Ends & resets the subathon (requires confirmation within 30s). |
| `!subathon` / `!subathonTime` | Everyone | Displays elapsed, remaining, and total duration. |
| `!subathonUpdate [stable\|dev]` | Broadcaster | Checks GitHub for new versions. |
| `!subathonGetUpdate [force] [full] [stable\|dev]` | Broadcaster | Downloads the update package & copies it to clipboard. |

---

## 🌍 Multilingual Support (8 Languages + `custom`)

- **OS Auto-Detection:** Automatically opens in your OS display language (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; fallback `en`).
- **Persistent Selection:** Switching language in Tab **2. Language & Texts** updates the GUI live and persists on save.
- **`custom` Mode:** Uses English (`en`) as GUI base while chat messages use your custom templates.

---

## 📄 License

This project is licensed under the **Apache-2.0** license — see [LICENSE](../LICENSE) for details.
