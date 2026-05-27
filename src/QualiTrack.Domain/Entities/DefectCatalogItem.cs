namespace QualiTrack.Domain.Entities;

public sealed class DefectCatalogItem
{
    public Guid    Id       { get; init; } = Guid.NewGuid();
    public string  Code     { get; init; } = string.Empty;   // "PUNTA_CATLAK"
    public string  Label    { get; init; } = string.Empty;   // "Punta çatlak"
    public bool    IsActive { get; init; } = true;
}
