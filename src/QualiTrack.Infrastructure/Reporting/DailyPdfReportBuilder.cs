using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QualiTrack.Application.Abstractions;
using QualiTrack.Application.DTOs;
using QualiTrack.Application.Services;
using QualiTrack.Domain.Entities;
using QualiTrack.Infrastructure.Configuration;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace QualiTrack.Infrastructure.Reporting;

/// <summary>
/// Builds a single-page executive PDF report:
///   - Header (title, project, date)
///   - 4 KPI cards (Toplam, OK, NOK, FTT)
///   - Rule-based commentary paragraph
///   - NOK > 0 reference table with descriptions
///
/// Excel-independent: pulls data directly from the repository, so it works
/// even if the corresponding xlsx is open or absent.
/// </summary>
public sealed class DailyPdfReportBuilder
{
    private readonly IProductionRepository _entries;
    private readonly ICatalogRepository    _catalog;
    private readonly AnalyticsService      _analytics;
    private readonly ReportsOptions        _opt;
    private readonly ILogger<DailyPdfReportBuilder> _log;

    static DailyPdfReportBuilder()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public DailyPdfReportBuilder(
        IProductionRepository entries,
        ICatalogRepository    catalog,
        AnalyticsService      analytics,
        IOptions<ReportsOptions> opt,
        ILogger<DailyPdfReportBuilder> log)
    {
        _entries = entries; _catalog = catalog; _analytics = analytics;
        _opt = opt.Value; _log = log;
    }

    public async Task<string> BuildAsync(DateOnly day, Guid projectId, CancellationToken ct = default)
    {
        var projects = await _catalog.GetProjectsAsync(ct);
        var project  = projects.FirstOrDefault(p => p.Id == projectId)
                       ?? throw new InvalidOperationException($"Project {projectId} not found.");

        var rows = await _entries.GetDailySummaryAsync(day, projectId, ct);
        if (rows.Count == 0)
            throw new InvalidOperationException(
                $"{day:dd.MM.yyyy} tarihinde {project.Code} için veri bulunamadı.");

        var totals    = ComputeTotals(rows);
        var anomalies = await _analytics.DetectAsync(day, projectId, ct);

        // Previous working day comparison (look back up to 7 days).
        IReadOnlyList<DailySummaryRow> prevRows = Array.Empty<DailySummaryRow>();
        DateOnly? prevDay = null;
        for (var i = 1; i <= 7; i++)
        {
            var probe = day.AddDays(-i);
            var p = await _entries.GetDailySummaryAsync(probe, projectId, ct);
            if (p.Count > 0) { prevRows = p; prevDay = probe; break; }
        }
        var prevTotals = prevRows.Count > 0 ? ComputeTotals(prevRows) : null;

        var outDir = Path.GetFullPath(_opt.ExpandedOutputFolder);
        Directory.CreateDirectory(outDir);
        var fileName = $"{day:yyyy-MM-dd}_{Sanitize(project.Code)}_RAPOR.pdf";
        var path     = Path.Combine(outDir, fileName);

        var doc = Document.Create(c => c.Page(p =>
        {
            p.Size(PageSizes.A4);
            p.Margin(28);
            p.DefaultTextStyle(t => t.FontSize(11).FontFamily(Fonts.Calibri));

            p.Header().Element(h => Header(h, project, day));
            p.Content().Column(col =>
            {
                col.Spacing(16);
                col.Item().Element(e => KpiCards(e, totals));
                col.Item().Element(e => Commentary(e, project, day, rows, totals, prevDay, prevTotals));
                col.Item().Element(e => Highlights(e, rows, totals, prevTotals));
                if (anomalies.Count > 0)
                    col.Item().Element(e => AnomalySection(e, anomalies));
                col.Item().Element(e => NokTable(e, rows));
            });
            p.Footer().AlignCenter().Text(t =>
            {
                t.Span("QualiTrack · ").FontSize(9).FontColor(Colors.Grey.Darken1);
                t.Span($"{day:dd.MM.yyyy} {project.Code}").FontSize(9).FontColor(Colors.Grey.Darken1);
                t.Span(" · Sayfa ").FontSize(9).FontColor(Colors.Grey.Darken1);
                t.CurrentPageNumber().FontSize(9).FontColor(Colors.Grey.Darken1);
                t.Span(" / ").FontSize(9).FontColor(Colors.Grey.Darken1);
                t.TotalPages().FontSize(9).FontColor(Colors.Grey.Darken1);
            });
        }));

        doc.GeneratePdf(path);
        _log.LogInformation("PDF saved → {Path}", path);
        return path;
    }

