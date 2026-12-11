using System.Runtime.InteropServices;
using System.Windows.Interop;
using MicBoard.Models;

namespace MicBoard.Audio;

public sealed class HotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly Dictionary<int, string> _idToAction = new();
    private readonly HashSet<string> _conflicts = new();
    private HwndSource? _source;
    private int _nextId = 0x100;

    public event Action<string>? Pressed;
    public IReadOnlyCollection<string> Conflicts => _conflicts;

    public void Apply(IReadOnlyDictionary<string, HotkeyGesture?> actions)
    {
        EnsureWindow();
        UnregisterAll();
        _conflicts.Clear();
        foreach (var (action, gesture) in actions)
        {
            if (gesture is null || gesture.IsEmpty || gesture.VirtualKey <= 0) continue;
            var id = _nextId++;
            var mods = gesture.Modifiers | HotkeyFormatter.NoRepeat;
            if (RegisterHotKey(_source!.Handle, id, mods, (uint)gesture.VirtualKey))
            {
                _idToAction[id] = action;
            }
            else
            {
                _conflicts.Add(action);
                Log.Warn($"全局快捷键注册失败: {action} => {gesture.Display}");
            }
        }
        Log.Info($"全局快捷键已注册 {_idToAction.Count} 个，失败 {_conflicts.Count} 个，窗口=0x{_source!.Handle.ToInt64():X}");
    }

    private void EnsureWindow()
    {
        if (_source is not null) return;
        var parameters = new HwndSourceParameters("MicBoardHotkeyWindow")
        {
            Width = 0,
            Height = 0,
            PositionX = 0,
            PositionY = 0,
            WindowStyle = 0,
            ExtendedWindowStyle = 0,
            ParentWindow = new IntPtr(-3) // HWND_MESSAGE
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
        Log.Info($"快捷键消息窗口已创建: 0x{_source.Handle.ToInt64():X}");
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey)
        {
            var id = wParam.ToInt32();
            if (_idToAction.TryGetValue(id, out var action))
            {
                Log.Info($"全局快捷键触发: {action} (id=0x{id:X})");
                try { Pressed?.Invoke(action); } catch (Exception ex) { Log.Error($"快捷键处理失败: {action}", ex); }
            }
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void UnregisterAll()
    {
        if (_source is null || _source.Handle == IntPtr.Zero) return;
        foreach (var id in _idToAction.Keys.ToList())
        {
            try { UnregisterHotKey(_source.Handle, id); } catch { }
        }
        _idToAction.Clear();
    }

    public void Dispose()
    {
        UnregisterAll();
        try
        {
            _source?.RemoveHook(WndProc);
            _source?.Dispose();
        }
        catch { }
        _source = null;
    }
}
