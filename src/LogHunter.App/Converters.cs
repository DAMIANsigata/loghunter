using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using LogHunter.Core.Models;

namespace LogHunter.App.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var flag = value is bool b && b;
        if (Invert) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Visibility v && v == Visibility.Visible ^ Invert;
}

public sealed class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class NullToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var visible = value != null;
        if (Invert) visible = !visible;
        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

public static class SeverityBrushes
{
    public static readonly SolidColorBrush Critical = Freeze(new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)));
    public static readonly SolidColorBrush High = Freeze(new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16)));
    public static readonly SolidColorBrush Medium = Freeze(new SolidColorBrush(Color.FromRgb(0xEA, 0xB3, 0x08)));
    public static readonly SolidColorBrush Low = Freeze(new SolidColorBrush(Color.FromRgb(0x3B, 0x82, 0xF6)));
    public static readonly SolidColorBrush Info = Freeze(new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)));

    private static SolidColorBrush Freeze(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }

    public static SolidColorBrush For(Severity s) => s switch
    {
        Severity.Critical => Critical,
        Severity.High => High,
        Severity.Medium => Medium,
        Severity.Low => Low,
        _ => Info
    };
}

public sealed class SeverityToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Severity s ? SeverityBrushes.For(s) : SeverityBrushes.Info;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class SeverityToLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Severity s ? s.Label() : "";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
