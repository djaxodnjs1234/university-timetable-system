using System.Reflection;
using System.Runtime.InteropServices;

namespace TimetableScheduler.Services;

public static class AppDiagnostics
{
    public static string Version => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.2.5";
    public static string DirectoryPath => AppDiagnosticLog.DefaultDirectoryPath;

    private static readonly AppDiagnosticLog Log = new(DirectoryPath, Version);

    public static void Record(Exception exception, string context) => Log.Write(context, exception: exception);

    public static void RecordEvent(string context, string? details = null) => Log.Write(context, details);

    public static async Task SaveBundleAsync(string destination)
    {
        RecordEvent("진단 기록 저장");
        var crashEvents = await WindowsCrashEvents.CollectAsync();
        await Task.Run(() => Log.CreateBundle(destination, crashEvents));
    }

    internal static void ReportStartupFailure(Exception exception)
    {
        Record(exception, "앱 초기화 실패");
        try
        {
            MessageBox(0,
                $"TIMETABLE AI {Version}을 시작할 수 없습니다.\n"
                + $"오류: {exception.Message}\n오류 코드: 0x{exception.HResult:X8}\n\n"
                + $"오류 기록: {DirectoryPath}\n"
                + "설치 폴더의 '실행점검.cmd'를 실행한 뒤 기록을 담당 개발자에게 전달해 주세요.",
                "TIMETABLE AI · 실행 오류", 0x10);
        }
        catch { /* Keep the original startup failure if native error display is unavailable. */ }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(nint window, string text, string caption, uint type);
}
