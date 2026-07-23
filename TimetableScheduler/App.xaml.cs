using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using TimetableScheduler.Services;

namespace TimetableScheduler;

public partial class App : Application
{
    private Window? _window;

    public static IServiceProvider Services { get; private set; } = null!;
    public static Window? MainWindow { get; private set; }
    public static event EventHandler<string>? UnhandledErrorOccurred;

    public App()
    {
        InitializeComponent();
        UnhandledException += App_UnhandledException;
        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Services = SchedulerAppServices.Configure();
        _window = new MainWindow();
        MainWindow = _window;
        _window.Activate();
    }

    public static T GetRequiredService<T>() where T : notnull =>
        Services.GetRequiredService<T>();

    public static void ReportUnhandledException(Exception exception, string context = "앱 오류")
    {
        var message = $"{context}: {exception.Message}";
        try
        {
            UnhandledErrorOccurred?.Invoke(null, message);
        }
        catch
        {
            // Last-resort guard: reporting an error must never trigger another crash.
        }
    }

    private void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        ReportUnhandledException(e.Exception, "처리되지 않은 화면 오류");
    }

    private static void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        ReportUnhandledException(e.Exception, "비동기 작업 오류");
    }
}
