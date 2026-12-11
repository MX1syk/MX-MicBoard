using System.IO;
using System.Text;

namespace MicBoard.Services;

public static class Log
{
    private static readonly object Gate = new();
    private static string _path = Path.Combine(AppPaths.Logs, "micboard.log");

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null) => Write("ERROR", ex is null ? message : $"{message} :: {ex}");

    public static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(_path, line, Encoding.UTF8);
                var info = new FileInfo(_path);
                if (info.Length > 2 * 1024 * 1024)
                {
                    var backup = Path.Combine(Path.GetDirectoryName(_path)!, "micboard.old.log");
                    File.Copy(_path, backup, true);
                    File.WriteAllText(_path, string.Empty, Encoding.UTF8);
                }
            }
        }
        catch
        {
            // 日志不能影响主流程
        }
    }
}
