using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MicBoard.Models;

namespace MicBoard.Services;

public sealed class SoundPackService
{
    public sealed record ImportResult(string PackName, List<SoundItem> Sounds);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    public async Task ExportAsync(IEnumerable<SoundItem> sounds, string zipPath, string packName, string? author = null)
    {
        var list = sounds.ToList();
        if (list.Count == 0) throw new InvalidOperationException("没有可导出的音效。");
        var temp = Path.Combine(Path.GetTempPath(), "MicBoardPack_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var manifest = new PackManifest
            {
                Name = packName,
                Author = author ?? Environment.UserName,
                CreatedAt = DateTime.Now,
                Sounds = new List<PackSound>()
            };
            var audioDir = Path.Combine(temp, "audio");
            Directory.CreateDirectory(audioDir);
            var index = 1;
            foreach (var sound in list)
            {
                var source = sound.PlaybackPath;
                if (!File.Exists(source)) continue;
                var ext = Path.GetExtension(source);
                var fileName = $"{index:000}_{LibraryService.SafeName(sound.Name)}{ext}";
                var dest = Path.Combine(audioDir, fileName);
                File.Copy(source, dest, true);
                manifest.Sounds.Add(new PackSound
                {
                    Name = sound.Name,
                    File = $"audio/{fileName}",
                    Category = sound.Category,
                    Color = sound.Color,
                    Volume = sound.Volume,
                    Loop = sound.Loop,
                    AllowOverlap = sound.AllowOverlap
                });
                index++;
            }

            if (manifest.Sounds.Count == 0) throw new InvalidOperationException("音效文件都不存在，无法导出。");
            var json = JsonSerializer.Serialize(manifest, JsonOptions);
            File.WriteAllText(Path.Combine(temp, "manifest.json"), json, new UTF8Encoding(false));
            if (File.Exists(zipPath)) File.Delete(zipPath);
            ZipFile.CreateFromDirectory(temp, zipPath, CompressionLevel.Optimal, false);
            await Task.CompletedTask;
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch { }
        }
    }

    public async Task<ImportResult> ImportAsync(string zipPath)
    {
        var temp = Path.Combine(Path.GetTempPath(), "MicBoardPackImport_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            ExtractSafely(zipPath, temp);
            var manifestPath = Path.Combine(temp, "manifest.json");
            if (!File.Exists(manifestPath)) throw new InvalidDataException("压缩包内缺少 manifest.json。");
            var json = File.ReadAllText(manifestPath, Encoding.UTF8);
            var manifest = JsonSerializer.Deserialize<PackManifest>(json, JsonOptions) ?? throw new InvalidDataException("manifest.json 格式错误。");
            if (manifest.Sounds is null || manifest.Sounds.Count == 0) throw new InvalidDataException("音效包是空的。");

            var library = new LibraryService();
            var imported = new List<SoundItem>();
            foreach (var entry in manifest.Sounds)
            {
                if (string.IsNullOrWhiteSpace(entry.File)) continue;
                var relative = entry.File.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                var full = Path.GetFullPath(Path.Combine(temp, relative));
                if (!full.StartsWith(Path.GetFullPath(temp) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!File.Exists(full) || !AudioProbe.IsSupported(full)) continue;
                var id = Guid.NewGuid().ToString("N");
                AppPaths.EnsureCreated();
                var dest = Path.Combine(AppPaths.Sounds, $"{id}_{LibraryService.SafeName(string.IsNullOrWhiteSpace(entry.Name) ? Path.GetFileNameWithoutExtension(full) : entry.Name)}{Path.GetExtension(full)}");
                File.Copy(full, dest, true);
                var sound = new SoundItem
                {
                    Id = id,
                    Name = string.IsNullOrWhiteSpace(entry.Name) ? Path.GetFileNameWithoutExtension(full) : entry.Name,
                    FilePath = dest,
                    Category = string.IsNullOrWhiteSpace(entry.Category) ? "整活" : entry.Category,
                    Color = string.IsNullOrWhiteSpace(entry.Color) ? "#3B82F6" : entry.Color,
                    Volume = Math.Clamp(entry.Volume, 0f, 1.5f),
                    Loop = entry.Loop,
                    AllowOverlap = entry.AllowOverlap,
                    DurationSeconds = AudioProbe.GetDurationSeconds(dest),
                    FileSize = new FileInfo(dest).Length
                };
                imported.Add(sound);
            }
            if (imported.Count == 0) throw new InvalidDataException("没有找到可导入的音频文件。");
            return new ImportResult(manifest.Name ?? "未命名音效包", imported);
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch { }
        }
    }

    private static void ExtractSafely(string zipPath, string destination)
    {
        var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            var path = Path.GetFullPath(Path.Combine(destination, entry.FullName));
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("音效包包含非法路径。");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            entry.ExtractToFile(path, true);
        }
    }

    private sealed class PackManifest
    {
        public string Format { get; set; } = "MicBoard.SoundPack";
        public int Version { get; set; } = 1;
        public string? Name { get; set; }
        public string? Author { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<PackSound>? Sounds { get; set; }
    }

    private sealed class PackSound
    {
        public string? Name { get; set; }
        public string? File { get; set; }
        public string? Category { get; set; }
        public string? Color { get; set; }
        public float Volume { get; set; } = 0.9f;
        public bool Loop { get; set; }
        public bool AllowOverlap { get; set; }
    }
}
