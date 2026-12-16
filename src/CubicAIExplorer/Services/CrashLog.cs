using System.IO;
using System.Text;

namespace CubicAIExplorer.Services;

/// <summary>
/// Appends unhandled exceptions to %LOCALAPPDATA%\CubicAIExplorer\crash.log so a crash
/// leaves something to diagnose. Writing must never throw: it runs inside the
/// last-chance exception handlers.
/// </summary>
public static class CrashLog
{
    private static readonly object WriteLock = new();

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CubicAIExplorer",
        "crash.log");

    /// <summary>Appends one entry. Returns false when the log could not be written.</summary>
    public static bool Write(string source, Exception? exception, string? logPath = null)
    {
        try
        {
            var path = logPath ?? DefaultPath;
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            lock (WriteLock)
            {
                File.AppendAllText(path, Format(source, exception), Encoding.UTF8);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string Format(string source, Exception? exception)
    {
        var text = new StringBuilder();
        text.AppendLine(new string('=', 72));
        text.AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {source}");
        text.AppendLine($"Version {typeof(CrashLog).Assembly.GetName().Version}, {Environment.OSVersion}, " +
                        $"{(Environment.Is64BitProcess ? "x64" : "x86")}, thread {Environment.CurrentManagedThreadId}");

        if (exception == null)
        {
            text.AppendLine("(no exception object)");
            return text.ToString();
        }

        // ToString() carries the inner exceptions and every stack trace.
        text.AppendLine(exception.ToString());
        return text.ToString();
    }
}
