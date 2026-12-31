using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Controls;

public sealed partial class AppTitleBar : UserControl
{
    private bool _hasProjectNavigationContext;
    private bool _isBreadcrumbSuppressed;
    private double _availableWidth;
    public AppTitleBar()
    {
        InitializeComponent();
    }

    public event EventHandler? BackRequested;
    public event EventHandler? PaneToggleRequested;
    public event EventHandler? RecentActivityRequested;
    public event EventHandler? HelpRequested;

    public void UpdateNavigationContext(string projectName, string projectTerm, bool canGoBack)
    {
        BackButton.IsEnabled = canGoBack;
    }

    public void SetProjectNavigationContext(bool hasProjectNavigationContext)
    {
        _hasProjectNavigationContext = hasProjectNavigationContext;
        ApplyWidth(_availableWidth);
    }

    private void ApplyWidth(double width)
    {
        _availableWidth = width;
        var compact = width < 1120;
        TitleBreadcrumb.Visibility = compact || _isBreadcrumbSuppressed ? Visibility.Collapsed : Visibility.Visible;
        TitleWorkflowSteps.SetHostVisible(!compact);
        RecentActivityButton.Visibility = !compact && _hasProjectNavigationContext
            ? Visibility.Visible
            : Visibility.Collapsed;
        TitleBarHelpButton.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        TitleBarDragRegion.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
    }

    public void SetAvailableWidth(double width) => ApplyWidth(width);

    public void SetBreadcrumbSuppressed(bool suppressed)
    {
        _isBreadcrumbSuppressed = suppressed;
        ApplyWidth(_availableWidth);
    }

    private void BackButton_Click(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
    private void AppPaneToggleButton_Click(object sender, RoutedEventArgs e) => PaneToggleRequested?.Invoke(this, EventArgs.Empty);
    private void RecentActivityButton_Click(object sender, RoutedEventArgs e) => RecentActivityRequested?.Invoke(this, EventArgs.Empty);
    private void TitleBarHelpButton_Click(object sender, RoutedEventArgs e) => HelpRequested?.Invoke(this, EventArgs.Empty);
}
