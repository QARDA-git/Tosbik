# 🐢 Tosbik — Masaüstü Pixel-Art Kaplumbağa & Gemini Asistanı

**Tosbik**, Windows masaüstünde her zaman üstte yaşayan, gerçek zamanlı mevsim ve gün saati döngüsüne sahip sevimli bir **pixel-art kaplumbağa** ve işini bölmeden çalışan **Türkçe sesli/yazılı Gemini yapay zeka asistanıdır**.

Tamamen **C# (.NET 8 WPF)** ile geliştirilmiştir; harici tarayıcı motoru veya ağır bağımlılık gerektirmez.

---

<img width="404" height="228" alt="tosbik" src="https://github.com/user-attachments/assets/7b420955-fa10-41c1-b3e3-88388298241c" />

---

## ✨ Öne Çıkan Özellikler

### 🌿 Canlı Pixel-Art Çimenlik
- **100×56 Pixel-Art Motoru:** Keskin piksel ölçekleme (`NearestNeighbor`) ve el çizimi 11 kaplumbağa animasyonu.
- **Gerçek Zamanlı Ortam:** Takvime göre 4 mevsim (**Kış, İlkbahar, Yaz, Sonbahar**) ve saate göre 4 ışık/hava durumu (**Sabah, Öğlen, İkindi, Akşam**).
- **Etkileşimli Besleme & Sevme:** Acıktığında sol çimene düşen 8 farklı meyve/sebze, tıklayınca yürüyüp yeme animasyonu, sevince farklı tepkiler, `←/→` veya `A/D` ile yürütme ve 8-bit retro ses efektleri.
- **9 Pixel-Art Aksesuar:** Gözlük, atkı+bere, çiçek, sonbahar yaprağı, altın taç, parti şapkası, kulaklık ve fiyonk.

### 🎙️ Türkçe Sesli & Yazılı Gemini Asistanı
- **Doğrudan Gemini API Desteği:** `gemini-4-hydrogen`, `gemini-3.5-flash-lite` ve diğer güncel modellerle hızlı çalışma.
- **Türkçe Sesli Komut (`F9` / `Ctrl+Alt+F9`):** Mikrofon seçimi, otomatik ses algılama (sessizlikte otomatik gönderim) ve sohbet içinde algılanan cümle önizlemesi.
- **Türkçe Sesli Okuma:** Windows yerel ses motoru ile isteğe bağlı sesli yanıt.

### ⚡ İşini Bölmeyen Masaüstü Kontrolü
- **Arka Plan Modu:** Aktif pencereni bozmadan uygulama açma, ses/parlaklık/medya kontrolü, not oluşturma, dosya/klasör yönetimi ve PowerShell desteği.
- **Oyun & Uygulama Algılama:** Masaüstü (`.lnk`, `.url`) ve Başlat Menüsü kısayollarını puanlı eşleştirme ile tek komutta başlatma.
- **Doğrudan Medya Oynatma:** YouTube videolarını aramada bırakmadan doğrudan açma, Spotify'da şarkı başlatma.
- **Görsel Ekran Kontrolü:** İsteğe bağlı ekran inceleme ve görsel tıklama ajanı (`F12` acil durdurma güvenliğiyle).

---

## 🚀 İndir & Çalıştır (Kurulumsuz)

1. Sağ taraftaki **[Releases](../../releases)** bölümünden en güncel **`Tosbik.exe`** dosyasını indir.
2. **`Tosbik.exe`** dosyasına çift tıkla (ekstra kurulum veya .NET gerektirmez).
3. Sağdaki **Ayarlar** ikonuna tıkla ve kendi [Google Gemini API](https://aistudio.google.com/apikey) anahtarını girip **Kaydet**'e bas.
4. İstersen **Mikrofon & Ses** bölümünden mikrofonunu seçip **Test Et** ile doğrula.

---

## 🛠️ Kaynak Koddan Derleme (Geliştiriciler İçin)

Gereksinimler: **Windows 10/11** ve **[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)**

```powershell
# Geliştirme modunda çalıştır
dotnet run --project TosbikSharp/TosbikSharp.csproj

# Tek dosya (self-contained) .exe olarak derle
dotnet publish TosbikSharp/TosbikSharp.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

> **Gizlilik Notu:** `pet_config.json`, `pet_data.json`, `pet_memory.json` ve `pet_action_log.jsonl` dosyaları yalnızca kullanıcının kendi bilgisayarında yerel olarak oluşturulur; API anahtarı dışarı paylaşılmaz.
