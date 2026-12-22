# ⏱️ Streamer.bot Subathon Core (`sbot_subathon`)

🌐 **Talen:** [🇩🇪 Deutsch](README.de.md) · [🇺🇸 English](README.en.md) · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português (BR)](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · **🇳🇱 Nederlands** · [🇵🇱 Polski](README.pl.md)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Talen](https://img.shields.io/badge/Talen-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Tip:** Deze plugin kan ook met 1 klik worden geïnstalleerd en bijgewerkt via **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

Een meertalig, crash- en herstartbestendig **Subathon-systeem** voor **Streamer.bot v1.0.7+** met een native **meertalige Dark-Mode WPF Settings-GUI**, flexibele tijdregeling via chat of Twitch-events, kant-en-klare OBS-variabelen, **8 ingebouwde talen + `custom`** en een **Dual-Channel GitHub-updater (`Stable` / `Dev` & Rollback)**.

---

## ✨ Hoogtepunten

- **🖥️ Meertalige Dark-Mode WPF Settings-GUI (5 tabbladen):** Detecteert automatisch je Windows-taal (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; fallback `en`), onthoudt je keuze en gebruikt Engels als GUI-basis in `custom`-modus.
- **🛡️ Crash- & herstartbestendig:** Alle statussen (`Stopped`, `Running`, `Paused`, `Ended`) en UTC-tijdstempels worden veilig opgeslagen.
- **⏱️ Flexibel tijdformaat:** Ondersteunt combinaties van `d`, `h`, `m`, `s` (bijv. `1h30m`, `5d12h`, `300s`).
- **💾 Centrale JSON-opslag & auto-back-ups:** Atomische opslag in `plugins\sbot_subathon\data\settings.json` met rotatie van 10 back-ups.
- **🔄 Dual-Channel Updater (alleen Broadcaster):** `!subathonUpdate [stable|dev]` en `!subathonGetUpdate` met `SHA256SUMS`-verificatie en rollback.

---

## 🚀 Snelstart & Installatie (1-klik import)

1. Kopieer de volledige string uit [`import.sb`](../import.sb) → **Streamer.bot** → **Import** → **Ctrl+V** → **Import**.
2. Open **`[Subathon] - Core - Main Engine`** → **Execute C# Code** → tab **References** → **Find Refs** → **Save and Compile**.
3. Open **`[Subathon] - Settings GUI - Open GUI`** → rechtermuisknop → **Test Trigger** → stel in → **💾 Opslaan**.
4. Schakel onder **Commands** de commando's in de groep `[sbot_subathon] Subathon` in.

*(Gebruik voor updates bij voorkeur [`update.sb`](../update.sb) met **Overwrite Existing**.)*

---

## 📄 Licentie

Dit project valt onder de **Apache-2.0**-licentie — zie [LICENSE](../LICENSE).
