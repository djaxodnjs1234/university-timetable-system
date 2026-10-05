using System.IO;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;
using WinRT.Interop;
using TimetableScheduler.Services;
using TimetableScheduler.Views;
using TimetableScheduler.Dialogs;

namespace TimetableScheduler;

public sealed partial class MainWindow : Window
{
    private readonly UISettings _uiSettings = new();

    public MainWindow()
    {
        InitializeComponent();
        Title = "TIMETABLE AI";
        ApplyWindowChrome();
        _uiSettings.ColorValuesChanged += UiSettings_ColorValuesChanged;
        Closed += (_, _) => _uiSettings.ColorValuesChanged -= UiSettings_ColorValuesChanged;
        AppAppearanceSettings.ApplyTheme(this, AppAppearanceSettings.LoadTheme());
        RootFrame.Loaded += RootFrame_Loaded;
        RootFrame.Navigate(typeof(ShellPage));
    }

    private void ApplyWindowChrome()
    {
        var windowHandle = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(windowHandle);
        var appWindow = AppWindow.GetFromWindowId(windowId);
        var isWindowsThemeDark = AppAppearanceSettings.IsWindowsThemeDark();
        var iconFile = isWindowsThemeDark ? "app-dark.ico" : "app.ico";
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", iconFile);
        appWindow.SetIcon(iconPath);

        var titleBar = appWindow.TitleBar;
        if (isWindowsThemeDark)
        {
            titleBar.BackgroundColor = Colors.Black;
            titleBar.ForegroundColor = Colors.White;
            titleBar.InactiveBackgroundColor = Colors.Black;
            titleBar.InactiveForegroundColor = Colors.White;
            titleBar.ButtonBackgroundColor = Colors.Black;
            titleBar.ButtonForegroundColor = Colors.White;
            titleBar.ButtonInactiveBackgroundColor = Colors.Black;
            titleBar.ButtonInactiveForegroundColor = Colors.White;
        }
        else
        {
            titleBar.BackgroundColor = null;
            titleBar.ForegroundColor = null;
            titleBar.InactiveBackgroundColor = null;
            titleBar.InactiveForegroundColor = null;
            titleBar.ButtonBackgroundColor = null;
            titleBar.ButtonForegroundColor = null;
            titleBar.ButtonInactiveBackgroundColor = null;
            titleBar.ButtonInactiveForegroundColor = null;
        }
    }

    private void UiSettings_ColorValuesChanged(UISettings sender, object args)
    {
        DispatcherQueue.TryEnqueue(ApplyWindowChrome);
    }

    private async void RootFrame_Loaded(object sender, RoutedEventArgs e)
    {
        RootFrame.Loaded -= RootFrame_Loaded;
        try
        {
            if (SchoolOnboardingSettings.IsCompleted)
                return;

            var dialog = new SchoolOnboardingDialog { XamlRoot = RootFrame.XamlRoot };
            await dialog.ShowAsync();
            RefreshSchoolIdentity();
        }
        catch (Exception ex)
        {
            App.ReportUnhandledException(ex, "운영 정보 입력 화면 오류");
        }
    }

    public void RefreshSchoolIdentity()
    {
        if (RootFrame.Content is ShellPage shellPage)
            shellPage.RefreshSchoolIdentity();
    }
}
