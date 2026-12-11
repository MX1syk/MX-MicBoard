using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MicBoard.Models;

namespace MicBoard.Services;

public sealed class LibraryService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _gate = new();

    public LibraryData Load()
    {
        AppPaths.EnsureCreated();
        if (!File.Exists(AppPaths.LibraryFile)) return new LibraryData();
        try
        {
            var json = File.ReadAllText(AppPaths.LibraryFile, Encoding.UTF8);
            var library = JsonSerializer.Deserialize<LibraryData>(json, Options) ?? new LibraryData();
            library.Sounds ??= new List<SoundItem>();
            library.BgmTracks ??= new List<BgmTrack>();
            library.Categories ??= new List<string>();
            if (library.Categories.Count == 0) library.Categories.Add("整活");
            return library;
        }
        catch (Exception ex)
        {
            Log.Error("读取媒体库失败", ex);
            try { File.Copy(AppPaths.LibraryFile, AppPaths.LibraryFile + $".corrupt-{DateTime.Now:yyyyMMddHHmmss}", true); } catch { }
            return new LibraryData();
        }
    }

    public void Save(LibraryData library)
    {
        lock (_gate)
        {
            try
            {
                AppPaths.EnsureCreated();
                var json = JsonSerializer.Serialize(library, Options);
                var tmp = AppPaths.LibraryFile + ".tmp";
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                File.Move(tmp, AppPaths.LibraryFile, true);
            }
            catch (Exception ex)
            {
                Log.Error("保存媒体库失败", ex);
            }
        }
    }

    public SoundItem ImportSound(string sourcePath, string category = "整活", bool copy = true)
    {
        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        var id = Guid.NewGuid().ToString("N");
        var destination = sourcePath;
        if (copy)
        {
            AppPaths.EnsureCreated();
            var safeName = SafeName(Path.GetFileNameWithoutExtension(sourcePath));
            destination = Path.Combine(AppPaths.Sounds, $"{id}_{safeName}{ext}");
            File.Copy(sourcePath, destination, true);
        }

        var duration = AudioProbe.GetDurationSeconds(sourcePath);
        return new SoundItem
        {
            Id = id,
            Name = Path.GetFileNameWithoutExtension(sourcePath).Trim(),
            FilePath = destination,
            Category = string.IsNullOrWhiteSpace(category) ? "整活" : category,
            DurationSeconds = duration,
            FileSize = new FileInfo(destination).Length,
            Color = PickColor(id)
        };
    }

    public BgmTrack ImportBgm(string sourcePath)
    {
        var duration = AudioProbe.GetDurationSeconds(sourcePath);
        return new BgmTrack
        {
            Title = Path.GetFileNameWithoutExtension(sourcePath).Trim(),
            FilePath = sourcePath,
            DurationSeconds = duration
        };
    }

    public static string SafeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (var c in name)
            sb.Append(invalid.Contains(c) ? '_' : c);
        var result = sb.ToString().Trim();
        return string.IsNullOrWhiteSpace(result) ? "audio" : result;
    }

    private static readonly string[] Palette =
    {
        "#3B82F6", "#22C55E", "#EF4444", "#60A5FA", "#4ADE80", "#F87171"
    };

    private static string PickColor(string seed)
    {
        var hash = 0;
        foreach (var c in seed) hash = (hash * 31 + c) & 0x7FFFFFFF;
        return Palette[hash % Palette.Length];
    }
}
