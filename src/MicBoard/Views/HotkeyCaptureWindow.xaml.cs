using System.Windows;
using System.Windows.Input;
using MicBoard.Models;

namespace MicBoard.Views;

public partial class HotkeyCaptureWindow : Window
{
    private HotkeyGesture? _gesture;

    public HotkeyCaptureWindow(HotkeyGesture? current = null)
    {
        InitializeComponent();
        _gesture = current;
        if (current is not null && !current.IsEmpty)
        {
            GestureText.Text = current.Display;
            SaveButton.IsEnabled = true;
        }
        PreviewKeyDown += OnPreviewKeyDown;
        Loaded += (_, _) => Focus();
    }

    public HotkeyGesture? Gesture => _gesture;

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            UpdatePreview(key);
            e.Handled = true;
            return;
        }

        if (key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
            return;
        }

        var modifiers = Keyboard.Modifiers;
        var vkInt = (int)key;
        var isFunctionKey = vkInt >= (int)Key.F1 && vkInt <= (int)Key.F24;
        if (modifiers == ModifierKeys.None && !isFunctionKey)
        {
            HintText.Text = "请至少加一个 Ctrl / Alt / Shift，免得和游戏按键冲突";
            HintText.Foreground = (System.Windows.Media.Brush)FindResource("RedBrightBrush");
            GestureText.Text = HotkeyFormatter.KeyName(KeyInterop.VirtualKeyFromKey(key));
            e.Handled = true;
            return;
        }

        var vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk <= 0)
        {
            e.Handled = true;
            return;
        }

        uint mods = 0;
        if (modifiers.HasFlag(ModifierKeys.Control)) mods |= HotkeyFormatter.Control;
        if (modifiers.HasFlag(ModifierKeys.Alt)) mods |= HotkeyFormatter.Alt;
        if (modifiers.HasFlag(ModifierKeys.Shift)) mods |= HotkeyFormatter.Shift;
        if (modifiers.HasFlag(ModifierKeys.Windows)) mods |= HotkeyFormatter.Win;

        _gesture = new HotkeyGesture(mods, vk);
        GestureText.Text = _gesture.Display;
        HintText.Text = "按“使用这个快捷键”确认，或继续按其他组合";
        HintText.Foreground = (System.Windows.Media.Brush)FindResource("TextMutedBrush");
        SaveButton.IsEnabled = true;
        e.Handled = true;
    }

    private void UpdatePreview(Key key)
    {
        var mods = Keyboard.Modifiers;
        var parts = new List<string>();
        if (mods.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (mods.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (mods.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (mods.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(key switch
        {
            Key.LeftCtrl or Key.RightCtrl => "Ctrl",
            Key.LeftAlt or Key.RightAlt => "Alt",
            Key.LeftShift or Key.RightShift => "Shift",
            _ => "Win"
        });
        GestureText.Text = string.Join("+", parts) + " + …";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_gesture is null || _gesture.IsEmpty) return;
        DialogResult = true;
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        _gesture = null;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
