namespace QualiTrack.Domain.Entities;

public sealed class Defect
{
    public Guid   Id         { get; init; } = Guid.NewGuid();
    public Guid   EntryId    { get; init; }
    public string DefectType { get; init; } = string.Empty;
    public int    Count      { get; init; }
}
