using System.IO;

namespace MicBoard.Services;

public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MicBoard");

    public static string Sounds { get; } = Path.Combine(Root, "sounds");
    public static string Cache { get; } = Path.Combine(Root, "cache");
    public static string Packs { get; } = Path.Combine(Root, "packs");
    public static string Logs { get; } = Path.Combine(Root, "logs");
    public static string ConfigFile { get; } = Path.Combine(Root, "config.json");
    public static string LibraryFile { get; } = Path.Combine(Root, "library.json");
    public static string HotkeysFile { get; } = Path.Combine(Root, "hotkeys.json");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(Sounds);
        Directory.CreateDirectory(Cache);
        Directory.CreateDirectory(Packs);
        Directory.CreateDirectory(Logs);
    }
}
