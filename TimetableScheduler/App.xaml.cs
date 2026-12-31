using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
        try
        {
            AppDiagnostics.RecordEvent("데이터 준비 시작");
            Services = SchedulerAppServices.Configure();
            AppDiagnostics.RecordEvent("화면 준비 시작");
            _window = new MainWindow();
        }
        catch (Exception exception)
        {
            AppDiagnostics.Record(exception, "앱 시작 실패");
            var content = new StackPanel { Padding = new Thickness(32), Spacing = 16 };
            content.Children.Add(new TextBlock { Text = "앱을 시작할 수 없습니다.", FontSize = 24 });
            content.Children.Add(new TextBlock
            {
                Text = $"기존 데이터를 삭제하거나 덮어쓰지 말고 담당 개발자에게 오류 기록을 전달해 주세요.\n앱 버전: {AppDiagnostics.Version}\n오류 기록: {AppDiagnostics.DirectoryPath}\n{exception.Message}",
                TextWrapping = TextWrapping.Wrap
            });
            _window = new Window { Title = "TIMETABLE AI · 시작 오류", Content = content };
        }
        MainWindow = _window;
        _window.Activate();
        AppDiagnostics.RecordEvent("창 표시 완료");
    }

    public static T GetRequiredService<T>() where T : notnull =>
        Services.GetRequiredService<T>();

    public static void ReportUnhandledException(Exception exception, string context = "앱 오류")
    {
        AppDiagnostics.Record(exception, context);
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
