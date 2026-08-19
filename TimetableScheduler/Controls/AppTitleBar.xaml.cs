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
    public event EventHandler? ProjectListRequested;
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
        AppLogoButton.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        ProjectSelectorButton.MaxWidth = compact ? 190 : expanded ? 300 : 260;
        TitleContext.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        GlobalSearchBox.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        GlobalSearchBox.MaxWidth = expanded ? 360 : 260;
        GlobalSearchScopeComboBox.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        CompactSearchButton.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        RecentActivityButton.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        TitleBarHelpButton.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        TitleBarDragRegion.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
    }

    public void SetAvailableWidth(double width) => ApplyWidth(width);

    private void BackButton_Click(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
    private void AppLogoButton_Click(object sender, RoutedEventArgs e) => HomeRequested?.Invoke(this, EventArgs.Empty);
    private void ProjectSelectorButton_Click(object sender, RoutedEventArgs e) => ProjectListRequested?.Invoke(this, EventArgs.Empty);
    private void AppPaneToggleButton_Click(object sender, RoutedEventArgs e) => PaneToggleRequested?.Invoke(this, EventArgs.Empty);
    private void RecentActivityButton_Click(object sender, RoutedEventArgs e) => RecentActivityRequested?.Invoke(this, EventArgs.Empty);
    private void TitleBarHelpButton_Click(object sender, RoutedEventArgs e) => HelpRequested?.Invoke(this, EventArgs.Empty);
}
