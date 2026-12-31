using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TimetableScheduler.Services;

public static class WindowsCrashEvents
{
    public static async Task<string> CollectAsync()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "wevtutil.exe"))
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.Unicode,
                StandardErrorEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage)
            };
            foreach (var argument in new[] { "qe", "Application",
                "/q:*[System[(EventID=1000 or EventID=1001) and TimeCreated[timediff(@SystemTime) <= 604800000]] and EventData[Data='TimetableScheduler.exe']]",
                "/rd:true", "/c:20", "/f:text", "/uni:true" })
                start.ArgumentList.Add(argument);
            using var process = Process.Start(start) ?? throw new IOException("Windows 오류 기록 도구를 시작할 수 없습니다.");
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                process.Kill();
                await process.WaitForExitAsync();
                return "Windows crash event query timed out. App logs are still included.";
            }
            return $"TIMETABLE AI Windows crash events (last 7 days, maximum 20)\nQuery exit code: {process.ExitCode}\n"
                + await output + "\n" + await error;
        }
        catch (Exception exception)
        {
            return $"Windows crash events unavailable; app logs are still included.\n{exception.Message}";
        }
    }
}
