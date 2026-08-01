using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Controls;

public sealed partial class AppTitleBar : UserControl
{
    public AppTitleBar()
    {
        InitializeComponent();
    }

    public event EventHandler? BackRequested;
    public event EventHandler? HomeRequested;
    public event EventHandler? PaneToggleRequested;
    public event EventHandler? RecentActivityRequested;
    public event EventHandler? HelpRequested;

    public void UpdateNavigationContext(string pageTitle, string breadcrumb, bool canGoBack)
    {
        CurrentPageTitleText.Text = pageTitle;
        CurrentProjectBreadcrumbText.Text = breadcrumb;
        BackButton.IsEnabled = canGoBack;
    }

    private void BackButton_Click(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
    private void AppLogoButton_Click(object sender, RoutedEventArgs e) => HomeRequested?.Invoke(this, EventArgs.Empty);
    private void AppPaneToggleButton_Click(object sender, RoutedEventArgs e) => PaneToggleRequested?.Invoke(this, EventArgs.Empty);
    private void RecentActivityButton_Click(object sender, RoutedEventArgs e) => RecentActivityRequested?.Invoke(this, EventArgs.Empty);
    private void TitleBarHelpButton_Click(object sender, RoutedEventArgs e) => HelpRequested?.Invoke(this, EventArgs.Empty);
}
