using System.Windows;
using System.Windows.Media;

namespace MicBoard.Controls;

public sealed class LevelMeter : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(LevelMeter),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender, null, CoerceValue));

    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(LevelMeter),
        new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(59, 130, 246)), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
        nameof(Track), typeof(Brush), typeof(LevelMeter),
        new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(34, 40, 49)), FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public Brush Track
    {
        get => (Brush)GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    private static object CoerceValue(DependencyObject d, object baseValue)
        => Math.Clamp((double)baseValue, 0, 1);

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        var radius = h / 2;
        dc.DrawRoundedRectangle(Track, null, new Rect(0, 0, w, h), radius, radius);
        var value = Value;
        if (value <= 0.001) return;

        // 让低电平也可见，同时保留动态范围
        var display = Math.Pow(value, 0.65);
        var fillWidth = Math.Max(h, display * w);
        var brush = Accent;
        if (value > 0.94 && Accent is SolidColorBrush sb && sb.Color == Color.FromRgb(59, 130, 246))
            brush = new SolidColorBrush(Color.FromRgb(239, 68, 68));
        dc.DrawRoundedRectangle(brush, null, new Rect(0, 0, fillWidth, h), radius, radius);
    }
}
