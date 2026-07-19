using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using TimetableScheduler.Services;

namespace TimetableScheduler;

public partial class App : Application
{
    private Window? _window;

    public static IServiceProvider Services { get; private set; } = null!;
    public static Window? MainWindow { get; private set; }

    public App()
    {
        InitializeComponent();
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
}
