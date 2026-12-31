using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace TimetableScheduler.Services;

public sealed class AppDiagnosticLog(string directoryPath, string version)
{
    internal const int MaximumLogBytes = 1024 * 1024;
    internal const int RetentionDays = 14;
    private const int MaximumBundleBytes = 32 * 1024 * 1024;
    private readonly object _gate = new();
    private readonly string _session = Guid.NewGuid().ToString("N");
    private DateOnly? _maintenanceDay;
    private static readonly Regex DailyLogName = new(
        @"^(?:app|errors)-(\d{8})(?:\.previous)?\.log$", RegexOptions.CultureInvariant);

    public string DirectoryPath { get; } = Path.GetFullPath(directoryPath);

    public static string DefaultDirectoryPath => Path.Combine(
        Environment.GetEnvironmentVariable("TIMETABLE_DATA_DIRECTORY") is { Length: > 0 } isolated
            ? isolated : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TimetableScheduler"),
        "logs");

    public bool Write(string context, string? details = null, Exception? exception = null)
    {
        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(DirectoryPath);
                var now = DateTimeOffset.Now;
                var today = DateOnly.FromDateTime(now.DateTime);
                if (_maintenanceDay != today)
                {
                    foreach (var file in Directory.EnumerateFiles(DirectoryPath))
                    {
                        var match = DailyLogName.Match(Path.GetFileName(file));
                        if (match.Success && DateOnly.TryParseExact(match.Groups[1].Value, "yyyyMMdd",
                            CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                            && day < today.AddDays(1 - RetentionDays))
                            File.Delete(file);
                    }
                    _maintenanceDay = today;
                }

                var text = $"{now:O} | v{version} | {_session} | PID {Environment.ProcessId} | {context}";
                if (!string.IsNullOrWhiteSpace(details)) text += $" | {details}";
                if (exception is not null) text += Environment.NewLine + exception;
                if (text.Length > 16000) text = text[..16000] + " [truncated]";
                text += Environment.NewLine;
                var path = Path.Combine(DirectoryPath, $"app-{now:yyyyMMdd}.log");
                if (File.Exists(path) && new FileInfo(path).Length + Encoding.UTF8.GetByteCount(text) > MaximumLogBytes)
                    File.Move(path, Path.Combine(DirectoryPath, $"app-{now:yyyyMMdd}.previous.log"), overwrite: true);
                File.AppendAllText(path, text, new UTF8Encoding(false));
            }
            return true;
        }
        catch { return false; } // Diagnostics must never prevent startup, recovery or closing.
    }

    public void CreateBundle(string destination, string windowsCrashEvents)
    {
        if (!string.Equals(Path.GetExtension(destination), ".zip", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("진단 기록은 ZIP 파일로 저장해 주세요.", nameof(destination));
        var fullDestination = Path.GetFullPath(destination);
        var temporary = fullDestination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            lock (_gate)
            {
                using (var archive = ZipFile.Open(temporary, ZipArchiveMode.Create))
                {
                    WriteText(archive, "system-info.txt",
                        $"TIMETABLE AI {version}{Environment.NewLine}"
                        + $"Collected: {DateTimeOffset.Now:O}{Environment.NewLine}"
                        + $"OS: {RuntimeInformation.OSDescription} ({Environment.OSVersion.Version}){Environment.NewLine}"
                        + $"OS architecture: {RuntimeInformation.OSArchitecture}{Environment.NewLine}"
                        + $"Process architecture: {RuntimeInformation.ProcessArchitecture}{Environment.NewLine}"
                        + $"Runtime: {RuntimeInformation.FrameworkDescription}{Environment.NewLine}"
                        + $"Session: {_session}{Environment.NewLine}");
                    WriteText(archive, "windows-crash-events.txt", windowsCrashEvents);
                    var notes = new StringBuilder("프로젝트 DB, 백업, Excel 파일은 포함하지 않습니다.\n"
                        + "앱/Windows 버전과 실행/오류 기록을 포함하며 오류 문구나 파일 경로가 있을 수 있습니다.\n"
                        + "이 파일은 자동 전송되지 않습니다. 발생한 작업 순서와 함께 담당 개발자에게 직접 전달하세요.\n\n");
                    var remaining = MaximumBundleBytes;
                    if (Directory.Exists(DirectoryPath))
                    {
                        foreach (var file in Directory.EnumerateFiles(DirectoryPath)
                            .Where(IsDiagnosticFile).OrderByDescending(File.GetLastWriteTimeUtc))
                        {
                            if (remaining <= 0) { notes.AppendLine("Older logs omitted: bundle size limit."); break; }
                            try
                            {
                                using var input = new FileStream(file, FileMode.Open, FileAccess.Read,
                                    FileShare.ReadWrite | FileShare.Delete);
                                var count = (int)Math.Min(input.Length, Math.Min(MaximumLogBytes, remaining));
                                if (input.Length > count)
                                {
                                    input.Seek(-count, SeekOrigin.End);
                                    notes.AppendLine($"Latest {count} bytes only: {Path.GetFileName(file)}");
                                }
                                using var output = archive.CreateEntry("logs/" + Path.GetFileName(file), CompressionLevel.Optimal).Open();
                                var buffer = new byte[count];
                                var read = 0;
                                while (read < count)
                                {
                                    var next = input.Read(buffer, read, count - read);
                                    if (next == 0) break;
                                    read += next;
                                }
                                output.Write(buffer, 0, read);
                                remaining -= read;
                            }
                            catch (IOException) { notes.AppendLine($"Could not read: {Path.GetFileName(file)}"); }
                            catch (UnauthorizedAccessException) { notes.AppendLine($"Could not read: {Path.GetFileName(file)}"); }
                        }
                    }
                    WriteText(archive, "먼저 읽어주세요.txt", notes.ToString());
                }
                File.Move(temporary, fullDestination, overwrite: true);
            }
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static bool IsDiagnosticFile(string path)
    {
        var name = Path.GetFileName(path);
        return DailyLogName.IsMatch(name) || name is "startup-check.txt" or "startup-host.txt" or "startup-crash.txt";
    }

    private static void WriteText(ZipArchive archive, string name, string text)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
        writer.Write(text);
    }
}
