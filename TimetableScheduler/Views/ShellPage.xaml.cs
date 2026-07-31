using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views;

public sealed partial class ShellPage : Page
{
    public ShellPage()
    {
        InitializeComponent();
        DataContext = App.GetRequiredService<SchedulerAppContext>();

        AppRouteRegistry.Validate();
        NavigationService.Instance.Initialize(ShellContentFrame);
        ShellSidebar.NavigationRequested += ShellSidebar_NavigationRequested;
        ShellSidebar.PaneToggleRequested += ShellSidebar_PaneToggleRequested;
        ShellTitleBar.BackRequested += ShellTitleBar_BackRequested;
        ShellTitleBar.HomeRequested += ShellTitleBar_HomeRequested;
        ShellTitleBar.PaneToggleRequested += ShellTitleBar_PaneToggleRequested;
        ShellTitleBar.RecentActivityRequested += ShellTitleBar_RecentActivityRequested;
        ShellTitleBar.HelpRequested += ShellTitleBar_HelpRequested;
        ShellTitleBar.NoticeRequested += ShellTitleBar_NoticeRequested;
        ShellTitleBar.ProfileNavigationRequested += ShellTitleBar_ProfileNavigationRequested;
        ShellTitleBar.LogoutRequested += ShellTitleBar_LogoutRequested;
        NavigationService.Instance.Navigated += NavigationService_Navigated;
        NavigationService.Instance.NavigationFailed += NavigationService_NavigationFailed;
        App.UnhandledErrorOccurred += App_UnhandledErrorOccurred;

        if (ShellContentFrame.Content is null)
            NavigationService.Instance.Navigate(AppRoute.Home);
    }

    public event System.EventHandler? LogoutRequested;

    private void ShellSidebar_NavigationRequested(object? sender, string routeKey)
    {
        try
        {
            NavigationService.Instance.Navigate(routeKey);
        }
        catch (System.Exception ex)
        {
            ShowNavigationError($"메뉴 이동 중 오류가 발생했습니다. {ex.Message}");
            App.ReportUnhandledException(ex, "메뉴 이동 오류");
        }
    }

    private void ShellTitleBar_BackRequested(object? sender, System.EventArgs e)
    {
        try
        {
            NavigationService.Instance.GoBack();
        }
        catch (System.Exception ex)
        {
            ShowNavigationError($"뒤로 가기 중 오류가 발생했습니다. {ex.Message}");
            App.ReportUnhandledException(ex, "뒤로 가기 오류");
        }
    }

    private void ShellTitleBar_HomeRequested(object? sender, System.EventArgs e) =>
        NavigateSafely(AppRoute.Home, "홈 이동 오류");

    private void ShellTitleBar_PaneToggleRequested(object? sender, System.EventArgs e) =>
        ToggleSidebarPaneSafely();

    private void ShellSidebar_PaneToggleRequested(object? sender, System.EventArgs e) =>
        ToggleSidebarPaneSafely();

    private void ToggleSidebarPane()
    {
        ShellSidebar.TogglePane();
        SidebarColumn.Width = new GridLength(ShellSidebar.IsCompact ? 72 : 248);
    }

    private void ToggleSidebarPaneSafely()
    {
        try
        {
            ToggleSidebarPane();
        }
        catch (System.Exception ex)
        {
            ShowNavigationError($"사이드바 상태 변경 중 오류가 발생했습니다. {ex.Message}");
            App.ReportUnhandledException(ex, "사이드바 상태 변경 오류");
        }
    }

    private void ShellTitleBar_RecentActivityRequested(object? sender, System.EventArgs e) =>
        NavigateSafely(AppRoute.ChangeHistory, "최근 활동 이동 오류");

    private void ShellTitleBar_HelpRequested(object? sender, System.EventArgs e) =>
        NavigateSafely(AppRoute.Help, "도움말 이동 오류");

    private void ShellTitleBar_NoticeRequested(object? sender, System.EventArgs e) =>
        NavigateSafely(AppRoute.Notices, "공지사항 이동 오류");

    private void ShellTitleBar_ProfileNavigationRequested(object? sender, string routeKey) =>
        NavigateSafely(routeKey, "프로필 메뉴 이동 오류");

    private void ShellTitleBar_LogoutRequested(object? sender, System.EventArgs e) =>
        LogoutRequested?.Invoke(this, System.EventArgs.Empty);

    private void NavigateSafely(string routeKey, string context)
    {
        try
        {
            NavigationService.Instance.Navigate(routeKey);
        }
        catch (System.Exception ex)
        {
            ShowNavigationError($"{context}: {ex.Message}");
            App.ReportUnhandledException(ex, context);
        }
    }

    private void NavigationService_Navigated(object? sender, NavigationChangedEventArgs e)
    {
        try
        {
            ShellTitleBar.UpdateNavigationContext(e.Title, e.Breadcrumb, e.CanGoBack);
            ShellSidebar.SetSelectedRoute(e.RouteKey);
            NavigationErrorInfoBar.IsOpen = false;
        }
        catch (System.Exception ex)
        {
            ShowNavigationError($"페이지 상태 표시 중 오류가 발생했습니다. {ex.Message}");
            App.ReportUnhandledException(ex, "페이지 상태 표시 오류");
        }
    }

    private void NavigationService_NavigationFailed(object? sender, string message)
    {
        ShowNavigationError(message);
    }

    private void App_UnhandledErrorOccurred(object? sender, string message)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            ShowNavigationError(message);
            return;
        }

        DispatcherQueue.TryEnqueue(() => ShowNavigationError(message));
    }

    private void ShowNavigationError(string message)
    {
        NavigationErrorInfoBar.Message = message;
        NavigationErrorInfoBar.IsOpen = true;
    }
}
