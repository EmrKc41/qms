namespace QualiTrack.Domain.Entities;

public sealed class Part
{
    public Guid     Id            { get; init; } = Guid.NewGuid();
    public Guid     ProjectId     { get; init; }
    public string   ReferenceCode { get; init; } = string.Empty;   // "K-PZ31-V10037-AA"
    public string?  TagNo         { get; init; }
    public string?  PartNo        { get; init; }
    public string?  PartName      { get; init; }
    public bool     IsActive      { get; init; } = true;
    public DateTime CreatedAt     { get; init; } = DateTime.UtcNow;
}
