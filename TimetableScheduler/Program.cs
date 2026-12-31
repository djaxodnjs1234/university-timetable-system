using System.Threading;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using TimetableScheduler.Services;

namespace TimetableScheduler;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        AppDiagnostics.RecordEvent("앱 실행", $"Windows {Environment.OSVersion.Version}; .NET {Environment.Version}; {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception exception) AppDiagnostics.Record(exception, "프로세스 종료 오류");
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => AppDiagnostics.RecordEvent("프로세스 종료", $"ExitCode={Environment.ExitCode}");
        try
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(_ =>
            {
                try
                {
                    SynchronizationContext.SetSynchronizationContext(
                        new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
                    new App();
                }
                catch (Exception exception)
                {
                    AppDiagnostics.ReportStartupFailure(exception);
                    Environment.Exit(1);
                }
            });
            return 0;
        }
        catch (Exception exception)
        {
            AppDiagnostics.ReportStartupFailure(exception);
            return 1;
        }
    }
}
