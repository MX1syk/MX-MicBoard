using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MicBoard.Views;

public partial class ColorPickerWindow : Window
{
    private static readonly string[] Palette =
    {
        "#3B82F6", "#60A5FA", "#0EA5E9", "#06B6D4", "#14B8A6", "#22C55E",
        "#84CC16", "#EAB308", "#F59E0B", "#F97316", "#F43F5E", "#EF4444",
        "#EC4899", "#D946EF", "#A855F7", "#8B5CF6", "#6366F1", "#64748B",
        "#94A3B8", "#E2E8F0", "#F8FAFC", "#0F172A", "#1E293B", "#111827"
    };

    private readonly List<(Border Ring, TextBlock Check, string Hex)> _swatches = new();
    private bool _loading = true;

    public ColorPickerWindow(string? currentColor)
    {
        InitializeComponent();
        BuildSwatches();
        SelectColor(Normalize(currentColor) ?? "#3B82F6", updateBox: true, updateSwatches: true);
        _loading = false;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Cancel_Click(this, new RoutedEventArgs()); };
    }

    public string SelectedColor { get; private set; } = "#3B82F6";

    private void BuildSwatches()
    {
        var style = (Style)FindResource("ColorSwatchButtonStyle");
        foreach (var hex in Palette)
        {
            var ring = new Border
            {
                Width = 40,
                Height = 40,
                CornerRadius = new CornerRadius(20),
                Background = Brush(hex),
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(2)
            };
            var check = new TextBlock
            {
                Text = "\uE73E",
                FontFamily = (FontFamily)FindResource("IconFont"),
                FontSize = 14,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            var grid = new Grid();
            grid.Children.Add(ring);
            grid.Children.Add(check);
            var button = new Button
            {
                Style = style,
                Content = grid,
                Tag = hex,
                ToolTip = hex
            };
            button.Click += (_, _) => SelectColor(hex, updateBox: true, updateSwatches: true);
            SwatchGrid.Children.Add(button);
            _swatches.Add((ring, check, hex));
        }
    }

    private void SelectColor(string hex, bool updateBox, bool updateSwatches)
    {
        _loading = true;
        try
        {
            SelectedColor = hex;
            PreviewBorder.Background = Brush(hex);
            PreviewHexText.Text = hex;
            PreviewHexText.Foreground = Contrast(hex);
            if (updateBox) HexBox.Text = hex;
            StatusText.Text = string.Empty;
            if (updateSwatches)
            {
                foreach (var (ring, check, color) in _swatches)
                {
                    var selected = string.Equals(color, hex, StringComparison.OrdinalIgnoreCase);
                    ring.BorderBrush = selected ? Brushes.White : Brushes.Transparent;
                    check.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
                    check.Foreground = Contrast(hex);
                }
            }
        }
        finally
        {
            _loading = false;
        }
    }

    private void HexBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || StatusText is null || PreviewBorder is null) return;
        var normalized = Normalize(HexBox.Text);
        if (normalized is null)
        {
            StatusText.Text = "请输入 #RRGGBB 或 #RGB";
            StatusText.Foreground = (Brush)FindResource("RedBrightBrush");
            return;
        }
        SelectedColor = normalized;
        PreviewBorder.Background = Brush(normalized);
        PreviewHexText.Text = normalized;
        PreviewHexText.Foreground = Contrast(normalized);
        StatusText.Text = string.Empty;
        foreach (var (ring, check, color) in _swatches)
        {
            var selected = string.Equals(color, normalized, StringComparison.OrdinalIgnoreCase);
            ring.BorderBrush = selected ? Brushes.White : Brushes.Transparent;
            check.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            check.Foreground = Contrast(normalized);
        }
    }

    private void Preview_Click(object sender, RoutedEventArgs e)
    {
        var normalized = Normalize(HexBox.Text);
        if (normalized is null) return;
        SelectColor(normalized, updateBox: true, updateSwatches: true);
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        var normalized = Normalize(HexBox.Text);
        if (normalized is null)
        {
            StatusText.Text = "颜色格式不正确";
            StatusText.Foreground = (Brush)FindResource("RedBrightBrush");
            return;
        }
        SelectedColor = normalized;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        try { DragMove(); } catch { }
    }

    private static string? Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var raw = text.Trim().TrimStart('#');
        if (raw.Length == 3) raw = new string(new[] { raw[0], raw[0], raw[1], raw[1], raw[2], raw[2] });
        if (raw.Length != 6 || raw.Any(c => !Uri.IsHexDigit(c))) return null;
        return "#" + raw.ToUpperInvariant();
    }

    private static SolidColorBrush Brush(string hex)
    {
        try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }
        catch { return new SolidColorBrush(Color.FromRgb(59, 130, 246)); }
    }

    private static Brush Contrast(string hex)
    {
        try
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            var lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
            return lum > 0.62 ? new SolidColorBrush(Color.FromRgb(11, 13, 17)) : Brushes.White;
        }
        catch { return Brushes.White; }
    }
}
