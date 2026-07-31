using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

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
