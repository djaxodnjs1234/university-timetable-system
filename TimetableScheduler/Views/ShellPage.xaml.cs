using System;
using System.Linq;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Services;
using TimetableScheduler.Tutorial;

namespace TimetableScheduler.Views;

public sealed partial class ShellPage : Page
{
    private const double CompactSidebarWidth = 72;

    private bool _hasProjectNavigationContext;
    private DispatcherQueueTimer? _successToastTimer;
    public ShellPage()
    {
        InitializeComponent();
        var context = App.GetRequiredService<SchedulerAppContext>();
        DataContext = context;
        context.Workspace.Changed += Workspace_Changed;
        context.Input.PropertyChanged += Input_PropertyChanged;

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
        SuccessToastService.Requested += SuccessToastService_Requested;

        if (ShellContentFrame.Content is null)
            NavigationService.Instance.Navigate(AppRoute.ProjectList);
    }

    public void RefreshSchoolIdentity() => ShellSidebar.RefreshSchoolIdentity();

    internal Frame ContentFrame => ShellContentFrame;

    internal FrameworkElement? FindChromeElement(string name) =>
        (ShellSidebar.FindName(name) ?? ShellTitleBar.FindName(name)) as FrameworkElement;

    /// <summary>Runs the guided tour over the shell and records whether it was finished or skipped.</summary>
    public async Task RunGuidedTourAsync()
    {
        if (TourOverlay.IsRunning) return;
        var completed = await TourOverlay.RunAsync(GuidedTour.CreateSteps(this));
        App.GetRequiredService<SqliteRepository>().SaveTutorialState(completed
            ? FirstRunGuideStates.TutorialCompleted
            : FirstRunGuideStates.TutorialSkipped);
    }

