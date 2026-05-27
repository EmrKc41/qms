namespace QualiTrack.Application.Abstractions;

public interface IReportService
{
    /// <summary>
    /// Builds the full daily Excel workbook (Sheet 1 Veri, Sheet 2 Grafik,
    /// Sheet 3 Hata Fotoğrafları — empty placeholders).
    /// Returns the absolute path where the file was saved.
    /// </summary>
    Task<string> BuildDailyExcelAsync(DateOnly day, Guid projectId, CancellationToken ct = default);

    /// <summary>
    /// Builds the PDF executive summary, importing the chart and photo
    /// sheet from an existing xlsx via Excel COM Interop.
    /// </summary>
    Task<string> BuildDailyPdfAsync(DateOnly day, Guid projectId, CancellationToken ct = default);
}

public interface IClock
{
    DateTime UtcNow { get; }
    DateTime Now    { get; }
}

public interface ISyncService
{
    int  PendingCount { get; }
    bool IsOnline     { get; }
    Task FlushAsync(CancellationToken ct = default);
    event EventHandler? StateChanged;
}
