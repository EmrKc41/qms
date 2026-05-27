using QualiTrack.Domain.Enums;

namespace QualiTrack.Domain;

/// <summary>
/// Single source of truth for shift time windows.  Both the auto-detection
/// (from a clock time) and the UI labels read from here.
/// </summary>
public static class ShiftSchedule
{
    public static Shift FromTime(TimeOnly t) => t.Hour switch
    {
        < 8           => Shift.A,
        >= 8 and < 16 => Shift.B,
        _             => Shift.C,
    };

    public static Shift FromDateTime(DateTime dt) => FromTime(TimeOnly.FromDateTime(dt));

    public static (TimeOnly Start, TimeOnly End) Hours(Shift s) => s switch
    {
        Shift.A => (new TimeOnly(0,  0), new TimeOnly(8,  0)),
        Shift.B => (new TimeOnly(8,  0), new TimeOnly(16, 0)),
        Shift.C => (new TimeOnly(16, 0), new TimeOnly(0,  0)),
        _       => throw new ArgumentOutOfRangeException(nameof(s)),
    };

    public static string Label(Shift s) => s switch
    {
        Shift.A => "A (00-08)",
        Shift.B => "B (08-16)",
        Shift.C => "C (16-24)",
        _       => s.ToString(),
    };
}