    private void SuccessToastService_Requested(string message)
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            DispatcherQueue.TryEnqueue(() => SuccessToastService_Requested(message));
            return;
        }

        SuccessToastInfoBar.Message = message;
        SuccessToastInfoBar.IsOpen = true;
        _successToastTimer ??= DispatcherQueue.CreateTimer();
        _successToastTimer.Stop();
        _successToastTimer.Interval = TimeSpan.FromSeconds(2.5);
        _successToastTimer.IsRepeating = false;
        _successToastTimer.Tick -= SuccessToastTimer_Tick;
        _successToastTimer.Tick += SuccessToastTimer_Tick;
        _successToastTimer.Start();
    }

    private void SuccessToastTimer_Tick(DispatcherQueueTimer sender, object args)
    {
        sender.Stop();
        SuccessToastInfoBar.IsOpen = false;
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
            isFinalizedCollection ? "과거 시간표 모아보기" : project?.Name ?? "프로젝트 선택",
            isFinalizedCollection ? "" : project?.AcademicTermDisplay ?? "",
            CanNavigateBack(NavigationService.Instance.CurrentRouteKey));
    }

    private async void ShellSidebar_NavigationRequested(object? sender, string routeKey)
    {
        try
        {
            if (!await ConfirmManualEditDiscardAsync())
                return;
            if (AppBackPolicy.IsSidebarSiblingNavigation(NavigationService.Instance.CurrentRouteKey, routeKey))
                NavigationService.Instance.NavigateReplacingCurrentExitingTimetableCreationWorkflow(routeKey);
            else
                NavigationService.Instance.NavigateExitingTimetableCreationWorkflow(routeKey);

            // Navigating to the route already on screen is a no-op, so no Navigated event fires even
            // though the sidebar click just ended the 시간표 생성 workflow. Refresh the chrome directly.
            ApplyShellChrome(NavigationService.Instance.CurrentRouteKey);
        }
        catch (System.Exception ex)
        {
            ShowNavigationError($"메뉴 이동 중 오류가 발생했습니다. {ex.Message}");
            App.ReportUnhandledException(ex, "메뉴 이동 오류");
        }
    }

    private async void ShellTitleBar_BackRequested(object? sender, System.EventArgs e)
    {
        try
        {
            if (!await ConfirmManualEditDiscardAsync())
                return;
            var routeKey = NavigationService.Instance.CurrentRouteKey;
            var parentRoute = ResolveParentRoute(routeKey);
            if (parentRoute is null)
            {
                // Overlay routes (앱 설정, 도움말) have no place in the hierarchy: return to the caller.
                NavigationService.Instance.GoBackExitingTimetableCreationWorkflow();
                return;
            }

            var context = App.GetRequiredService<SchedulerAppContext>();
            var preserveCreationWorkflow = context.IsTimetableCreationWorkflowActive
                && AppBackPolicy.IsCreationFlowRoute(parentRoute);
            NavigationService.Instance.NavigateToParent(parentRoute, preserveCreationWorkflow);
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
        SidebarColumn.Width = new GridLength(ShellSidebar.IsCompact ? 72 : 280);
    }

    private void ShellBody_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var shouldCompact = e.NewSize.Width < 1120;
        if (ShellSidebar.IsCompact != shouldCompact)
            ShellSidebar.SetCompact(shouldCompact);

        SidebarColumn.Width = new GridLength(SidebarWidthFor(e.NewSize.Width, shouldCompact));

        // The title bar no longer spans the window; it only gets the content column.
        ShellTitleBar.SetAvailableWidth(e.NewSize.Width - SidebarColumn.Width.Value);
    }

    /// <summary>
    /// The reference gives the sidebar about a seventh of the window. A flat width reads far too
    /// wide on a small window and too narrow on a large one, so it scales between two bounds.
    /// </summary>
    private static double SidebarWidthFor(double windowWidth, bool compact) =>
        compact ? CompactSidebarWidth : Math.Clamp(windowWidth * 0.15, 232, 300);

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

    private async void ShellTitleBar_RecentActivityRequested(object? sender, System.EventArgs e) =>
        await NavigateSafelyAsync(AppRoute.ChangeHistory, "최근 활동 이동 오류");

    private async void ShellTitleBar_HelpRequested(object? sender, System.EventArgs e) =>
        await NavigateSafelyAsync(AppRoute.Help, "도움말 이동 오류");

    private async System.Threading.Tasks.Task NavigateSafelyAsync(string routeKey, string context)
    {
        try
        {
            if (!await ConfirmManualEditDiscardAsync())
                return;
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
        ApplyShellChrome(e.RouteKey);
    }

    private void ApplyShellChrome(string? routeKey)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(routeKey))
                return;

            UpdateProjectNavigationContext(routeKey);
            var context = App.GetRequiredService<SchedulerAppContext>();
            var activeProject = context.Workspace.LoadProjects()
                .FirstOrDefault(project => project.Id == context.Workspace.ActiveProjectId);
            var isFinalizedCollection = context.IsFinalizedTimetableCollectionActive;
            ShellTitleBar.UpdateNavigationContext(
                isFinalizedCollection ? "과거 시간표 모아보기" : activeProject?.Name ?? "프로젝트 선택",
                isFinalizedCollection ? "" : activeProject?.AcademicTermDisplay ?? "",
                CanNavigateBack(routeKey));
            ShellTitleBar.SetProjectNavigationContext(_hasProjectNavigationContext);
            ShellTitleBar.SetBreadcrumbSuppressed(routeKey == AppRoute.AutoScheduleProgress);
            // 편성 데이터 follows the entry mode, not a single route: hidden while 시간표 생성 owns the
            // screen (the flow has its own 완료 button), visible when the data was opened from the sidebar.
            var showDataNavigation = !isFinalizedCollection
                && !context.IsTimetableCreationWorkflowActive
                && (routeKey == AppRoute.SavedTimetable || AppBackPolicy.IsSchedulingDataRoute(routeKey));
            ShellSidebar.SetProjectNavigationVisible(
                _hasProjectNavigationContext,
                showDataNavigation);
            ShellSidebar.SetSelectedRoute(routeKey);
            NavigationErrorInfoBar.IsOpen = false;
        }
        catch (System.Exception ex)
        {
            ShowNavigationError($"페이지 상태 표시 중 오류가 발생했습니다. {ex.Message}");
            App.ReportUnhandledException(ex, "페이지 상태 표시 오류");
        }
    }

    private static string? ResolveParentRoute(string? routeKey)
    {
        var context = App.GetRequiredService<SchedulerAppContext>();
        return NavigationService.Instance.CurrentParentRoute
            ?? AppBackPolicy.GetParentRoute(
            routeKey,
            context.IsTimetableCreationWorkflowActive,
            context.IsFinalizedTimetableCollectionActive);
    }

    private void Input_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SchedulerAppContext.Input.IsSolving))
            return;

        if (!DispatcherQueue.HasThreadAccess)
        {
            DispatcherQueue.TryEnqueue(() => Input_PropertyChanged(sender, e));
            return;
        }

        ApplyShellChrome(NavigationService.Instance.CurrentRouteKey);
    }

    private async System.Threading.Tasks.Task<bool> ConfirmManualEditDiscardAsync()
    {
        var context = App.GetRequiredService<SchedulerAppContext>();
        if (NavigationService.Instance.CurrentRouteKey != AppRoute.ManualEdit || !context.Manual.HasUnsavedChanges)
            return true;

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "저장하지 않은 변경사항이 있습니다",
            Content = "화면을 나가면 수동 편집한 내용이 사라집니다. 계속하시겠습니까? 저장된 시간표는 유지됩니다.",
            PrimaryButtonText = "변경사항 버리고 나가기",
            CloseButtonText = "계속 편집",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return false;

        context.Manual.ResetSession();
        return true;
    }

    // 뒤로가기 is disabled only at the root. Overlay routes stay enabled while a caller exists.
    private static bool CanNavigateBack(string? routeKey) =>
        !App.GetRequiredService<SchedulerAppContext>().Input.IsSolving
        && (ResolveParentRoute(routeKey) is not null
        || (AppBackPolicy.IsOverlayRoute(routeKey) && NavigationService.Instance.CanGoBack));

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
