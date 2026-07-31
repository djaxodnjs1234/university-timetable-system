using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;

namespace TimetableScheduler.Flyouts;

public sealed partial class ProfileFlyout : UserControl
{
    public ProfileFlyout()
    {
        InitializeComponent();
    }

    public event EventHandler<string>? NavigationRequested;
    public event EventHandler? LogoutRequested;

    private void AccountProfileButton_Click(object sender, RoutedEventArgs e) =>
        NavigationRequested?.Invoke(this, AppRoute.UserManagement);

    private void SemesterSettingsButton_Click(object sender, RoutedEventArgs e) =>
        NavigationRequested?.Invoke(this, AppRoute.SemesterSettings);

    private void AppSettingsButton_Click(object sender, RoutedEventArgs e) =>
        NavigationRequested?.Invoke(this, AppRoute.AppSettings);

    private void BackupRestoreButton_Click(object sender, RoutedEventArgs e) =>
        NavigationRequested?.Invoke(this, AppRoute.BackupRestore);

    private void ProfileHelpButton_Click(object sender, RoutedEventArgs e) =>
        NavigationRequested?.Invoke(this, AppRoute.Help);

    private void LogoutButton_Click(object sender, RoutedEventArgs e) =>
        LogoutRequested?.Invoke(this, EventArgs.Empty);
}
