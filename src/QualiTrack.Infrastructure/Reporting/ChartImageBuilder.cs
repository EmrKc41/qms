using QualiTrack.Application.DTOs;
using ScottPlot;

namespace QualiTrack.Infrastructure.Reporting;

/// <summary>
/// Renders the daily quality bar+line chart as a PNG byte[] using ScottPlot.
/// The output is embedded into Sheet 2 of the Excel workbook and (later)
/// the PDF executive summary if desired.
/// </summary>
internal static class ChartImageBuilder
{
    public static byte[] RenderDailyChart(
        IReadOnlyList<DailySummaryRow> rows,
        string title,
        int widthPx  = 1400,
        int heightPx = 600)
    {
        // Sort descending by Toplam so the visual matches the user's template.
        var sorted = rows.OrderByDescending(r => r.Toplam).ToList();
        var n      = sorted.Count;

        var plot = new Plot();
        plot.Title(title);

        // X positions
        var xs = Enumerable.Range(0, n).Select(i => (double)i).ToArray();

        // Bar series — Toplam, OK, NOK, RW (grouped clusters)
        var barWidth = 0.18;
        AddBars(plot, xs, sorted.Select(r => (double)r.Toplam).ToArray(), -1.5 * barWidth, barWidth, Colors.Navy,      "TOPLAM");
        AddBars(plot, xs, sorted.Select(r => (double)r.Ok    ).ToArray(), -0.5 * barWidth, barWidth, Colors.Green,     "OK");
        AddBars(plot, xs, sorted.Select(r => (double)r.Nok   ).ToArray(),  0.5 * barWidth, barWidth, Colors.Red,       "NOK");
        AddBars(plot, xs, sorted.Select(r => (double)r.Rw    ).ToArray(),  1.5 * barWidth, barWidth, Color.FromHex("#F9A825"), "RW");

        // X axis ticks = reference codes (rotated)
        var tickPositions = xs;
        var tickLabels    = sorted.Select(r => r.ReferenceCode).ToArray();
        plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(tickPositions, tickLabels);
        plot.Axes.Bottom.TickLabelStyle.Rotation = -55;
        plot.Axes.Bottom.TickLabelStyle.FontSize = 10;
        plot.Axes.Bottom.TickLabelStyle.Alignment = Alignment.UpperRight;
        plot.Axes.Bottom.MinimumSize  = 140;

        // Secondary Y axis: FTT (0..1.2)
        var fttValues = sorted.Select(r => r.Ftt).ToArray();
        var line = plot.Add.Scatter(xs, fttValues);
        line.Axes.YAxis  = plot.Axes.Right;
        line.LineWidth   = 2.5f;
        line.MarkerSize  = 7;
        line.Color       = Colors.RoyalBlue;
        line.LegendText  = "FTT";

        plot.Axes.Right.Label.Text = "FTT %";
        plot.Axes.Right.Min        = 0;
        plot.Axes.Right.Max        = 1.05;
        plot.Axes.Right.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic
        {
            LabelFormatter = v => $"{v * 100:0}%",
        };

        plot.Axes.Left.Label.Text  = "Adet";
        plot.ShowLegend(Alignment.UpperRight);

        // Render to PNG
        using var ms = new MemoryStream();
        var img = plot.GetImage(widthPx, heightPx);
        var png = img.GetImageBytes(ImageFormat.Png);
        return png;
    }

    private static void AddBars(Plot plot, double[] xs, double[] ys, double offset,
                                double width, Color color, string legend)
    {
        var bars = xs.Zip(ys, (x, y) => new Bar
        {
            Position   = x + offset,
            Value      = y,
            Size       = width,
            FillColor  = color,
            LineColor  = Colors.Transparent,
        }).ToArray();

        var bp = plot.Add.Bars(bars);
        bp.LegendText = legend;
    }
}
