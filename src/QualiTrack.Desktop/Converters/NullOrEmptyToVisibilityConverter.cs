using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace QualiTrack.Desktop.Converters;

/// <summary>Visible when string is non-null and non-empty; Collapsed otherwise.</summary>
public sealed class NullOrEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
