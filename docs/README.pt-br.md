# ⏱️ Streamer.bot Subathon Core (`sbot_subathon`)

🌐 **Idiomas:** [🇩🇪 Deutsch](README.de.md) · [🇺🇸 English](README.en.md) · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · **🇧🇷 Português (BR)** · [🇹🇷 Türkçe](README.tr.md) · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Idiomas](https://img.shields.io/badge/Idiomas-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **Dica:** Este plugin também pode ser instalado e atualizado com 1 clique pelo **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)**.

Sistema **Subathon** multilíngue e seguro contra quedas/reinícios para **Streamer.bot v1.0.7+** com **GUI WPF nativa em modo escuro**, controle por chat ou eventos da Twitch, variáveis prontas para OBS, **8 idiomas integrados + `custom`** e **atualizador Dual-Channel do GitHub (`Stable` / `Dev` + Rollback)**.

---

## ✨ Destaques

- **🖥️ GUI WPF multilíngue em modo escuro (5 abas):** Detecta automaticamente o idioma do Windows (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; fallback `en`), salva sua escolha e usa inglês como base no modo `custom`.
- **🛡️ Seguro contra reinícios:** Todos os estados (`Stopped`, `Running`, `Paused`, `Ended`) e timestamps UTC são salvos de forma persistente.
- **⏱️ Formato de tempo flexível:** Suporta combinações de `d`, `h`, `m`, `s` (ex.: `1h30m`, `5d12h`, `300s`).
- **💾 Persistência JSON e backups automáticos:** Salvamento atômico em `plugins\sbot_subathon\data\settings.json` com rotação de 10 backups.
- **🔄 Atualizador Dual-Channel (apenas Broadcaster):** `!subathonUpdate [stable|dev]` e `!subathonGetUpdate` com verificação `SHA256SUMS` e rollback.

---

## 🚀 Instalação rápida (1 clique)

1. Copie o conteúdo de [`import.sb`](../import.sb) → **Streamer.bot** → **Import** → **Ctrl+V** → **Import**.
2. Abra **`[Subathon] - Core - Main Engine`** → **Execute C# Code** → aba **References** → **Find Refs** → **Save and Compile**.
3. Abra **`[Subathon] - Settings GUI - Open GUI`** → clique direito → **Test Trigger** → ajuste as opções → **💾 Salvar**.
4. Ative os comandos no grupo `[sbot_subathon] Subathon`.

*(Para atualizações, use [`update.sb`](../update.sb) com **Overwrite Existing**.)*

---

## 📄 Licença

Este projeto está sob a licença **Apache-2.0** — veja [LICENSE](../LICENSE).
