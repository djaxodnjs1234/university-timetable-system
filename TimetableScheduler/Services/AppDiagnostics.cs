using System.IO;

namespace TimetableScheduler.Services;

public static class AppDiagnostics
{
    public static string Version => typeof(App).Assembly.GetName().Version?.ToString(3) ?? "1.2.0";
    public static string DirectoryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TimetableScheduler", "logs");

    public static void Record(Exception exception, string context)
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            File.AppendAllText(Path.Combine(DirectoryPath, $"errors-{DateTime.Now:yyyyMMdd}.log"),
                $"{DateTimeOffset.Now:O} | TIMETABLE AI {Version} | {context}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { /* Error recording must not prevent recovery or closing the app. */ }
    }
}
