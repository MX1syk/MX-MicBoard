using System.Drawing;
using System.Windows;
using Forms = System.Windows.Forms;

namespace MicBoard.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _micItem;
    private readonly Forms.ToolStripMenuItem _bgmItem;
    private readonly Forms.ToolStripMenuItem _miniItem;

    public event Action? ShowRequested;
    public event Action? SettingsRequested;
    public event Action? ToggleMicRequested;
    public event Action? StopAllRequested;
    public event Action? TogglePauseRequested;
    public event Action? ToggleBgmRequested;
    public event Action? ToggleMiniRequested;
    public event Action? ExitRequested;

    public TrayService()
    {
        Icon? icon = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(Environment.ProcessPath))
                icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath);
        }
        catch { }
        icon ??= SystemIcons.Application;

        _icon = new Forms.NotifyIcon
        {
            Icon = icon,
            Visible = true,
            Text = "MicBoard · 开黑音效盒"
        };
        _icon.DoubleClick += (_, _) => Dispatch(ShowRequested);

        var menu = new Forms.ContextMenuStrip
        {
            BackColor = Color.FromArgb(24, 27, 34),
            ForeColor = Color.FromArgb(247, 249, 252),
            Renderer = new DarkRenderer(),
            ShowImageMargin = false
        };

        var show = Item(menu, "显示 MicBoard");
        show.Font = new Font(show.Font, System.Drawing.FontStyle.Bold);
        show.Click += (_, _) => Dispatch(ShowRequested);
        menu.Items.Add(new Forms.ToolStripSeparator());

        _micItem = Item(menu, "麦克风：正常");
        _micItem.Click += (_, _) => Dispatch(ToggleMicRequested);
        menu.Items.Add(_micItem);

        var stop = Item(menu, "取消全部音效");
        stop.Click += (_, _) => Dispatch(StopAllRequested);
        menu.Items.Add(stop);

        var pause = Item(menu, "暂停 / 继续音效");
        pause.Click += (_, _) => Dispatch(TogglePauseRequested);
        menu.Items.Add(pause);

        _bgmItem = Item(menu, "BGM：播放/暂停");
        _bgmItem.Click += (_, _) => Dispatch(ToggleBgmRequested);
        menu.Items.Add(_bgmItem);

        menu.Items.Add(new Forms.ToolStripSeparator());
        var settings = Item(menu, "设置");
        settings.Click += (_, _) => Dispatch(SettingsRequested);
        menu.Items.Add(settings);

        _miniItem = Item(menu, "显示迷你条");
        _miniItem.Click += (_, _) => Dispatch(ToggleMiniRequested);
        menu.Items.Add(_miniItem);

        menu.Items.Add(new Forms.ToolStripSeparator());
        var exit = Item(menu, "退出 MicBoard");
        exit.ForeColor = Color.FromArgb(248, 113, 113);
        exit.Click += (_, _) => Dispatch(ExitRequested);
        menu.Items.Add(exit);

        _icon.ContextMenuStrip = menu;
        _icon.BalloonTipTitle = "MicBoard";
        _icon.BalloonTipText = "已最小化到托盘，双击可以重新打开。";
    }

    private static Forms.ToolStripMenuItem Item(Forms.ContextMenuStrip menu, string text)
    {
        return new Forms.ToolStripMenuItem(text)
        {
            ForeColor = Color.FromArgb(247, 249, 252),
            BackColor = Color.FromArgb(24, 27, 34),
            Padding = new Forms.Padding(8, 4, 8, 4)
        };
    }

    private static void Dispatch(Action? action)
    {
        if (action is null) return;
        var app = Application.Current;
        if (app is null) { action(); return; }
        app.Dispatcher.BeginInvoke(action);
    }

    public void UpdateMicState(bool muted)
    {
        _micItem.Text = muted ? "麦克风：已静音" : "麦克风：正常";
        _micItem.ForeColor = muted ? Color.FromArgb(248, 113, 113) : Color.FromArgb(247, 249, 252);
    }

    public void UpdateBgmState(bool playing)
    {
        _bgmItem.Text = playing ? "BGM：暂停" : "BGM：播放";
    }

    public void UpdateMiniState(bool visible)
    {
        _miniItem.Text = visible ? "隐藏迷你条" : "显示迷你条";
    }

    public void ShowBalloon(string title, string text)
    {
        try
        {
            _icon.BalloonTipTitle = title;
            _icon.BalloonTipText = text;
            _icon.ShowBalloonTip(2500);
        }
        catch { }
    }

    public void Dispose()
    {
        try
        {
            _icon.Visible = false;
            _icon.Dispose();
        }
        catch { }
    }

    private sealed class DarkRenderer : Forms.ToolStripProfessionalRenderer
    {
        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            var rect = new Rectangle(System.Drawing.Point.Empty, e.Item.Size);
            var color = e.Item.Selected ? Color.FromArgb(37, 99, 235) : Color.FromArgb(24, 27, 34);
            using var brush = new SolidBrush(color);
            e.Graphics.FillRectangle(brush, rect);
        }

        protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
        {
            var rect = new Rectangle(10, e.Item.Height / 2, e.Item.Width - 20, 1);
            using var pen = new Pen(Color.FromArgb(42, 47, 56));
            e.Graphics.DrawLine(pen, rect.Left, rect.Top, rect.Right, rect.Top);
        }
    }
}
