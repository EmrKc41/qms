using ClosedXML.Excel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QualiTrack.Application.Abstractions;
using QualiTrack.Application.DTOs;
using QualiTrack.Infrastructure.Configuration;

namespace QualiTrack.Infrastructure.Reporting;

/// <summary>
/// Builds the daily three-sheet Excel workbook:
///   1) "Veri"               — data table styled like the user's template.
///   2) "Grafik"              — native Excel clustered-column + FTT line chart.
///   3) "Hata Fotoğrafları"   — empty placeholders for NOK > 0 references;
///                              the user pastes WhatsApp photos manually.
/// File lands on the Desktop output folder.
/// </summary>
public sealed class DailyExcelReportBuilder : IReportService
{
    private readonly IProductionRepository _entries;
    private readonly ICatalogRepository    _catalog;
    private readonly ReportsOptions        _opt;
    private readonly DailyPdfReportBuilder _pdf;
    private readonly ILogger<DailyExcelReportBuilder> _log;

    public DailyExcelReportBuilder(
        IProductionRepository entries,
        ICatalogRepository    catalog,
        IOptions<ReportsOptions> opt,
        DailyPdfReportBuilder pdf,
        ILogger<DailyExcelReportBuilder> log)
    {
        _entries = entries; _catalog = catalog; _opt = opt.Value; _pdf = pdf; _log = log;
    }

    public async Task<string> BuildDailyExcelAsync(DateOnly day, Guid projectId, CancellationToken ct = default)
    {
        var projects = await _catalog.GetProjectsAsync(ct);
        var project  = projects.FirstOrDefault(p => p.Id == projectId)
                      ?? throw new InvalidOperationException($"Project {projectId} not found.");

        var rows = await _entries.GetDailySummaryAsync(day, projectId, ct);
        if (rows.Count == 0)
            throw new InvalidOperationException(
                $"{day:dd.MM.yyyy} tarihinde {project.Code} için veri bulunamadı.");

        using var wb = new XLWorkbook();
        BuildDataSheet (wb.AddWorksheet("Veri"),                rows);
        BuildChartSheet(wb.AddWorksheet("Grafik"),              rows, project.Code, day);
        BuildPhotoSheet(wb.AddWorksheet("Hata Fotoğrafları"),   rows);

        var outDir = Path.GetFullPath(_opt.ExpandedOutputFolder);
        Directory.CreateDirectory(outDir);
        var fileName = $"{day:yyyy-MM-dd}_{Sanitize(project.Code)}.xlsx";
        var path     = Path.Combine(outDir, fileName);
        wb.SaveAs(path);

        _log.LogInformation("Excel saved → {Path}", path);
        return path;
    }

    public Task<string> BuildDailyPdfAsync(DateOnly day, Guid projectId, CancellationToken ct = default)
        => _pdf.BuildAsync(day, projectId, ct);

    // ------------------------------------------------------------------ Sheet 1

