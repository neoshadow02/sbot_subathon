# ⏱️ Streamer.bot Subathon Core (`sbot_subathon`)

🌐 **Idiomas:** [🇩🇪 Deutsch](README.de.md) · [🇺🇸 English](README.en.md) · **🇪🇸 Español** · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português (BR)](README.pt-br.md) · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Idiomas](https://img.shields.io/badge/Idiomas-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Consejo:** Este plugin también se puede instalar y actualizar con 1 clic mediante **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

Sistema **Subathon** multilingüe y seguro ante cierres/reinicios para **Streamer.bot v1.0.7+** con **interfaz WPF nativa en modo oscuro**, control flexible por chat o eventos de Twitch, variables listas para OBS, **8 idiomas integrados + `custom`** y **actualizador Dual-Channel de GitHub (`Stable` / `Dev` + Rollback)**.

---

## ✨ Aspectos destacados

- **🖥️ Interfaz WPF multilingüe en modo oscuro (5 pestañas):** Detecta automáticamente el idioma de Windows (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; respaldo `en`), guarda tu elección y usa inglés como base en modo `custom`.
- **🛡️ Seguro ante reinicios:** Todos los estados (`Stopped`, `Running`, `Paused`, `Ended`) y marcas UTC se guardan de forma persistente.
- **⏱️ Formato de tiempo flexible:** Admite combinaciones de `d`, `h`, `m`, `s` (ej. `1h30m`, `5d12h`, `300s`).
- **💾 Persistencia JSON y copias automáticas:** Guardado atómico en `plugins\sbot_subathon\data\settings.json` con rotación de 10 copias.
- **🔄 Actualizador Dual-Channel (solo Broadcaster):** `!subathonUpdate [stable|dev]` y `!subathonGetUpdate` con verificación `SHA256SUMS` y rollback.

---

## 🚀 Instalación rápida (1 clic)

1. Copia el texto de [`import.sb`](../import.sb) → **Streamer.bot** → **Import** → **Ctrl+V** → **Import**.
2. Abre **`[Subathon] - Core - Main Engine`** → **Execute C# Code** → pestaña **References** → **Find Refs** → **Save and Compile**.
3. Abre **`[Subathon] - Settings GUI - Open GUI`** → clic derecho → **Test Trigger** → ajusta tus opciones → **💾 Guardar**.
4. Activa los comandos en el grupo `[sbot_subathon] Subathon`.

*(Para actualizar usa [`update.sb`](../update.sb) con **Overwrite Existing**.)*

---

## 📄 Licencia

Este proyecto está bajo la licencia **Apache-2.0** — consulta [LICENSE](../LICENSE).
