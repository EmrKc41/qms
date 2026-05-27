# QualiTrack — Project Guide for Future Claude Sessions

> Read this before any work in this repo.

## Identity

- **What:** WPF desktop app (.NET 8) for tracking manufacturing quality data — OK/NOK/Rework counts per reference per shift.
- **Who:** Single-user (the project owner). Future B2B sale path possible — keep `factory_id` in schema, but no auth/RLS/roles unless explicitly requested.
- **Stack:** WPF + MVVM (CommunityToolkit.Mvvm) · Supabase PostgREST · Clean Architecture (4 projects) · SQLite local cache · ClosedXML · QuestPDF · Excel COM Interop (PDF stage).
- **Language:** Communicate with the user in **Turkish**. Code/comments/commits in **English**.

## Real Workflow (this drives every design decision)

1. Operators fill paper forms during each of 3 shifts (A 00–08 · B 08–16 · C 16–24).
2. End of 3rd shift, user manually types data into QualiTrack — Excel-like grid, one row per reference.
3. User clicks **"Excel Üret"** → workbook lands on Desktop (`%USERPROFILE%/Desktop/QualiTrack/`):
   - Sheet 1 "Veri": data table styled like the user's existing template
   - Sheet 2 "Grafik": native Excel chart (clustered column + FTT line, sorted by total desc)
   - Sheet 3 "Hata Fotoğrafları": **empty template** with image placeholders + caption labels for NOK > 0 references. User pastes WhatsApp photos manually.
4. User opens the xlsx, pastes photos, saves.
5. User clicks **"PDF Üret"** → QualiTrack opens that xlsx via Excel COM (invisible), exports chart + photo sheet as PNGs, builds PDF with rule-based commentary paragraph + KPI table + embedded PNGs. Saved next to the xlsx.
6. User attaches both files to a corporate email manually. **QualiTrack does NOT send mail.**

## Domain Glossary

- **FW** = **Firewall** alanı (factory technical term, NOT software firewall).
- **ALT FW** = alt kat firewall alanı.
- **ÜST FW** = üst kat firewall alanı.
- **FTT** = First Time Through (= OK / Toplam).
- **NOK** = Not OK (defective unit).
- **RW** = Rework.

## Hard Rules ("DO NOT" list)

- **Do not** add chart libraries to the UI layer (no LiveCharts, no OxyPlot.Wpf). Chart rendering happens **only inside the reporting layer** to produce PNGs embedded in the Excel/PDF outputs. **ScottPlot (core)** is the approved renderer for those PNGs.
- **Do not** use Office COM Interop for anything other than (a) opening an existing xlsx, (b) exporting its chart/sheet to PNG, (c) closing it. No editing via COM.
- **Do not** reintroduce Supabase Storage / `images` table / `IImageStorage` / `SupabaseImageStorage`. Photos live only inside the Excel that the user assembles.
- **Do not** add login, RLS, role checks, multi-user UI, or notification/email sending — single-user mode.
- **Do not** propose AI commentary (Claude API). The PDF paragraph is rule-based, no external API call.
- **Do not** target a framework other than `net8.0` (libs) / `net8.0-windows` (Desktop).
- **Do not** switch UI frameworks (no WPF-UI / HandyControl / ModernWpf). The app uses **MaterialDesignInXamlToolkit** (light theme, Indigo primary). Brand accent stays `#1F4E78` to match the Excel/PDF outputs. Theme/style overrides go to `Themes/QualiTrack.xaml`.
- **Do not** reorder `Themes/QualiTrack.xaml` blocks. WPF `StaticResource` does NOT support forward references. The mandatory order is: converters → colors → brushes → typography → drawings → implicit styles → keyed styles. The policy comment at the top of that file is the source of truth.
- **Do not** add new theme resource keys without also adding them to the `required[]` list in `App.xaml.cs::VerifyCriticalResources` — this is the fail-fast guard that catches missing/renamed resources at startup instead of crashing later when a view renders.
- **Do not** reference MDIX named styles (`MaterialDesignRaisedButton`, `MaterialDesignFlatButton`, `MaterialDesignTabRadioButton`, `MaterialDesignFloatingHint*`, `MaterialDesignDataGrid`, etc.) — these were removed in MDIX 5.x. Only the brush keys `MaterialDesignBody / Paper / CardBackground / Divider` and the `materialDesign:` attached properties (`HintAssist.Hint`, `ButtonAssist.CornerRadius`, `ElevationAssist.Elevation`, `DataGridAssist.*`) are safe.

## Required Skills for Tasks

| Task type | Skill |
|---|---|
| New feature / behavior change | `brainstorming` first, then `writing-plans` |
| Bug or unexpected behavior | `systematic-debugging` before proposing fix |
| Writing new code/feature | `test-driven-development` |
| Before claiming "done" / committing | `verification-before-completion` |
| Receiving review feedback | `receiving-code-review` |

## Project Layout

```
QualiTrack.sln
db/
  schema.sql                  -- run on Supabase SQL editor; drop+recreate safe (no live data yet)
src/
  QualiTrack.Domain/          -- Entities, Shift enum (A/B/C), ShiftSchedule
  QualiTrack.Application/     -- Abstractions, DTOs, services (rule-based commentary lives here)
  QualiTrack.Infrastructure/  -- Supabase repositories, SQLite cache, Reporting (Excel + PDF builders)
  QualiTrack.Desktop/         -- WPF Views, ViewModels, App composition root
```

## Build & Run

```pwsh
dotnet restore
dotnet build -c Debug
dotnet run --project src/QualiTrack.Desktop
```

In Visual Studio: set **QualiTrack.Desktop** as startup project, F5.

## Supabase Config

`src/QualiTrack.Desktop/appsettings.json`:

```json
{
  "Supabase": {
    "Url": "https://fwgwqoicnlbhsnsjvcwm.supabase.co",
    "PublishableKey": "sb_publishable_V6tN2NotElraQvFZApm0nA_8_304_6J",
    "FactoryId": "<uuid from factories table>"
  },
  "Reports": {
    "OutputFolder": "%USERPROFILE%/Desktop/QualiTrack"
  }
}
```

## Schema Snapshot

- `factories` (single row in single-user mode)
- `projects (id, code, name, is_active)` — e.g. "V710 FW"
- `parts (id, project_id, reference_code, tag_no, part_no, part_name, is_active)` — e.g. "K-PZ31-V10037-AA"
- `defect_catalog (id, code, label, is_active)`
- `production_entries (id, factory_id, project_id, part_id, date, week_no, shift smallint(1=A,2=B,3=C), ok_count, nok_count, rework_count, operator_name, defect_description, notes, created_at)`
- `defects (id, entry_id, defect_type, count)`
- View `v_daily_summary` powers the report.
- **No `images` table. No storage bucket.**

## When in Doubt

The user is a Data Reporting Specialist, not a developer. Bias toward:
- Fewer clicks, more keyboard, more "it just worked".
- Excel output that looks identical to what they already mail to managers.
- Errors that say what to do, not what went wrong.
