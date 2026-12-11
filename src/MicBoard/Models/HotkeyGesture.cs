namespace MicBoard.Models;

public sealed record HotkeyGesture(uint Modifiers, int VirtualKey)
{
    public bool IsEmpty => VirtualKey == 0 && Modifiers == 0;

    public static HotkeyGesture Empty { get; } = new(0, 0);

    public string Display => HotkeyFormatter.Format(this);

    public override string ToString() => Display;
}

public static class HotkeyFormatter
{
    public const uint Alt = 0x0001;
    public const uint Control = 0x0002;
    public const uint Shift = 0x0004;
    public const uint Win = 0x0008;
    public const uint NoRepeat = 0x4000;

    public static string Format(HotkeyGesture? gesture)
    {
        if (gesture is null || gesture.IsEmpty) return "未绑定";
        var parts = new List<string>();
        if ((gesture.Modifiers & Control) != 0) parts.Add("Ctrl");
        if ((gesture.Modifiers & Alt) != 0) parts.Add("Alt");
        if ((gesture.Modifiers & Shift) != 0) parts.Add("Shift");
        if ((gesture.Modifiers & Win) != 0) parts.Add("Win");
        parts.Add(KeyName(gesture.VirtualKey));
        return string.Join("+", parts);
    }

    public static string KeyName(int vk)
    {
        if (vk <= 0) return "?";
        var key = System.Windows.Input.KeyInterop.KeyFromVirtualKey(vk);
        return key switch
        {
            System.Windows.Input.Key.LeftCtrl or System.Windows.Input.Key.RightCtrl => "Ctrl",
            System.Windows.Input.Key.LeftAlt or System.Windows.Input.Key.RightAlt => "Alt",
            System.Windows.Input.Key.LeftShift or System.Windows.Input.Key.RightShift => "Shift",
            System.Windows.Input.Key.LWin or System.Windows.Input.Key.RWin => "Win",
            System.Windows.Input.Key.Return => "Enter",
            System.Windows.Input.Key.Escape => "Esc",
            System.Windows.Input.Key.Back => "Backspace",
            System.Windows.Input.Key.Space => "Space",
            System.Windows.Input.Key.Next => "PageDown",
            System.Windows.Input.Key.Prior => "PageUp",
            System.Windows.Input.Key.D0 => "0",
            System.Windows.Input.Key.D1 => "1",
            System.Windows.Input.Key.D2 => "2",
            System.Windows.Input.Key.D3 => "3",
            System.Windows.Input.Key.D4 => "4",
            System.Windows.Input.Key.D5 => "5",
            System.Windows.Input.Key.D6 => "6",
            System.Windows.Input.Key.D7 => "7",
            System.Windows.Input.Key.D8 => "8",
            System.Windows.Input.Key.D9 => "9",
            System.Windows.Input.Key.OemPlus => "+",
            System.Windows.Input.Key.OemMinus => "-",
            System.Windows.Input.Key.OemComma => ",",
            System.Windows.Input.Key.OemPeriod => ".",
            System.Windows.Input.Key.OemQuestion => "/",
            System.Windows.Input.Key.OemSemicolon => ";",
            System.Windows.Input.Key.OemQuotes => "'",
            System.Windows.Input.Key.OemOpenBrackets => "[",
            System.Windows.Input.Key.OemCloseBrackets => "]",
            System.Windows.Input.Key.OemBackslash => "\\",
            _ => key.ToString()
        };
    }

    public static string ToStorage(HotkeyGesture? gesture)
    {
        if (gesture is null || gesture.IsEmpty) return string.Empty;
        return $"{gesture.Modifiers}:{gesture.VirtualKey}";
    }

    public static HotkeyGesture? FromStorage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var parts = value.Split(':');
        if (parts.Length == 2 && uint.TryParse(parts[0], out var mods) && int.TryParse(parts[1], out var vk))
            return new HotkeyGesture(mods, vk);
        // backward compatibility: textual "Ctrl+Alt+P"
        return FromText(value);
    }

    public static HotkeyGesture? FromText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        uint mods = 0;
        int vk = 0;
        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl": case "control": mods |= Control; break;
                case "alt": mods |= Alt; break;
                case "shift": mods |= Shift; break;
                case "win": case "windows": mods |= Win; break;
                default:
                    var key = ParseKey(raw);
                    if (key is not null) vk = System.Windows.Input.KeyInterop.VirtualKeyFromKey(key.Value);
                    break;
            }
        }
        return vk == 0 ? null : new HotkeyGesture(mods, vk);
    }

    private static System.Windows.Input.Key? ParseKey(string raw)
    {
        if (raw.Length == 1)
        {
            if (char.IsDigit(raw[0]))
                return (System.Windows.Input.Key)((int)System.Windows.Input.Key.D0 + (raw[0] - '0'));
            if (char.IsLetter(raw[0]))
                return Enum.Parse<System.Windows.Input.Key>(char.ToUpperInvariant(raw[0]).ToString());
        }
        if (raw.StartsWith('F') && int.TryParse(raw[1..], out var fn) && fn is >= 1 and <= 24)
            return (System.Windows.Input.Key)((int)System.Windows.Input.Key.F1 + fn - 1);
        return raw.ToLowerInvariant() switch
        {
            "left" => System.Windows.Input.Key.Left,
            "right" => System.Windows.Input.Key.Right,
            "up" => System.Windows.Input.Key.Up,
            "down" => System.Windows.Input.Key.Down,
            "home" => System.Windows.Input.Key.Home,
            "end" => System.Windows.Input.Key.End,
            "insert" => System.Windows.Input.Key.Insert,
            "delete" => System.Windows.Input.Key.Delete,
            "space" => System.Windows.Input.Key.Space,
            "enter" => System.Windows.Input.Key.Enter,
            "pause" => System.Windows.Input.Key.Pause,
            _ => null
        };
    }
}
