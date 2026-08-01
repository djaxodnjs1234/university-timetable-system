using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Views;
using TimetableScheduler.Views.Pages;

namespace TimetableScheduler;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Title = "TIMETABLE AI";
        AppAppearanceSettings.ApplyTheme(this, AppAppearanceSettings.LoadTheme());
        RootFrame.Navigated += RootFrame_Navigated;
        RootFrame.Navigate(SchoolOnboardingSettings.IsCompleted
            ? typeof(ShellPage)
            : typeof(SchoolOnboardingPage));
    }

    private void RootFrame_Navigated(object sender, NavigationEventArgs e)
    {
        if (e.Content is SchoolOnboardingPage onboardingPage)
            onboardingPage.Completed += SchoolOnboardingPage_Completed;
    }

    private void SchoolOnboardingPage_Completed(object? sender, System.EventArgs e)
    {
        RootFrame.Navigate(typeof(ShellPage));
    }
}
