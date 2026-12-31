using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Dialogs;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public sealed partial class AppSettingsPage : Page
{
    private readonly AppThemeOption[] _themeOptions =
    [
        new("시스템 설정 사용", AppThemePreference.System),
        new("밝은 테마", AppThemePreference.Light),
        new("어두운 테마", AppThemePreference.Dark),
    ];

    private readonly AppLanguageOption[] _languageOptions =
    [
        new("한국어", "ko-KR"),
    ];

    private bool _isRendering;

    public AppSettingsPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        ThemeComboBox.ItemsSource = _themeOptions;
        LanguageComboBox.ItemsSource = _languageOptions;
        Render();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Render();
    }

    private void Render()
    {
        _isRendering = true;
        try
        {
            var theme = AppAppearanceSettings.LoadTheme();
            ThemeComboBox.SelectedItem = _themeOptions.First(option => option.Theme == theme);
            LanguageComboBox.SelectedIndex = 0;
            ThemeStatusText.Text = ThemeDescription(theme);
            var identity = SchoolOnboardingSettings.Current;
            SchoolIdentityStatusText.Text = identity.IsCompleted
                ? string.IsNullOrWhiteSpace(identity.SchoolName)
                    ? identity.ContactPersonName
                    : $"{identity.SchoolName} · {identity.ContactPersonName}"
                : "학교와 담당자가 입력되지 않았습니다.";
            ResetSchoolIdentityButton.IsEnabled = true;
        }
        finally
        {
            _isRendering = false;
        }
    }

    private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isRendering || ThemeComboBox.SelectedItem is not AppThemeOption option)
            return;

        AppAppearanceSettings.SaveTheme(option.Theme);
        AppAppearanceSettings.ApplyTheme(App.MainWindow, option.Theme);
        ThemeStatusText.Text = ThemeDescription(option.Theme);
    }

    private async void ResetSchoolIdentityButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "운영 정보 초기화",
            Content = "학교와 담당자 정보를 초기화하시겠습니까? 프로젝트와 시간표는 유지됩니다. 다음 실행 시 다시 입력할 수 있습니다.",
            PrimaryButtonText = "초기화",
            CloseButtonText = "취소",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        SchoolOnboardingSettings.Reset();
        Render();
        if (App.MainWindow is MainWindow mainWindow)
            mainWindow.RefreshSchoolIdentity();

        var onboardingDialog = new SchoolOnboardingDialog { XamlRoot = XamlRoot };
        await onboardingDialog.ShowAsync();
        Render();
        if (App.MainWindow is MainWindow refreshedMainWindow)
            refreshedMainWindow.RefreshSchoolIdentity();
    }

    private async void OpenDiagnosticsButton_Click(object sender, RoutedEventArgs e)
    {
        System.IO.Directory.CreateDirectory(AppDiagnostics.DirectoryPath);
        await Windows.System.Launcher.LaunchFolderPathAsync(AppDiagnostics.DirectoryPath);
    }

    private async void SaveDiagnosticsButton_Click(object sender, RoutedEventArgs e)
    {
        SaveDiagnosticsButton.IsEnabled = false;
        try
        {
            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.Desktop,
                SuggestedFileName = $"TIMETABLE-AI-진단기록-{DateTime.Now:yyyyMMdd-HHmmss}"
            };
            picker.FileTypeChoices.Add("진단 기록 ZIP", new List<string> { ".zip" });
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
            var file = await picker.PickSaveFileAsync();
            if (file is null) return;
            DiagnosticsStatusText.Text = "진단 기록을 모으고 있습니다…";
            await AppDiagnostics.SaveBundleAsync(file.Path);
            DiagnosticsStatusText.Text = "진단 기록을 저장했습니다. 저장한 ZIP 파일을 담당 개발자에게 직접 전달해 주세요.";
        }
        catch (Exception exception)
        {
            AppDiagnostics.Record(exception, "진단 기록 저장 실패");
            DiagnosticsStatusText.Text = $"진단 기록을 저장하지 못했습니다. 다른 위치에 다시 저장해 주세요. {exception.Message}";
        }
        finally { SaveDiagnosticsButton.IsEnabled = true; }
    }

    private static string ThemeDescription(AppThemePreference theme) =>
        theme switch
        {
            AppThemePreference.Light => "밝은 테마를 사용합니다.",
            AppThemePreference.Dark => "어두운 테마를 사용합니다.",
            _ => "Windows 시스템 테마 설정을 따릅니다.",
        };
}

public sealed record AppThemeOption(string Display, AppThemePreference Theme);

public sealed record AppLanguageOption(string Display, string CultureName);
