using System.IO;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Extensions.DependencyInjection;
using Windows.UI.ViewManagement;
using WinRT.Interop;
using TimetableScheduler.Services;
using TimetableScheduler.Views;
using TimetableScheduler.Dialogs;
using TimetableScheduler.Tutorial;

namespace TimetableScheduler;

public sealed partial class MainWindow : Window
{
    private bool _allowClose;
    private bool _closePromptOpen;
    private readonly UISettings _uiSettings = new();

    public MainWindow()
    {
        InitializeComponent();
        Title = "TIMETABLE AI";
        ApplyWindowChrome();
        // Text/icon scale is fixed from this window's monitor before any page is created.
        UiScale.Initialize(WindowNative.GetWindowHandle(this));
        // Unstyled text inherits this instead of the WinUI 14px default.
        RootFrame.FontSize = (double)Application.Current.Resources["ControlContentThemeFontSize"];
        _uiSettings.ColorValuesChanged += UiSettings_ColorValuesChanged;
        Closed += (_, _) =>
        {
            _uiSettings.ColorValuesChanged -= UiSettings_ColorValuesChanged;
            AppDiagnostics.RecordEvent("창 닫힘");
        };
        AppAppearanceSettings.ApplyTheme(this, AppAppearanceSettings.LoadTheme());
        RootFrame.Loaded += RootFrame_Loaded;
        RootFrame.Navigate(typeof(ShellPage));
        AppWindow.Closing += AppWindow_Closing;
    }

    private async void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_allowClose) return;
        var context = App.Services.GetRequiredService<SchedulerAppContext>();
        if (!context.Input.IsSolving && !context.Manual.HasUnsavedChanges) return;
        args.Cancel = true;
        if (_closePromptOpen) return;
        _closePromptOpen = true;
        try
        {
            if (context.Input.IsSolving)
            {
                await new ContentDialog
                {
                    XamlRoot = RootFrame.XamlRoot, Title = "자동 편성 중입니다",
                    Content = "계산이 끝나거나 진행 화면에서 중지한 뒤 종료해 주세요.", CloseButtonText = "계속 작업"
                }.ShowAsync();
                return;
            }
            var result = await new ContentDialog
            {
                XamlRoot = RootFrame.XamlRoot, Title = "저장하지 않은 변경사항이 있습니다",
                Content = "변경사항을 저장하고 종료할까요?",
                PrimaryButtonText = "저장하고 종료", SecondaryButtonText = "저장하지 않고 종료",
                CloseButtonText = "계속 편집", DefaultButton = ContentDialogButton.Close
            }.ShowAsync();
            if (result == ContentDialogResult.None) return;
            if (result == ContentDialogResult.Primary && !context.Manual.TrySaveTimetable()) return;
            _allowClose = true;
            Close();
        }
        catch (Exception exception) { App.ReportUnhandledException(exception, "종료 확인 오류"); }
        finally { _closePromptOpen = false; }
    }

    private void ApplyWindowChrome()
    {
        var windowHandle = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(windowHandle);
        var appWindow = AppWindow.GetFromWindowId(windowId);
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = 1200;
            presenter.PreferredMinimumHeight = 800;
        }
        if (appWindow.Size.Width < 1200 || appWindow.Size.Height < 800)
            appWindow.Resize(new Windows.Graphics.SizeInt32(Math.Max(1200, appWindow.Size.Width), Math.Max(800, appWindow.Size.Height)));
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
            if (!SchoolOnboardingSettings.IsCompleted)
            {
                var dialog = new SchoolOnboardingDialog { XamlRoot = RootFrame.XamlRoot };
                await dialog.ShowAsync();
                RefreshSchoolIdentity();
            }
        }
        catch (Exception ex)
        {
            App.ReportUnhandledException(ex, "운영 정보 입력 화면 오류");
        }

        // The guided tour starts only after the school dialog has closed, so the two never overlap.
        try
        {
            if (GuidedTour.IsDue() && RootFrame.Content is ShellPage shell)
                await shell.RunGuidedTourAsync();
        }
        catch (Exception ex)
        {
            App.ReportUnhandledException(ex, "사용법 안내 오류");
        }
    }

    public void RefreshSchoolIdentity()
    {
        if (RootFrame.Content is ShellPage shellPage)
            shellPage.RefreshSchoolIdentity();
    }
}
