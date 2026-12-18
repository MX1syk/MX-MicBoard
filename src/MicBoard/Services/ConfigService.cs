using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MicBoard.Models;

namespace MicBoard.Services;

public sealed class ConfigService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    public AppConfig Load()
    {
        AppPaths.EnsureCreated();
        if (!File.Exists(AppPaths.ConfigFile)) return new AppConfig();
        try
        {
            var json = File.ReadAllText(AppPaths.ConfigFile, Encoding.UTF8);
            var config = JsonSerializer.Deserialize<AppConfig>(json, Options) ?? new AppConfig();
            config.GlobalHotkeys ??= new Dictionary<string, string>();
            // 旧配置迁移：新增“暂停 / 继续音效”全局热键
            if (!config.GlobalHotkeys.TryGetValue("sounds.pause", out var pauseKey) || string.IsNullOrWhiteSpace(pauseKey))
                config.GlobalHotkeys["sounds.pause"] = "Ctrl+Alt+Z";
            else if (string.Equals(pauseKey, "Ctrl+Alt+Space", StringComparison.OrdinalIgnoreCase))
                config.GlobalHotkeys["sounds.pause"] = "Ctrl+Alt+Z"; // 旧默认值会被输入法占用
            return config;
        }
        catch (Exception ex)
        {
            Log.Error("读取配置失败，已使用默认配置", ex);
            TryBackupCorrupt(AppPaths.ConfigFile);
            return new AppConfig();
        }
    }

    public void Save(AppConfig config)
    {
        try
        {
            AppPaths.EnsureCreated();
            var json = JsonSerializer.Serialize(config, Options);
            var tmp = AppPaths.ConfigFile + ".tmp";
            File.WriteAllText(tmp, json, new UTF8Encoding(false));
            File.Move(tmp, AppPaths.ConfigFile, true);
        }
        catch (Exception ex)
        {
            Log.Error("保存配置失败", ex);
        }
    }

    private static void TryBackupCorrupt(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Copy(path, path + $".corrupt-{DateTime.Now:yyyyMMddHHmmss}", true);
        }
        catch
        {
            // ignore
        }
    }
}
