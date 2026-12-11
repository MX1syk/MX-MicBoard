namespace MicBoard.Models;

public sealed class SoundItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "未命名音效";
    public string FilePath { get; set; } = string.Empty;
    public string? ProcessedPath { get; set; }
    public string Category { get; set; } = "整活";
    public string Color { get; set; } = "#3B82F6";
    public string Hotkey { get; set; } = string.Empty;
    public float Volume { get; set; } = 0.9f;
    public bool Loop { get; set; }
    public bool AllowOverlap { get; set; }
    public bool Favorite { get; set; }
    public double DurationSeconds { get; set; }
    public long FileSize { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.Now;

    // 非破坏性编辑参数（原始文件始终保留）
    public double TrimStartSeconds { get; set; }
    public double TrimEndSeconds { get; set; }
    public double FadeInSeconds { get; set; }
    public double FadeOutSeconds { get; set; }
    public double PitchSemitones { get; set; }
    public bool Normalize { get; set; }

    public string PlaybackPath => !string.IsNullOrWhiteSpace(ProcessedPath) && File.Exists(ProcessedPath)
        ? ProcessedPath
        : FilePath;

    public bool HasEdits => !string.IsNullOrWhiteSpace(ProcessedPath) && File.Exists(ProcessedPath);

    public string DurationDisplay => DurationSeconds >= 3600
        ? TimeSpan.FromSeconds(DurationSeconds).ToString(@"h\:mm\:ss")
        : TimeSpan.FromSeconds(DurationSeconds).ToString(@"m\:ss");
}

public sealed class BgmTrack
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "未命名音乐";
    public string FilePath { get; set; } = string.Empty;
    public double DurationSeconds { get; set; }
    public string? Category { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.Now;

    public string DurationDisplay => DurationSeconds >= 3600
        ? TimeSpan.FromSeconds(DurationSeconds).ToString(@"h\:mm\:ss")
        : TimeSpan.FromSeconds(DurationSeconds).ToString(@"m\:ss");

    public bool IsMissing => !File.Exists(FilePath);
}

public sealed class LibraryData
{
    public List<SoundItem> Sounds { get; set; } = new();
    public List<BgmTrack> BgmTracks { get; set; } = new();
    public List<string> Categories { get; set; } = new() { "整活", "游戏", "音乐", "其他" };
    public int NextHotkeyIndex { get; set; } = 1;
}