    // ================================================================ Sections

    private static void Header(IContainer c, Project project, DateOnly day)
    {
        var tr      = new System.Globalization.CultureInfo("tr-TR");
        var dateStr = day.ToString("dd.MM.yyyy", tr);
        var dayName = day.ToString("dddd", tr);
        var logo    = BrandAssets.FactoryLogoPath;

        c.PaddingBottom(12).BorderBottom(2).BorderColor("#1F4E78").Column(col =>
        {
            col.Item().Row(r =>
            {
                // Left: factory logo (if available) + report title
                r.RelativeItem().Row(inner =>
                {
                    if (logo is not null)
                    {
                        inner.ConstantItem(80).PaddingRight(12).AlignMiddle()
                            .Image(logo).FitWidth();
                    }
                    inner.RelativeItem().Column(left =>
                    {
                        left.Item().Text($"{dateStr} Kalite Raporu")
                            .FontSize(20).Bold().FontColor("#1F4E78");
                        left.Item().Text($"{project.Code} — {project.Name}")
                            .FontSize(12).FontColor(Colors.Grey.Darken2);
                    });
                });

                r.ConstantItem(180).AlignRight().Column(right =>
                {
                    right.Item().AlignRight().Text(day.ToString("dd MMMM yyyy", tr))
                        .FontSize(13).SemiBold();
                    right.Item().AlignRight().Text($"{dayName} · Hafta {System.Globalization.ISOWeek.GetWeekOfYear(day.ToDateTime(TimeOnly.MinValue))}")
                        .FontSize(10).FontColor(Colors.Grey.Darken1);
                });
            });
        });
    }

    private static void KpiCards(IContainer c, Totals t)
    {
        c.Row(row =>
        {
            row.RelativeItem().Element(e => KpiCard(e, "TOPLAM",  t.Toplam.ToString("N0"), "#1F4E78"));
            row.ConstantItem(8);
            row.RelativeItem().Element(e => KpiCard(e, "OK",      t.Ok.ToString("N0"),     "#2E7D32"));
            row.ConstantItem(8);
            row.RelativeItem().Element(e => KpiCard(e, "NOK",     t.Nok.ToString("N0"),    "#C62828"));
            row.ConstantItem(8);
            row.RelativeItem().Element(e => KpiCard(e, "FTT",     t.Ftt.ToString("P2"),    "#1565C0"));
        });
    }

    private static void KpiCard(IContainer c, string label, string value, string color)
    {
        c.Background("#F4F6F8").Padding(12).Column(col =>
        {
            col.Item().Text(label).FontSize(10).FontColor(Colors.Grey.Darken2).LetterSpacing(0.1f);
            col.Item().PaddingTop(4).Text(value).FontSize(22).Bold().FontColor(color);
        });
    }

    private static void Commentary(IContainer c, Project project, DateOnly day,
                                   IReadOnlyList<DailySummaryRow> rows, Totals t,
                                   DateOnly? prevDay, Totals? prevTotals)
    {
        var paragraph = BuildCommentary(project, day, rows, t, prevDay, prevTotals);

        c.Background("#FFFCEF").BorderLeft(4).BorderColor("#F9A825").Padding(14).Column(col =>
        {
            col.Item().Text("Yorum").FontSize(11).SemiBold().FontColor("#8A6D00");
            col.Item().PaddingTop(6).Text(paragraph).FontSize(11).LineHeight(1.45f).Justify();
        });
    }

