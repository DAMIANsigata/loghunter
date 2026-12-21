using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace LogHunter.App.Controls;

public sealed class ChartSlice
{
    public string Label { get; set; } = "";
    public int Value { get; set; }
    public Brush Color { get; set; } = Brushes.SteelBlue;
}

/// <summary>A compact bar chart drawn directly with WPF drawing primitives.</summary>
public sealed class BarChart : FrameworkElement
{
    public static readonly DependencyProperty SlicesProperty = DependencyProperty.Register(
        nameof(Slices), typeof(IList<ChartSlice>), typeof(BarChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IList<ChartSlice>? Slices
    {
        get => (IList<ChartSlice>?)GetValue(SlicesProperty);
        set => SetValue(SlicesProperty, value);
    }

    public BarChart()
    {
        SnapsToDevicePixels = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var slices = Slices;
        var width = ActualWidth;
        var height = ActualHeight;
        if (slices == null || slices.Count == 0 || width < 40 || height < 40) return;

        var max = Math.Max(1, slices.Max(s => s.Value));
        var bottomArea = 22.0;
        var topArea = 20.0;
        var plotHeight = Math.Max(10, height - bottomArea - topArea);
        var slot = width / slices.Count;
        var barWidth = Math.Min(64, slot * 0.52);

        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        var labelTypeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        for (var i = 0; i < slices.Count; i++)
        {
            var slice = slices[i];
            var fraction = (double)slice.Value / max;
            var barHeight = Math.Max(3, plotHeight * fraction);
            var x = slot * i + (slot - barWidth) / 2;
            var y = topArea + plotHeight - barHeight;

            var geometry = new RectangleGeometry(new Rect(x, y, barWidth, barHeight), 4, 4);
            dc.DrawGeometry(slice.Color, null, geometry);

            var valueText = new FormattedText(slice.Value.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 12, Brushes.White, dpi);
            dc.DrawText(valueText, new Point(slot * i + (slot - valueText.Width) / 2, y - valueText.Height - 2));

            var labelText = new FormattedText(slice.Label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, labelTypeface, 11, new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), dpi);
            dc.DrawText(labelText, new Point(slot * i + (slot - labelText.Width) / 2, height - bottomArea + 2));
        }
    }
}
