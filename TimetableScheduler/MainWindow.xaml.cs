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
        RootFrame.Navigate(typeof(LoginPage));
    }

    private void RootFrame_Navigated(object sender, NavigationEventArgs e)
    {
        if (e.Content is LoginPage loginPage)
            loginPage.EntryRequested += LoginPage_EntryRequested;
        if (e.Content is ShellPage shellPage)
            shellPage.LogoutRequested += ShellPage_LogoutRequested;
    }

    private void LoginPage_EntryRequested(object? sender, LoginEntryRequestedEventArgs e)
    {
        if (sender is not LoginPage loginPage)
            return;

        if (CanEnter(App.GetRequiredService<SchedulerAppContext>(), loginPage, e))
            RootFrame.Navigate(typeof(ShellPage));
    }

    private void ShellPage_LogoutRequested(object? sender, System.EventArgs e)
    {
        App.GetRequiredService<SchedulerAppContext>().SignOut();
        RootFrame.Navigate(typeof(LoginPage));
    }

    private static bool CanEnter(
        SchedulerAppContext context,
        LoginPage loginPage,
        LoginEntryRequestedEventArgs e)
    {
        switch (e.Mode)
        {
            case LoginEntryMode.SignIn:
                if (context.TrySignIn(e.AccountId, e.Password, out var signInMessage))
                    return true;
                loginPage.ShowError(signInMessage);
                return false;

            case LoginEntryMode.Register:
                if (context.TryRegister(e.AccountId, e.Password, out var registerMessage))
                    return true;
                loginPage.ShowError(registerMessage);
                return false;

            case LoginEntryMode.DevelopmentSkip:
                context.SignIn(e.AccountId, true);
                return true;

            default:
                return false;
        }
    }
}
