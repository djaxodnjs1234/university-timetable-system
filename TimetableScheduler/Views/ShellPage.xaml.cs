using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views;

public sealed partial class ShellPage : Page
{
    private bool _hasProjectNavigationContext;
    public ShellPage()
    {
        InitializeComponent();
        var context = App.GetRequiredService<SchedulerAppContext>();
        DataContext = context;
        context.Workspace.Changed += Workspace_Changed;

        AppRouteRegistry.Validate();
        NavigationService.Instance.Initialize(ShellContentFrame);
        ShellSidebar.NavigationRequested += ShellSidebar_NavigationRequested;
        ShellTitleBar.BackRequested += ShellTitleBar_BackRequested;
        ShellTitleBar.PaneToggleRequested += ShellTitleBar_PaneToggleRequested;
        ShellTitleBar.RecentActivityRequested += ShellTitleBar_RecentActivityRequested;
        ShellTitleBar.HelpRequested += ShellTitleBar_HelpRequested;
        NavigationService.Instance.Navigated += NavigationService_Navigated;
        NavigationService.Instance.NavigationFailed += NavigationService_NavigationFailed;
        App.UnhandledErrorOccurred += App_UnhandledErrorOccurred;

        if (ShellContentFrame.Content is null)
            NavigationService.Instance.Navigate(AppRoute.ProjectList);
    }

    private void Workspace_Changed(object? sender, System.EventArgs e)
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            DispatcherQueue.TryEnqueue(() => Workspace_Changed(sender, e));
            return;
        }

        var context = App.GetRequiredService<SchedulerAppContext>();
        var project = context.Workspace.LoadProjects().FirstOrDefault(row => row.Id == context.Workspace.ActiveProjectId);
        var isFinalizedCollection = context.IsFinalizedTimetableCollectionActive;
        ShellTitleBar.UpdateNavigationContext(
            isFinalizedCollection ? "확정 시간표 모아보기" : project?.Name ?? "프로젝트 선택",
            isFinalizedCollection ? "" : project?.AcademicTermDisplay ?? "",
            NavigationService.Instance.CanGoBack);
    }

    private void ShellSidebar_NavigationRequested(object? sender, string routeKey)
    {
        try
        {
            NavigationService.Instance.NavigateExitingTimetableCreationWorkflow(routeKey);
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
            var context = App.GetRequiredService<SchedulerAppContext>();
            var preserveCreationWorkflow = context.IsTimetableCreationWorkflowActive
                && NavigationService.Instance.CurrentRouteKey is AppRoute.CourseManagement
                    or AppRoute.ProfessorManagement
                    or AppRoute.RoomManagement;
            if (preserveCreationWorkflow)
                NavigationService.Instance.GoBack();
            else
                NavigationService.Instance.GoBackExitingTimetableCreationWorkflow();
        }
        catch (System.Exception ex)
        {
            ShowNavigationError($"뒤로 가기 중 오류가 발생했습니다. {ex.Message}");
            App.ReportUnhandledException(ex, "뒤로 가기 오류");
        }
    }

    private void ShellTitleBar_PaneToggleRequested(object? sender, System.EventArgs e) =>
        ToggleSidebarPaneSafely();

    private void ToggleSidebarPane()
    {
        ShellSidebar.TogglePane();
        SidebarColumn.Width = new GridLength(ShellSidebar.IsCompact ? 72 : 248);
    }

    private void ShellBody_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ShellTitleBar.SetAvailableWidth(e.NewSize.Width);
        var shouldCompact = e.NewSize.Width < 1120;
        if (ShellSidebar.IsCompact == shouldCompact)
            return;

        ShellSidebar.SetCompact(shouldCompact);
        SidebarColumn.Width = new GridLength(shouldCompact ? 72 : 248);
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
            UpdateProjectNavigationContext(e.RouteKey);
            var context = App.GetRequiredService<SchedulerAppContext>();
            var activeProject = context.Workspace.LoadProjects()
                .FirstOrDefault(project => project.Id == context.Workspace.ActiveProjectId);
            var isFinalizedCollection = context.IsFinalizedTimetableCollectionActive;
            ShellTitleBar.UpdateNavigationContext(
                isFinalizedCollection ? "확정 시간표 모아보기" : activeProject?.Name ?? "프로젝트 선택",
                isFinalizedCollection ? "" : activeProject?.AcademicTermDisplay ?? "",
                e.CanGoBack);
            ShellTitleBar.SetProjectNavigationContext(_hasProjectNavigationContext);
            var showDataNavigation = e.RouteKey == AppRoute.SavedTimetable
                && !isFinalizedCollection;
            ShellSidebar.SetProjectNavigationVisible(
                _hasProjectNavigationContext,
                showDataNavigation);
            ShellSidebar.SetSelectedRoute(e.RouteKey);
            NavigationErrorInfoBar.IsOpen = false;
        }
        catch (System.Exception ex)
        {
            ShowNavigationError($"페이지 상태 표시 중 오류가 발생했습니다. {ex.Message}");
            App.ReportUnhandledException(ex, "페이지 상태 표시 오류");
        }
    }

    private void UpdateProjectNavigationContext(string routeKey)
    {
        if ((routeKey is AppRoute.SavedTimetable or AppRoute.TimetableViewer or AppRoute.Export)
            && App.GetRequiredService<SchedulerAppContext>().IsFinalizedTimetableCollectionActive)
        {
            _hasProjectNavigationContext = false;
            return;
        }

        if (routeKey is AppRoute.ProjectList or AppRoute.NewProjectMethod or AppRoute.NewProjectSetup)
        {
            _hasProjectNavigationContext = false;
            return;
        }

        if (routeKey is AppRoute.ProjectReadiness or AppRoute.ProjectInfo or
            AppRoute.CourseManagement or AppRoute.ProfessorManagement or AppRoute.RoomManagement or
            AppRoute.SchedulingRules or AppRoute.ExcelImport or AppRoute.ReadinessIssues or
            AppRoute.AutoScheduleSettings or AppRoute.AutoScheduleProgress or AppRoute.AutoScheduleFailure or
            AppRoute.SolutionPreview or AppRoute.SavedTimetable or AppRoute.TimetableViewer or
            AppRoute.ManualEdit or AppRoute.ValidationReport or AppRoute.Export or AppRoute.ChangeHistory)
        {
            _hasProjectNavigationContext = true;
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
