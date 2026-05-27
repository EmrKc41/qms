using QualiTrack.Domain.Enums;

namespace QualiTrack.Domain.Entities;

/// <summary>
/// A single production line item — one part, one shift, one day.
/// </summary>
public sealed class ProductionEntry
{
    public Guid     Id                 { get; init; } = Guid.NewGuid();
    public Guid     FactoryId          { get; init; }
    public Guid     ProjectId          { get; init; }
    public Guid     PartId             { get; init; }
    public DateTime Date               { get; init; } = DateTime.UtcNow;
    public short?   WeekNo             { get; init; }
    public Shift    Shift              { get; init; }
    public int      OkCount            { get; init; }
    public int      NokCount           { get; init; }
    public int      ReworkCount        { get; init; }
    public string?  OperatorName       { get; init; }
    public string?  DefectDescription  { get; init; }
    public string?  Notes              { get; init; }
    public DateTime CreatedAt          { get; init; } = DateTime.UtcNow;

    public List<Defect> Defects { get; init; } = new();

    public int    Toplam     => OkCount + NokCount + ReworkCount;
    public double Ftt        => Toplam == 0 ? 0 : (double)OkCount  / Toplam;
    public double DefectRate => Toplam == 0 ? 0 : (double)NokCount / Toplam;

    public void Validate()
    {
        if (PartId    == Guid.Empty) throw new ArgumentException("PartId is required.");
        if (ProjectId == Guid.Empty) throw new ArgumentException("ProjectId is required.");
        if (OkCount < 0 || NokCount < 0 || ReworkCount < 0)
            throw new ArgumentException("Counts cannot be negative.");
        if (Toplam == 0)
            throw new ArgumentException("At least one count must be > 0.");
    }
}
