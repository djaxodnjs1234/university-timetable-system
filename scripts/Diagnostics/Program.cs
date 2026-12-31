using System.Diagnostics;
using System.Text;
using TimetableScheduler.Services;

Console.OutputEncoding = Encoding.UTF8;
try
{
    var app = Path.Combine(AppContext.BaseDirectory, "TimetableScheduler.exe");
    var version = File.Exists(app) ? FileVersionInfo.GetVersionInfo(app).FileVersion ?? "unknown" : "unknown";
    var log = new AppDiagnosticLog(AppDiagnosticLog.DefaultDirectoryPath, version);
    var events = await WindowsCrashEvents.CollectAsync();
    if (args.Length == 1 && args[0] == "--events-only")
    {
        Directory.CreateDirectory(log.DirectoryPath);
        File.WriteAllText(Path.Combine(log.DirectoryPath, "startup-crash.txt"), events, new UTF8Encoding(false));
        return 0;
    }
    var destination = args.Length == 2 && args[0] == "--output" ? args[1]
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            $"TIMETABLE-AI-진단기록-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
    log.Write("앱 외부에서 진단 기록 저장");
    log.CreateBundle(destination, events);
    Console.WriteLine("진단 기록을 저장했습니다. 이 ZIP 파일을 담당 개발자에게 직접 전달해 주세요.");
    Console.WriteLine(destination);
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"진단 기록을 저장하지 못했습니다: {exception.Message}");
    return 1;
}
