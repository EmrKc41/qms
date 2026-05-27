<div align="center">

# ⚙️ Quality Monitoring System  ·  **QMS**

### *Beycelik · Firewall hattı kalite takip & rapor otomasyonu*

[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![WPF](https://img.shields.io/badge/UI-WPF-2E2E2E?logo=windows)](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/)
[![Supabase](https://img.shields.io/badge/DB-Supabase-3ECF8E?logo=supabase&logoColor=white)](https://supabase.com/)
[![Material Design](https://img.shields.io/badge/Design-Material-757575?logo=materialdesign&logoColor=white)](http://materialdesigninxaml.net/)
[![Status](https://img.shields.io/badge/status-production--ready-success)](#)

*Kağıt formlardan yola çıkıp tek tıkla yönetici raporu üreten bir masaüstü uygulaması.*

---

</div>

## 🎯 Bu uygulama ne yapar?

Bir **Veri Raporlama Uzmanı**'nın günlük rutinini ortadan kaldırır:

```
   📝 Kağıt form     ──►   🖊  Excel'e elle giriş    ──►   📊  Grafik yap
        │                       │                            │
        │                       │                            ▼
        │                       │                      📸  WhatsApp foto eşleştir
        │                       │                            │
        ▼                       ▼                            ▼
   ┌─────────────────────────────────────────────────────────────┐
   │                                                             │
   │   ✨  QMS — tek pencere, 4 ekran, iki tıkla rapor   ✨      │
   │                                                             │
   └─────────────────────────────────────────────────────────────┘
                                │
                ┌───────────────┴───────────────┐
                ▼                               ▼
        📑 Excel (3 sayfa)              📄 PDF (yönetici özeti)
        veri · grafik · foto             yorum · vurgular · anomali
                │                               │
                └───────────► 📧 Mail ◄─────────┘
```

**Önce:** vardiya sonu 1.5 saat Excel + WhatsApp + grafik + foto eşleştirme.
**Sonra:** 15 dakika veri girişi + 1 tıklama rapor + 1 tıklama mail.

---

## 🧱 Mimari

Clean Architecture — bağımlılıklar her zaman içeriye doğru akar:

```
┌─────────────────────────────────────────────────────────────────────────┐
│ 🖼️  QualiTrack.Desktop  (WPF · MVVM · MaterialDesignInXamlToolkit)       │
│   Views (XAML) ──► ViewModels ──► Application abstractions               │
│   · Custom title bar (WindowChrome + DWM Win11 rounded corners)          │
│   · Dashboard · Veri Girişi · Rapor · Katalog · Ayarlar                  │
│   · Snackbar toast · F1 shortcut help dialog                             │
└──────────────────────────────────┬──────────────────────────────────────┘
                                   │ depends on
┌──────────────────────────────────▼──────────────────────────────────────┐
│ 🏭  QualiTrack.Infrastructure                                            │
│   · SupabaseProductionRepository / SupabaseCatalogRepository (PostgREST) │
│   · SqliteCache + SyncService            (offline-first write queue)     │
│   · DailyExcelReportBuilder              (ClosedXML · 3 sheets)          │
│   · DailyPdfReportBuilder                (QuestPDF · rule-based prose)   │
│   · ChartImageBuilder                    (ScottPlot → embedded PNG)      │
│   · BrandAssets                          (factory logo single source)    │
└──────────────────────────────────┬──────────────────────────────────────┘
                                   │ implements
┌──────────────────────────────────▼──────────────────────────────────────┐
│ 🧠  QualiTrack.Application                                               │
│   · IProductionRepository · ICatalogRepository · IReportService          │
│   · ISyncService · IClock                                                │
│   · AnalyticsService    (3-rule anomaly detector: trend · σ · hard %)    │
│   · DTOs (DailySummaryRow, AnomalyAlert, DateRange)                      │
└──────────────────────────────────┬──────────────────────────────────────┘
                                   │ depends on
┌──────────────────────────────────▼──────────────────────────────────────┐
│ 💎  QualiTrack.Domain                                                    │
│   · Entities (ProductionEntry, Project, Part, DefectCatalogItem)         │
│   · Enums (Shift A/B/C) + ShiftSchedule (auto-detect from clock)         │
│   · Common (Result<T>)                                                   │
└─────────────────────────────────────────────────────────────────────────┘
```

**Why this layout?** Yarın B2B'ye satılırsa Domain + Application aynen kalır; Web/Mobile UI ya da farklı DB Infrastructure / Desktop'ı değiştirmekle eklenir.

---

## ✨ Öne çıkan özellikler

### 🏠 Dashboard
- **4 KPI kartı** — Bugün vs. dün delta (▲ / ▼) ile
- **7 günlük üretim/FTT şeridi** — günlük zoom-out görünüm
- **En problemli 5 referans** — NOK yüzdesine göre azalan sıralı, açıklamalı

### 📋 Veri Girişi (asıl iş bu ekranda biter)
| Özellik | Açıklama |
|---|---|
| **Excel-benzeri grid** | Tab / Enter ile gezinme, kopyala-yapıştır çalışır |
| **Referans autocomplete** | Parts kataloğundan filtreli dropdown — tipo riski 0 |
| **Hata açıklaması autocomplete** | Defect catalog'tan beslenen smart dropdown |
| **NOK > 0 satır vurgusu** | Sarı arka plan + kırmızı NOK kolonu otomatik vurgu |
| **Canlı KPI şeridi** | Sen yazdıkça toplam/OK/NOK/FTT anlık güncellenir |
| **📋 Pano'dan Yapıştır** | Excel'den kopyala → tek tıkla grid'e parse |
| **📅 Dünden Kopyala** | Son geçerli günün referans listesini boş sayılarla getir |
| **Ctrl+S kaydet** | Tüm satırlar tek seferde Supabase'e |

### 📈 Rapor — vardiya sonunun bel kemiği
- **📊 Canlı önizleme** — tarih/proje seçilince 5 metrik otomatik gelir
- **⚠️ Anomali kartı** — anomali algılanırsa otomatik kırmızı kart açılır
- **📑 Tek tıkla Excel + PDF** — ikisi aynı veri snapshot'ından senkron üretilir, sayı tutmazlık imkânsız

#### 📑 Excel çıktısı (3 sayfa)
1. **"Veri"** — kullanıcının mevcut Excel'iyle birebir aynı görünüm. Beycelik logosu sağ üstte, NOK satırları pembe, FTT yüzdeli, alt toplam.
2. **"Grafik"** — ScottPlot ile çizilip embed edilmiş **bar + FTT line chart** (TOPLAM azalan sıralı).
3. **"Hata Fotoğrafları"** — NOK > 0 referanslar için boş placeholder grid. Kullanıcı WhatsApp fotosunu yapıştırır.

#### 📄 PDF çıktısı (yönetici özeti)
- **Header** — Beycelik logosu + dinamik başlık `{tarih} Kalite Raporu`
- **4 KPI kartı** — TOPLAM · OK · NOK · FTT
- **"Yorum"** — 5 bölümlü profesyonel rapor dili (önceki gün karşılaştırması · FTT bandı değerlendirmesi · top 3 problemli referans · hata türü Pareto · aksiyon önerisi)
- **"Vurgular"** — madde işaretli özet (renkli)
- **"⚠ Anomali"** — algılanan trend/σ/hard threshold alarmları
- **"NOK Tablosu"** — kırmızı vurgulu detay tablo

### 📚 Katalog yönetimi
- **Projeler** — kod + isim (örn. `ALT FW` / `Alt Firewall`)
- **Parçalar** — referans + etiket + parça no + isim, proje bazlı
- **Hata Tipleri** — autocomplete'i besler
- Tüm silmeler **pasifleştirme** — eski raporlar bozulmaz

### 🤖 Anomali algılama (kural tabanlı)
| Kural | Mantık |
|---|---|
| **R1 — Yükselen trend** | 3 vardiya üst üste artan NOK rate, son rate ≥ %2 → uyarı |
| **R2 — σ sapması** | Son gün, önceki 5+ günün ortalamasından ≥ 2σ üstte → uyarı |
| **R3 — Hard threshold** | Tek günde NOK rate ≥ %10 → kritik |

Tetiklenince hem **Rapor ekranında kart** hem **PDF içinde bölüm** hem **toast bildirim** çıkar.

### 🎨 UI / UX
- **Custom title bar** — Windows kırmızı caption yerine Beycelik kurumsal Indigo (#1F4E78)
- **Windows 11 yuvarlak köşeler** — DWM API ile native, drop shadow korunur
- **Material Design** — Indigo primary, light theme
- **Programatik app ikonu** — DrawingImage ile Q + ✓ (vektörel, her boyutta keskin)
- **Beycelik logosu** — title bar · Excel sayfa 1 · PDF header
- **F1 klavye kısayolları rehberi**
- **Toast / Snackbar** — sağ alttaki olay bildirimleri

### 🛡️ Sağlamlık
- **Global exception handler** — XAML parse / DI / async hataları görünür MessageBox
- **`VerifyCriticalResources`** — startup'ta tema anahtarlarını doğrular, eksik varsa hangi key olduğunu söyler
- **Offline-first** — internet kesilirse SQLite cache'e yazılır, online olunca otomatik sync
- **CLAUDE.md** — proje kuralları + "do-not" listesi (gelecek geliştirmeler için pusula)

---

## 🛠️ Tech stack

| Katman | Teknoloji |
|---|---|
| Runtime | **.NET 8** (libs `net8.0`, Desktop `net8.0-windows`) |
| UI | **WPF** + **MaterialDesignInXamlToolkit 5.1** |
| MVVM | **CommunityToolkit.Mvvm** (source-generated `[ObservableProperty]`, `[RelayCommand]`) |
| DI | **Microsoft.Extensions.Hosting** |
| Backend | **Supabase** (PostgREST) |
| Local cache | **SQLite** + **Dapper** |
| Excel | **ClosedXML** |
| PDF | **QuestPDF** (Community license) |
| Charting | **ScottPlot 5** (rendered to PNG, embedded in Excel) |
| Logging | `Microsoft.Extensions.Logging` |

---

## 📁 Proje yapısı

```
QMS/
├── QualiTrack.sln
├── CLAUDE.md                              # gelecek session pusulası
├── beycelik.png                           # marka logosu
├── db/
│   ├── schema.sql                         # Supabase tabloları, indexler, view
│   ├── seed_parts.sql                     # ALT FW (53) + ÜST FW (8) parça katalogu
│   └── seed_defects.sql                   # standart hata tipleri
└── src/
    ├── QualiTrack.Domain/
    │   ├── Entities/                      # ProductionEntry, Project, Part...
    │   ├── Enums/Shift.cs                 # A · B · C (00-08 / 08-16 / 16-24)
    │   └── ShiftSchedule.cs               # saat → vardiya tek kaynak
    ├── QualiTrack.Application/
    │   ├── Abstractions/                  # IProductionRepository, IReportService...
    │   ├── DTOs/                          # DailySummaryRow, AnomalyAlert
    │   └── Services/AnalyticsService.cs   # 3 kural anomali motoru
    ├── QualiTrack.Infrastructure/
    │   ├── Supabase/                      # REST client + 2 repository
    │   ├── LocalCache/                    # SQLite + SyncService
    │   ├── Reporting/
    │   │   ├── DailyExcelReportBuilder.cs # 3 sayfa Excel
    │   │   ├── DailyPdfReportBuilder.cs   # QuestPDF executive PDF
    │   │   ├── ChartImageBuilder.cs       # ScottPlot → PNG
    │   │   └── BrandAssets.cs             # logo yolu helper
    │   └── Configuration/                 # options + DI registration
    └── QualiTrack.Desktop/
        ├── App.xaml(.cs)                  # composition root + verify resources
        ├── MainWindow.xaml(.cs)           # custom title bar + DWM rounded corners
        ├── Assets/beycelik.png
        ├── Themes/QualiTrack.xaml         # strict-ordered resource dictionary
        ├── ViewModels/                    # 5 ekran VM'i + MainViewModel
        ├── Views/                         # Dashboard, DataEntry, Reports, Catalog,
        │                                  # Settings, ShortcutsDialog
        ├── Converters/                    # 3 IValueConverter
        └── Services/                      # IDialogService, IToast
```

---

## 🚀 Hızlı kurulum

### Gereksinimler
- **Windows 10/11** (yuvarlak köşeler 11'de)
- **.NET 8 SDK** veya **.NET 9 SDK** (net8.0 hedefli proje 9 SDK ile de derlenir)
- **Visual Studio 2022 17.8+** (veya `dotnet` CLI)
- **Supabase** projesi (publishable key yeterli — anon)
- **Microsoft Excel** kurulu (Excel görüntülemek için; üretim için şart değil)

### 1️⃣ Supabase tarafı

Supabase Dashboard → **SQL Editor**:

```sql
-- 1) Tablolar, indexler, view
-- db/schema.sql içeriğini yapıştır → Run

-- 2) Katalog seed'i (ALT FW + ÜST FW)
-- db/seed_parts.sql içeriğini yapıştır → Run

-- 3) Standart hata tipleri
-- db/seed_defects.sql içeriğini yapıştır → Run

-- 4) Anon role'ün CRUD izinlerini ver
grant usage on schema public to anon, authenticated;
grant select, insert, update, delete
    on all tables in schema public to anon, authenticated;
alter default privileges in schema public
    grant select, insert, update, delete on tables to anon, authenticated;

-- 5) FactoryId'yi al, appsettings.json'a yapıştır
select id::text from factories;
```

### 2️⃣ Config

`src/QualiTrack.Desktop/appsettings.json`:

```json
{
  "Supabase": {
    "Url":            "https://YOUR-PROJECT.supabase.co",
    "PublishableKey": "sb_publishable_...",
    "FactoryId":      "BURAYA-UUID-YAPIŞTIR"
  },
  "Cache":   { "Path":         "%LOCALAPPDATA%/QualiTrack/local.db" },
  "Reports": { "OutputFolder": "%USERPROFILE%/Desktop/QualiTrack"  }
}
```

### 3️⃣ Çalıştır

```pwsh
dotnet restore
dotnet build -c Release
dotnet run --project src/QualiTrack.Desktop
```

VS'de: **QualiTrack.Desktop** startup project, **F5**.

---

## 🎮 Klavye kısayolları

| Tuş | İşlem |
|---|---|
| `Ctrl + S` | Veri Girişi → Tüm satırları Supabase'e kaydet |
| `Ctrl + Enter` | Veri Girişi → Yeni satır ekle |
| `F1` | Klavye kısayolları rehberini aç |
| `Tab` / `Enter` | DataGrid hücreleri arasında gez |
| `Ctrl + C` / `V` | Excel ↔ grid kopyala-yapıştır |
| `Esc` | Açık dialog'u kapat |

---

## 🗺️ Gelecek özellikler (roadmap)

- [ ] Operatör performans kırılımı (alan zaten şemada, doldurulması kaldı)
- [ ] Excel import — eski ayların verilerini Supabase'e taşıma
- [ ] Haftalık / aylık özet PDF (günlük raporun "zoom out" hali)
- [ ] Karanlık tema toggle
- [ ] Otomatik yedek (SQLite cache export)
- [ ] Production build paketi (`dotnet publish -r win-x64 --self-contained`)

---

## 📜 Notlar

- **Publishable key** anon yetkilidir (frontend için güvenli) — repo'ya commit edilmesi normal.
- `appsettings.local.json` ignore listede; geliştirici-spesifik override için kullanılır.
- `CLAUDE.md` projeyi açan AI session'ları için bağlam dosyası — "ne yapılmaz" kuralları orada.

---

<div align="center">

*Made with ☕ and a lot of "şu yorumu biraz daha profesyonel hale getirebilir miyiz?" iterations.*

**Beycelik · Quality Monitoring System**

</div>