    /// <summary>
    /// Compact bullet-list block under the prose paragraph.  Gives the
    /// executive reader the numbers in seconds without re-reading prose.
    /// </summary>
    private static void Highlights(IContainer c, IReadOnlyList<DailySummaryRow> rows,
                                   Totals t, Totals? prevTotals)
    {
        var items = new List<(string Label, string Value, string Color)>();

        // FTT band
        var (band, bandColor) = FttBand(t.Ftt);
        items.Add(("FTT Bandı", band, bandColor));

        // Previous day comparison
        if (prevTotals is not null && prevTotals.Toplam > 0)
        {
            var diffPct = (double)(t.Toplam - prevTotals.Toplam) / prevTotals.Toplam;
            var arrow   = diffPct >= 0 ? "▲" : "▼";
            items.Add(("Önceki güne göre üretim",
                $"{arrow} %{Math.Abs(diffPct) * 100:F1}  ({prevTotals.Toplam:N0} → {t.Toplam:N0})",
                diffPct >= 0 ? "#2E7D32" : "#C62828"));

            var fttDelta = (t.Ftt - prevTotals.Ftt) * 100;
            var fttArrow = fttDelta >= 0 ? "▲" : "▼";
            items.Add(("Önceki güne göre FTT",
                $"{fttArrow} {Math.Abs(fttDelta):F2} puan  (%{prevTotals.Ftt * 100:F2} → %{t.Ftt * 100:F2})",
                fttDelta >= 0 ? "#2E7D32" : "#C62828"));
        }

        // Top problem ref
        var worst = rows.Where(r => r.Nok > 0).OrderByDescending(r => r.HataFreq).FirstOrDefault();
        if (worst is not null)
            items.Add(("En Yüksek Hata Oranı",
                $"{worst.ReferenceCode}  ·  %{worst.HataFreq * 100:F2}  ({worst.Nok:N0}/{worst.Toplam:N0})",
                "#C62828"));

        // Defect type frequency (Pareto)
        var defectFreq = rows
            .Where(r => r.Nok > 0 && !string.IsNullOrWhiteSpace(r.DefectDescription))
            .GroupBy(r => r.DefectDescription!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new { Label = g.Key, Refs = g.Count(), Nok = g.Sum(r => r.Nok) })
            .OrderByDescending(x => x.Nok)
            .Take(3)
            .ToList();
        if (defectFreq.Count > 0)
            items.Add(("Baskın Hata Tipleri",
                string.Join("  ·  ",
                    defectFreq.Select(d => $"{d.Label} ({d.Nok:N0} NOK / {d.Refs} ref.)")),
                "#1F4E78"));

        // Rework count
        if (t.Rw > 0)
            items.Add(("Rework",
                $"{t.Rw:N0} parça",
                "#F9A825"));

        if (items.Count == 0) return;

        c.PaddingTop(2).Column(col =>
        {
            col.Item().Text("Vurgular").FontSize(11).SemiBold().FontColor("#1F4E78");
            col.Item().PaddingTop(4).Column(inner =>
            {
                foreach (var it in items)
                    inner.Item().PaddingVertical(2).Row(r =>
                    {
                        r.ConstantItem(8).AlignTop().Text("•").FontColor(it.Color).Bold();
                        r.ConstantItem(170).Text(it.Label).FontSize(10).FontColor(Colors.Grey.Darken2);
                        r.RelativeItem().Text(it.Value).FontSize(10).SemiBold().FontColor(it.Color);
                    });
            });
        });
    }

    private static (string Band, string Color) FttBand(double ftt) => ftt switch
    {
        >= 0.995 => ("Mükemmel · ≥ %99.5",     "#2E7D32"),
        >= 0.990 => ("Hedef Üstü · ≥ %99",     "#388E3C"),
        >= 0.970 => ("Kabul Edilebilir · %97-99", "#1565C0"),
        >= 0.950 => ("Sınır · %95-97 · İzleme önerilir", "#F9A825"),
        _        => ("Hedef Altı · < %95 · Aksiyon gerek", "#C62828"),
    };

    private static void AnomalySection(IContainer c, IReadOnlyList<AnomalyAlert> alerts)
    {
        c.Background("#FFEBEE").BorderLeft(4).BorderColor("#C62828").Padding(14).Column(col =>
        {
            col.Item().Text($"⚠ Anomali ({alerts.Count})")
                .FontSize(12).SemiBold().FontColor("#C62828");
            foreach (var a in alerts)
            {
                col.Item().PaddingTop(6).Row(r =>
                {
                    r.ConstantItem(160).Text(a.Reference).SemiBold().FontSize(10);
                    r.RelativeItem().Text(a.Reason).FontSize(10);
                });
            }
        });
    }

