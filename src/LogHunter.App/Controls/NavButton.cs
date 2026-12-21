using System.Windows;
using System.Windows.Controls;

namespace LogHunter.App.Controls;

/// <summary>Sidebar navigation button with a Segoe MDL2 glyph, label and optional "Pro" badge.</summary>
public sealed class NavButton : Button
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(NavButton), new PropertyMetadata(""));
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(nameof(IsActive), typeof(bool), typeof(NavButton), new PropertyMetadata(false));
    public static readonly DependencyProperty BadgeProperty = DependencyProperty.Register(nameof(Badge), typeof(string), typeof(NavButton), new PropertyMetadata(""));
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(nameof(Key), typeof(string), typeof(NavButton), new PropertyMetadata(""));

    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public bool IsActive { get => (bool)GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }
    public string Badge { get => (string)GetValue(BadgeProperty); set => SetValue(BadgeProperty, value); }
    public string Key { get => (string)GetValue(KeyProperty); set => SetValue(KeyProperty, value); }
}
