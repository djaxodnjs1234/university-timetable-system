using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Mock;

namespace TimetableScheduler.Views;

public sealed partial class ShellPage : Page
{
    public ShellPage()
    {
        InitializeComponent();

        var mockData = MockDataStore.Instance;
        if (!mockData.IntegrityReport.IsValid)
        {
            NavigationErrorInfoBar.Title = "목업 데이터 무결성 오류";
            NavigationErrorInfoBar.Message = $"{mockData.IntegrityReport.Errors.Count}개의 데이터 오류가 있습니다.";
            NavigationErrorInfoBar.IsOpen = true;
        }

        AppRouteRegistry.Validate();
        NavigationService.Instance.Initialize(ShellContentFrame);
        ShellSidebar.NavigationRequested += ShellSidebar_NavigationRequested;
        ShellSidebar.PaneToggleRequested += ShellSidebar_PaneToggleRequested;
        ShellTitleBar.BackRequested += ShellTitleBar_BackRequested;
        ShellTitleBar.HomeRequested += ShellTitleBar_HomeRequested;
        ShellTitleBar.PaneToggleRequested += ShellTitleBar_PaneToggleRequested;
        ShellTitleBar.RecentActivityRequested += ShellTitleBar_RecentActivityRequested;
        ShellTitleBar.HelpRequested += ShellTitleBar_HelpRequested;
        NavigationService.Instance.Navigated += NavigationService_Navigated;
        NavigationService.Instance.NavigationFailed += NavigationService_NavigationFailed;

        if (ShellContentFrame.Content is null)
            NavigationService.Instance.Navigate(AppRoute.Home);
    }

    private void ShellSidebar_NavigationRequested(object? sender, string routeKey) =>
        NavigationService.Instance.Navigate(routeKey);

    private void ShellTitleBar_BackRequested(object? sender, System.EventArgs e) =>
        NavigationService.Instance.GoBack();

    private void ShellTitleBar_HomeRequested(object? sender, System.EventArgs e) =>
        NavigationService.Instance.NavigateHome();

    private void ShellTitleBar_PaneToggleRequested(object? sender, System.EventArgs e)
        => ToggleSidebarPane();

    private void ShellSidebar_PaneToggleRequested(object? sender, System.EventArgs e)
        => ToggleSidebarPane();

    private void ToggleSidebarPane()
    {
        ShellSidebar.TogglePane();
        SidebarColumn.Width = new GridLength(ShellSidebar.IsCompact ? 72 : 248);
    }

    private void ShellTitleBar_RecentActivityRequested(object? sender, System.EventArgs e) =>
        NavigationService.Instance.Navigate(AppRoute.ChangeHistory);

    private void ShellTitleBar_HelpRequested(object? sender, System.EventArgs e) =>
        NavigationService.Instance.Navigate(AppRoute.Help);

    private void NavigationService_Navigated(object? sender, NavigationChangedEventArgs e)
    {
        ShellTitleBar.UpdateNavigationContext(e.Title, e.Breadcrumb, e.CanGoBack);
        ShellSidebar.SetSelectedRoute(e.RouteKey);
        NavigationErrorInfoBar.IsOpen = false;
    }

    private void NavigationService_NavigationFailed(object? sender, string message)
    {
        NavigationErrorInfoBar.Message = message;
        NavigationErrorInfoBar.IsOpen = true;
    }

}