    private static void BuildDataSheet(IXLWorksheet ws, IReadOnlyList<DailySummaryRow> rows)
    {
        // Factory branding (top-right) — silent skip if logo missing.
        var logoPath = BrandAssets.FactoryLogoPath;
        if (logoPath is not null)
        {
            try
            {
                using var ls = File.OpenRead(logoPath);
                ws.AddPicture(ls)
                    .MoveTo(ws.Cell(1, 9))
                    .WithSize(110, 40);
            }
            catch { /* ignore branding failures */ }
        }

        string[] headers = { "REFERANS", "TOPLAM", "OK", "NOK", "RW", "FTT", "HATA FREKANSI" };
        for (var i = 0; i < headers.Length; i++)
        {
            var c = ws.Cell(1, i + 1);
            c.Value = headers[i];
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F4E78");
            c.Style.Font.FontColor       = XLColor.White;
            c.Style.Font.Bold            = true;
            c.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            c.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        long totT = 0, totOk = 0, totNok = 0, totRw = 0;
        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            var x   = r + 2;
            ws.Cell(x, 1).Value = row.ReferenceCode;
            ws.Cell(x, 2).Value = row.Toplam;
            ws.Cell(x, 3).Value = row.Ok;
            ws.Cell(x, 4).Value = row.Nok;
            ws.Cell(x, 5).Value = row.Rw;
            ws.Cell(x, 6).Value = row.Ftt;        ws.Cell(x, 6).Style.NumberFormat.Format = "0.0%";
            ws.Cell(x, 7).Value = row.HataFreq;   ws.Cell(x, 7).Style.NumberFormat.Format = "0.00%";

            if (row.Nok > 0)
                ws.Range(x, 1, x, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("#FCE4E4");

            ws.Range(x, 1, x, 7).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            ws.Range(x, 1, x, 7).Style.Border.InsideBorder  = XLBorderStyleValues.Hair;

            totT += row.Toplam; totOk += row.Ok; totNok += row.Nok; totRw += row.Rw;
        }

        // Total row
        var tr = rows.Count + 3;
        ws.Cell(tr, 1).Value = "TOPLAM";
        ws.Cell(tr, 2).Value = totT;
        ws.Cell(tr, 3).Value = totOk;
        ws.Cell(tr, 4).Value = totNok;
        ws.Cell(tr, 5).Value = totRw;
        ws.Range(tr, 1, tr, 5).Style.Font.Bold = true;
        ws.Range(tr, 1, tr, 5).Style.Border.OutsideBorder = XLBorderStyleValues.Medium;

        ws.Columns().AdjustToContents();
        ws.SheetView.FreezeRows(1);
    }

    // ------------------------------------------------------------------ Sheet 2

    private static void BuildChartSheet(IXLWorksheet ws, IReadOnlyList<DailySummaryRow> rows,
                                        string projectCode, DateOnly day)
    {
        // Title
        var title = $"{day:dd.MM.yyyy} {projectCode} DATA";
        ws.Cell(1, 1).Value = title;
        ws.Cell(1, 1).Style.Font.Bold     = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Range(1, 1, 1, 8).Merge().Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        // Render chart to PNG and embed it.
        var png = ChartImageBuilder.RenderDailyChart(rows, title);
        using var ms = new MemoryStream(png);
        var picture = ws.AddPicture(ms)
            .MoveTo(ws.Cell(3, 1))
            .WithSize(1100, 470);
        // No instruction text — image speaks for itself.
        ws.Column(1).Width = 18;
    }

    // ------------------------------------------------------------------ Sheet 3

    private static void BuildPhotoSheet(IXLWorksheet ws, IReadOnlyList<DailySummaryRow> rows)
    {
        var nok = rows.Where(r => r.Nok > 0).ToList();
        ws.Cell(1, 1).Value = "Hata Fotoğrafları — fotoğrafları aşağıdaki kutulara yapıştırın.";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 12;
        ws.Range(1, 1, 1, 4).Merge();

        if (nok.Count == 0)
        {
            ws.Cell(3, 1).Value = "Bu raporda NOK > 0 referans yok.";
            return;
        }

        const int cols = 4;
        const int rowHeightPx = 220;
        const int colWidthCh  = 32;

        for (var c = 1; c <= cols; c++) ws.Column(c).Width = colWidthCh;

        for (var i = 0; i < nok.Count; i++)
        {
            var n      = nok[i];
            var gridR  = i / cols;
            var gridC  = i % cols + 1;
            var topR   = 3 + gridR * 3;          // photo cell row
            var capR   = topR + 1;               // caption row

            ws.Row(topR).Height = rowHeightPx;
            var box = ws.Cell(topR, gridC);
            box.Style.Border.OutsideBorder      = XLBorderStyleValues.Medium;
            box.Style.Border.OutsideBorderColor = XLColor.Gray;
            box.Style.Fill.BackgroundColor      = XLColor.FromHtml("#FAFAFA");
            box.Value                           = "[ fotoğraf yapıştırın ]";
            box.Style.Alignment.Horizontal      = XLAlignmentHorizontalValues.Center;
            box.Style.Alignment.Vertical        = XLAlignmentVerticalValues.Center;
            box.Style.Font.FontColor            = XLColor.Gray;

            var cap = ws.Cell(capR, gridC);
            var description = string.IsNullOrWhiteSpace(n.DefectDescription)
                ? "açıklama yok"
                : n.DefectDescription;
            cap.Value           = $"{n.ReferenceCode}, {description}";
            cap.Style.Font.Bold = true;
            cap.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cap.Style.Alignment.WrapText   = true;
        }
    }

    private static string Sanitize(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '-');
    }
}
