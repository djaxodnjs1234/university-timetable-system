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
