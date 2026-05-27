namespace QualiTrack.Domain.Enums;

/// <summary>
/// Three production shifts.  Storage uses the numeric value (1/2/3) so the
/// database schema stays stable, but the canonical label everywhere in the
/// UI is "A / B / C".
/// </summary>
public enum Shift : byte
{
    A = 1,  // 00:00 – 08:00
    B = 2,  // 08:00 – 16:00
    C = 3,  // 16:00 – 24:00
}
