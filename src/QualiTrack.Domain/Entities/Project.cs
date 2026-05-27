namespace QualiTrack.Domain.Entities;

public sealed class Project
{
    public Guid     Id        { get; init; } = Guid.NewGuid();
    public string   Code      { get; init; } = string.Empty;   // "V710 FW"
    public string   Name      { get; init; } = string.Empty;
    public bool     IsActive  { get; init; } = true;
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}
