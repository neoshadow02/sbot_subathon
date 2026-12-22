# ⏱️ Streamer.bot Subathon Core (`sbot_subathon`)

🌐 **Langues :** [🇩🇪 Deutsch](README.de.md) · [🇺🇸 English](README.en.md) · [🇪🇸 Español](README.es.md) · **🇫🇷 Français** · [🇧🇷 Português (BR)](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Langues](https://img.shields.io/badge/Langues-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Astuce :** Ce plugin peut également être installé et mis à jour en 1 clic via **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

Système **Subathon** multilingue et résistant aux redémarrages pour **Streamer.bot v1.0.7+** avec **interface WPF native en mode sombre**, contrôle par chat ou événements Twitch, variables OBS prêtes à l'emploi, **8 langues intégrées + `custom`** et **mise à jour Dual-Channel GitHub (`Stable` / `Dev` & Rollback)**.

---

## ✨ Points forts

- **🖥️ Interface WPF multilingue en mode sombre (5 onglets) :** Détecte automatiquement la langue de Windows (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl` ; secours `en`), mémorise votre choix et utilise l'anglais comme base en mode `custom`.
- **🛡️ Résistant aux crashs :** Tous les états (`Stopped`, `Running`, `Paused`, `Ended`) et horodatages UTC sont persistés en toute sécurité.
- **⏱️ Format de durée flexible :** Prend en charge `d`, `h`, `m`, `s` (ex. `1h30m`, `5d12h`, `300s`).
- **💾 Persistance JSON & sauvegardes auto :** Enregistrement atomique dans `plugins\sbot_subathon\data\settings.json` (rotation des 10 dernières sauvegardes).
- **🔄 Mise à jour Dual-Channel (Broadcaster uniquement) :** `!subathonUpdate [stable|dev]` et `!subathonGetUpdate` avec vérification `SHA256SUMS` et rollback.

---

## 🚀 Installation rapide (1 clic)

1. Copiez le contenu de [`import.sb`](../import.sb) → **Streamer.bot** → **Import** → **Ctrl+V** → **Import**.
2. Ouvrez **`[Subathon] - Core - Main Engine`** → **Execute C# Code** → onglet **References** → **Find Refs** → **Save and Compile**.
3. Ouvrez **`[Subathon] - Settings GUI - Open GUI`** → clic droit → **Test Trigger** → configurez → **💾 Enregistrer**.
4. Activez les commandes dans le groupe `[sbot_subathon] Subathon`.

*(Pour les mises à jour, utilisez [`update.sb`](../update.sb) avec **Overwrite Existing**.)*

---

## 📄 Licence

Ce projet est sous licence **Apache-2.0** — voir [LICENSE](../LICENSE).
