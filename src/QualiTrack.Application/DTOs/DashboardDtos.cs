namespace QualiTrack.Application.DTOs;

/// <summary>One row of the daily summary view — the Excel report's primary data source.</summary>
public sealed record DailySummaryRow(
    DateOnly Day,
    Guid     ProjectId,
    Guid     PartId,
    string   ReferenceCode,
    long     Toplam,
    long     Ok,
    long     Nok,
    long     Rw,
    double   Ftt,
    double   HataFreq,
    string?  DefectDescription);

public sealed record DateRange(DateOnly From, DateOnly To);
