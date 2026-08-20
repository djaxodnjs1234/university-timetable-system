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
    public event EventHandler? PaneToggleRequested;
    public event EventHandler? RecentActivityRequested;
    public event EventHandler? HelpRequested;

    public void UpdateNavigationContext(string pageTitle, string breadcrumb, bool canGoBack)
    {
        CurrentPageTitleText.Text = pageTitle;
        CurrentProjectBreadcrumbText.Text = breadcrumb;
        BackButton.IsEnabled = canGoBack;
    }

    private void ApplyWidth(double width)
    {
        var compact = width < 1120;
        var expanded = width >= 1350;
        TitleContext.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        RecentActivityButton.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        TitleBarHelpButton.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        TitleBarDragRegion.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
    }

    public void SetAvailableWidth(double width) => ApplyWidth(width);

    private void BackButton_Click(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
    private void AppPaneToggleButton_Click(object sender, RoutedEventArgs e) => PaneToggleRequested?.Invoke(this, EventArgs.Empty);
    private void RecentActivityButton_Click(object sender, RoutedEventArgs e) => RecentActivityRequested?.Invoke(this, EventArgs.Empty);
    private void TitleBarHelpButton_Click(object sender, RoutedEventArgs e) => HelpRequested?.Invoke(this, EventArgs.Empty);
}