    private static void NokTable(IContainer c, IReadOnlyList<DailySummaryRow> rows)
    {
        var nok = rows.Where(r => r.Nok > 0).OrderByDescending(r => r.HataFreq).ToList();
        if (nok.Count == 0)
        {
            c.Background("#E8F5E9").Padding(12).Text("Bu günde NOK kaydedilen referans yok.")
                .FontSize(11).FontColor("#1B5E20").SemiBold();
            return;
        }

        c.Column(col =>
        {
            col.Item().Text("NOK Kaydedilen Referanslar").FontSize(13).SemiBold().FontColor("#C62828");
            col.Item().PaddingTop(6).Table(tbl =>
            {
                tbl.ColumnsDefinition(d =>
                {
                    d.RelativeColumn(3);
                    d.ConstantColumn(60);
                    d.ConstantColumn(60);
                    d.ConstantColumn(70);
                    d.RelativeColumn(4);
                });
                tbl.Header(h =>
                {
                    foreach (var hdr in new[] { "Referans", "Toplam", "NOK", "Hata %", "Açıklama" })
                        h.Cell().Background("#1F4E78").Padding(6)
                            .Text(hdr).FontColor(Colors.White).SemiBold().FontSize(10);
                });
                foreach (var r in nok)
                {
                    tbl.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).Text(r.ReferenceCode).FontSize(10);
                    tbl.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).Text(r.Toplam.ToString("N0")).FontSize(10);
                    tbl.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).Text(r.Nok.ToString("N0")).FontSize(10).FontColor("#C62828").SemiBold();
                    tbl.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).Text(r.HataFreq.ToString("P2")).FontSize(10);
                    tbl.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6)
                        .Text(string.IsNullOrWhiteSpace(r.DefectDescription) ? "—" : r.DefectDescription!).FontSize(10);
                }
            });
        });
    }

    // ================================================================ Commentary engine

    private static string BuildCommentary(Project project, DateOnly day,
                                          IReadOnlyList<DailySummaryRow> rows, Totals t,
                                          DateOnly? prevDay, Totals? prevTotals)
    {
        var tr   = new System.Globalization.CultureInfo("tr-TR");
        var sb   = new System.Text.StringBuilder();
        var nok  = rows.Where(r => r.Nok > 0).ToList();
        var top3 = nok.OrderByDescending(r => r.HataFreq).Take(3).ToList();

        // ----- 1. Açılış cümlesi (durum tespiti)
        sb.Append($"{day.ToString("d MMMM yyyy", tr)} tarihinde {project.Code} hattında {rows.Count:N0} farklı referansta toplam ")
          .Append($"{t.Toplam:N0} parça üretildi. ")
          .Append($"First-Time-Through (FTT) oranı %{t.Ftt * 100:F2} olarak gerçekleşti");

        if (prevTotals is not null && prevDay is not null && prevTotals.Toplam > 0)
        {
            var fttDelta = (t.Ftt - prevTotals.Ftt) * 100;
            var dir      = fttDelta >= 0 ? "iyileşme" : "gerileme";
            sb.Append($"; bir önceki üretim günü ({prevDay.Value.ToString("d MMMM", tr)}) ile karşılaştırıldığında ")
              .Append($"FTT'de {Math.Abs(fttDelta):F2} puanlık {dir} gözlendi");
        }
        sb.Append(". ");

        // ----- 2. FTT bandı değerlendirmesi
        sb.Append(t.Ftt switch
        {
            >= 0.995 => "Bu seviye, hedef bandın belirgin biçimde üzerinde olup hattın olağanüstü kararlı çalıştığını göstermektedir. ",
            >= 0.990 => "Bu sonuç, üst sınır kalite hedefinin korunduğunu ve hattın istikrarlı seyrettiğini göstermektedir. ",
            >= 0.970 => "Üretim, kabul edilebilir bant içinde kalmakla birlikte hedeflenen %99 seviyesine ulaşılamamıştır. ",
            >= 0.950 => "Sonuç, alarm bandına yaklaşmaktadır; süreç istikrarsızlığına ilişkin erken işaretler dikkatle izlenmelidir. ",
            _        => "Sonuç hedefin altında kalmıştır; ilgili istasyonlarda derhal kök neden analizi başlatılması önerilir. ",
        });

        // ----- 3. NOK detayları
        if (nok.Count == 0)
        {
            sb.Append("Gün boyunca hiçbir referansta NOK kaydedilmemiş olup üretim sıfır hata ile tamamlanmıştır.");
            return sb.ToString();
        }

        sb.Append($"Toplamda {nok.Count:N0} referansta {t.Nok:N0} adet NOK gözlendi. ");

        if (top3.Count == 1)
        {
            var w = top3[0];
            sb.Append($"En yüksek hata oranı {w.ReferenceCode} ({w.Toplam:N0} üretim / {w.Nok:N0} NOK · %{w.HataFreq * 100:F2}) referansında yaşandı. ");
        }
        else if (top3.Count >= 2)
        {
            sb.Append("En kritik referanslar sırasıyla: ");
            for (var i = 0; i < top3.Count; i++)
            {
                var w = top3[i];
                sb.Append($"{w.ReferenceCode} (%{w.HataFreq * 100:F2}, {w.Nok:N0}/{w.Toplam:N0})");
                sb.Append(i < top3.Count - 1 ? "; " : ". ");
            }
        }

        // ----- 4. Hata tipi sıklık özeti
        var defectAgg = nok
            .Where(r => !string.IsNullOrWhiteSpace(r.DefectDescription))
            .GroupBy(r => r.DefectDescription!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new { Label = g.Key, Nok = g.Sum(r => r.Nok), Refs = g.Count() })
            .OrderByDescending(x => x.Nok)
            .Take(3)
            .ToList();
        if (defectAgg.Count > 0)
        {
            var totalDefectNok = defectAgg.Sum(d => d.Nok);
            var sharePct       = (double)totalDefectNok / Math.Max(1, t.Nok) * 100;
            sb.Append($"Hata türü dağılımında öne çıkan ");
            sb.Append(defectAgg.Count == 1 ? "tip " : "tipler ");
            sb.Append(string.Join(", ", defectAgg.Select(d => $"\"{d.Label}\" ({d.Nok:N0} adet)")));
            sb.Append($" olup raporlanan NOK'ların yaklaşık %{sharePct:F0}'ini açıklamaktadır. ");
        }

        // ----- 5. Rework
        if (t.Rw > 0)
        {
            var rwShare = (double)t.Rw / t.Toplam * 100;
            sb.Append($"Ayrıca {t.Rw:N0} parça (%{rwShare:F2}) rework hattına yönlendirilmiştir. ");
        }

        // ----- 6. Aksiyon önerisi
        sb.Append(t.Ftt switch
        {
            < 0.95 => "Süreç stabilizasyonu için ilgili istasyonlarda acil 8D / 5Why analizi başlatılması, ürün hattı denetim sıklığının artırılması önerilmektedir.",
            < 0.97 => "Önümüzdeki vardiyalarda hata kök nedenlerinin sınıflandırılması ve istasyon bazlı önleyici faaliyet planlanması önerilmektedir.",
            < 0.99 => "Mevcut hata türleri için kalite plan kontrolünün gözden geçirilmesi ve trend takibinin sürdürülmesi yeterli olacaktır.",
            _      => "Mevcut performans korunmalı; iyileştirme alanları daha çok süreç sürekli iyileştirme (kaizen) kapsamında değerlendirilmelidir.",
        });

        return sb.ToString();
    }

    // ================================================================ Helpers

    private record Totals(long Toplam, long Ok, long Nok, long Rw, double Ftt);

    private static Totals ComputeTotals(IReadOnlyList<DailySummaryRow> rows)
    {
        long t = 0, ok = 0, nok = 0, rw = 0;
        foreach (var r in rows) { t += r.Toplam; ok += r.Ok; nok += r.Nok; rw += r.Rw; }
        return new Totals(t, ok, nok, rw, t == 0 ? 0 : (double)ok / t);
    }

    private static string Sanitize(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '-');
    }
}
