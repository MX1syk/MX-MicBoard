using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MicBoard.Models;

public sealed class AppConfig
{
    public int Version { get; set; } = 2;
    public bool FirstRun { get; set; } = true;

    public string? MicDeviceId { get; set; }
    public string? OutputDeviceId { get; set; }

    public float MasterVolume { get; set; } = 0.9f;
    public float MicGain { get; set; } = 1.0f;
    public float SoundVolume { get; set; } = 0.9f;
    public float BgmVolume { get; set; } = 0.65f;
    public bool MicMuted { get; set; }

    public bool DuckingEnabled { get; set; } = true;
    public float DuckingLevel { get; set; } = 0.35f;
    public int OutputLatencyMs { get; set; } = 30;

    public string SystemCaptureMode { get; set; } = "off"; // off | process | device
    public string? SystemCaptureDeviceId { get; set; }
    public string? SystemCaptureProcessName { get; set; }
    public float SystemVolume { get; set; } = 0.8f;

    public bool MinimizeToTray { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool ShowWizardOnStart { get; set; } = false;
    public bool MiniBarVisible { get; set; }
    public double MiniBarLeft { get; set; } = 70;
    public double MiniBarTop { get; set; } = 70;

    public string? MonitorDeviceId { get; set; }
    public bool MonitorEnabled { get; set; } = true;
    public float MonitorVolume { get; set; } = 0.9f;

    public Dictionary<string, string> GlobalHotkeys { get; set; } = new()
    {
        ["bgm.toggle"] = "Ctrl+Alt+P",
        ["bgm.next"] = "Ctrl+Alt+Right",
        ["bgm.prev"] = "Ctrl+Alt+Left",
        ["mic.mute"] = "Ctrl+Alt+M",
        ["sounds.stop"] = "Ctrl+Alt+S",
        ["sounds.pause"] = "Ctrl+Alt+Z",
        ["system.toggle"] = "Ctrl+Alt+U",
        ["mini.toggle"] = "Ctrl+Alt+B",
        ["window.show"] = "Ctrl+Alt+O"
    };

    [JsonIgnore]
    public bool IsCableConfigured => !string.IsNullOrWhiteSpace(OutputDeviceId);
}
