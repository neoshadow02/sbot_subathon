# ⏱️ Streamer.bot Subathon Core (`sbot_subathon`)

🌐 **Diller:** [🇩🇪 Deutsch](README.de.md) · [🇺🇸 English](README.en.md) · [🇪🇸 Español](README.es.md) · [🇫🇷 Français](README.fr.md) · [🇧🇷 Português (BR)](README.pt-br.md) · **🇹🇷 Türkçe** · [🇳🇱 Nederlands](README.nl.md) · [🇵🇱 Polski](README.pl.md)

![Streamer.bot](https://img.shields.io/badge/Streamer.bot-v1.0.7%2B-blueviolet)
![C#](https://img.shields.io/badge/C%23-7.3%20%2F%20.NET%204.8-blue)
![Diller](https://img.shields.io/badge/Diller-8%20%2B%20custom-brightgreen)
![Version](https://img.shields.io/badge/Version-v1.2.0-0284c7)
![License](https://img.shields.io/badge/License-Apache--2.0-lightgrey)

> 🧩 **İpucu:** Bu eklenti **[Streamer.bot Plugin Center](https://github.com/neoshadow02/sbot_plugin_center)** üzerinden tek tıkla kurulabilir ve güncel tutulabilir.

**Streamer.bot v1.0.7+** için yerel **çok dilli koyu tema WPF Ayarlar Arayüzü**, sohbet ve Twitch etkinlikleriyle esnek süre kontrolü, hazır OBS değişkenleri, **8 yerleşik dil + `custom`** ve **Çift Kanallı GitHub Güncelleyici (`Stable` / `Dev` + Rollback)** içeren çökme korumalı **Subathon sistemi**.

---

## ✨ Öne Çıkanlar

- **🖥️ Çok Dilli Koyu Tema WPF Arayüzü (5 Sekme):** Windows dilini otomatik algılar (`de`, `en`, `es`, `fr`, `pt-br`, `tr`, `nl`, `pl`; yedek `en`), seçiminizi kaydeder ve `custom` modunda arayüz için İngilizceyi temel alır.
- **🛡️ Çökme ve Yeniden Başlatma Korumalı:** Tüm durumlar (`Stopped`, `Running`, `Paused`, `Ended`) ve UTC zaman damgaları kalıcı olarak saklanır.
- **⏱️ Esnek Süre Biçimi:** `d`, `h`, `m`, `s` kombinasyonlarını destekler (örn. `1h30m`, `5d12h`, `300s`).
- **💾 Merkezi JSON Kaydı ve Otomatik Yedekler:** `plugins\sbot_subathon\data\settings.json` altında atomik kayıt ve 10 yedek saklama.
- **🔄 Çift Kanallı Güncelleyici (Sadece Yayıncı):** `SHA256SUMS` doğrulaması ve geri alma destekli `!subathonUpdate` ve `!subathonGetUpdate`.

---

## 🚀 Hızlı Kurulum (1 Tık)

1. [`import.sb`](../import.sb) içeriğini kopyalayın → **Streamer.bot** → **Import** → **Ctrl+V** → **Import**.
2. **`[Subathon] - Core - Main Engine`** → **Execute C# Code** → **References** → **Find Refs** → **Save and Compile**.
3. **`[Subathon] - Settings GUI - Open GUI`** → sağ tık → **Test Trigger** → ayarları düzenleyin → **💾 Kaydet**.
4. **Commands** altında `[sbot_subathon] Subathon` grubundaki komutları etkinleştirin.

*(Güncellemeler için **Overwrite Existing** ile [`update.sb`](../update.sb) kullanın.)*

---

## 📄 Lisans

Bu proje **Apache-2.0** lisansı altındadır — ayrıntılar için [LICENSE](../LICENSE).
