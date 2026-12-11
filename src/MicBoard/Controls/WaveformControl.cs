using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace MicBoard.Controls;

public sealed class WaveformControl : FrameworkElement
{
    public static readonly DependencyProperty PeaksProperty = DependencyProperty.Register(
        nameof(Peaks), typeof(float[]), typeof(WaveformControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StartFractionProperty = DependencyProperty.Register(
        nameof(StartFraction), typeof(double), typeof(WaveformControl),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectionChanged, CoerceStart));

    public static readonly DependencyProperty EndFractionProperty = DependencyProperty.Register(
        nameof(EndFraction), typeof(double), typeof(WaveformControl),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectionChanged, CoerceEnd));

    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(WaveformControl),
        new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(59, 130, 246)), FrameworkPropertyMetadataOptions.AffectsRender));

    private enum DragTarget { None, Start, End }
    private DragTarget _drag;

    public float[]? Peaks
    {
        get => (float[]?)GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    public double StartFraction
    {
        get => (double)GetValue(StartFractionProperty);
        set => SetValue(StartFractionProperty, value);
    }

    public double EndFraction
    {
        get => (double)GetValue(EndFractionProperty);
        set => SetValue(EndFractionProperty, value);
    }

    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public event EventHandler? SelectionChanged;

    public WaveformControl()
    {
        Cursor = Cursors.Arrow;
        ClipToBounds = true;
    }

    private static object CoerceStart(DependencyObject d, object baseValue)
        => Math.Clamp((double)baseValue, 0, 0.999);

    private static object CoerceEnd(DependencyObject d, object baseValue)
        => Math.Clamp((double)baseValue, 0.001, 1);

    private static void OnSelectionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((WaveformControl)d).SelectionChanged?.Invoke(d, EventArgs.Empty);

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 1 || h <= 1) return;

        var bg = new SolidColorBrush(Color.FromRgb(11, 13, 17));
        dc.DrawRoundedRectangle(bg, new Pen(new SolidColorBrush(Color.FromRgb(34, 41, 50)), 1), new Rect(0, 0, w, h), 10, 10);

        var center = h / 2;
        var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(60, 154, 164, 178)), 1);
        for (var i = 1; i < 8; i++)
        {
            var x = w * i / 8;
            dc.DrawLine(gridPen, new Point(x, 12), new Point(x, h - 12));
        }
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(80, 154, 164, 178)), 1), new Point(0, center), new Point(w, center));

        var peaks = Peaks;
        if (peaks is not null && peaks.Length > 0)
        {
            var startX = StartFraction * w;
            var endX = EndFraction * w;
            var selectionRect = new Rect(startX, 0, Math.Max(1, endX - startX), h);
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(24, 59, 130, 246)), null, selectionRect);

            var barWidth = Math.Max(1.0, w / peaks.Length);
            var normalBrush = new SolidColorBrush(Color.FromArgb(120, 154, 164, 178));
            var accentBrush = Accent;
            for (var i = 0; i < peaks.Length; i++)
            {
                var x = i * barWidth;
                var value = Math.Clamp(peaks[i], 0, 1);
                var barHeight = Math.Max(2, value * (h - 30));
                var isSelected = x >= startX && x <= endX;
                var brush = isSelected ? accentBrush : normalBrush;
                dc.DrawRoundedRectangle(brush, null, new Rect(x, center - barHeight / 2, Math.Max(1, barWidth - 1), barHeight), 1, 1);
            }

            var handlePen = new Pen(accentBrush, 2);
            dc.DrawLine(handlePen, new Point(startX, 8), new Point(startX, h - 8));
            dc.DrawLine(handlePen, new Point(endX, 8), new Point(endX, h - 8));
            dc.DrawEllipse(accentBrush, null, new Point(startX, 12), 5, 5);
            dc.DrawEllipse(accentBrush, null, new Point(endX, 12), 5, 5);
            dc.DrawEllipse(accentBrush, null, new Point(startX, h - 12), 5, 5);
            dc.DrawEllipse(accentBrush, null, new Point(endX, h - 12), 5, 5);
        }
        else
        {
            var text = new FormattedText("正在加载波形…", System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, new Typeface("Microsoft YaHei UI"), 12,
                new SolidColorBrush(Color.FromRgb(104, 113, 128)), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(text, new Point((w - text.Width) / 2, (h - text.Height) / 2));
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (Peaks is null) return;
        var x = e.GetPosition(this).X;
        var startX = StartFraction * ActualWidth;
        var endX = EndFraction * ActualWidth;
        if (Math.Abs(x - startX) <= Math.Abs(x - endX))
            _drag = DragTarget.Start;
        else
            _drag = DragTarget.End;
        CaptureMouse();
        UpdateSelection(x);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag == DragTarget.None) return;
        UpdateSelection(e.GetPosition(this).X);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _drag = DragTarget.None;
        ReleaseMouseCapture();
    }

    private void UpdateSelection(double x)
    {
        var w = ActualWidth;
        if (w <= 0) return;
        var fraction = Math.Clamp(x / w, 0, 1);
        const double minGap = 0.001;
        if (_drag == DragTarget.Start)
            StartFraction = Math.Min(fraction, EndFraction - minGap);
        else if (_drag == DragTarget.End)
            EndFraction = Math.Max(fraction, StartFraction + minGap);
    }
}
