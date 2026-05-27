using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace QualiTrack.Desktop.Converters;

public sealed class BoolToOnlineBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush Online  = new(Color.FromRgb(0x4C, 0xAF, 0x50)); // green
    private static readonly SolidColorBrush Offline = new(Color.FromRgb(0xFF, 0x98, 0x00)); // orange

    static BoolToOnlineBrushConverter()
    {
        Online.Freeze();
        Offline.Freeze();
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b && b ? Online : Offline;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
