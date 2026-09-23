namespace TimetableScheduler.Navigation;

/// <summary>
/// Declares the screen hierarchy that 뒤로가기 follows. Back always moves to the parent
/// screen instead of the previously visited one, so the destination is predictable no
/// matter how the user arrived. Routes outside the hierarchy (overlay routes) return null.
/// </summary>
public static class AppBackPolicy
{
    /// <summary>
    /// Utility screens reachable from the title bar on any screen. They have no fixed place in
    /// the hierarchy, so back returns to whoever opened them.
    /// </summary>
    public static bool IsOverlayRoute(string? routeKey) => routeKey switch
    {
        AppRoute.AppSettings or AppRoute.Help => true,
        _ => false
    };

    public static bool IsSchedulingDataRoute(string? routeKey) => routeKey switch
    {
        AppRoute.CourseManagement or AppRoute.ProfessorManagement or AppRoute.RoomManagement or
        AppRoute.SchedulingRules or AppRoute.ExcelImport or AppRoute.ReadinessIssues => true,
        _ => false
    };

    /// <summary>
    /// Screens that belong to the 시간표 생성 workflow. Back keeps the workflow alive while the
    /// destination is one of these and ends it as soon as it leaves them.
    /// </summary>
    public static bool IsCreationFlowRoute(string? routeKey) => routeKey switch
    {
        AppRoute.ProjectReadiness or
        AppRoute.AutoScheduleSettings or AppRoute.AutoScheduleProgress or
        AppRoute.AutoScheduleFailure or AppRoute.SolutionPreview or
        AppRoute.ManualEdit => true,
        _ => IsSchedulingDataRoute(routeKey)
    };

    public static string? GetParentRoute(string? routeKey, bool isCreationFlowActive, bool isFinalizedCollection) =>
        routeKey switch
        {
            AppRoute.ProjectList => null,
            _ when IsOverlayRoute(routeKey) => null,

            AppRoute.NewProjectMethod => AppRoute.ProjectList,
            AppRoute.NewProjectSetup => AppRoute.NewProjectMethod,
            AppRoute.SavedTimetable => AppRoute.ProjectList,

            AppRoute.ProjectInfo or AppRoute.ProjectReadiness or
            AppRoute.TimetableViewer or AppRoute.ChangeHistory => AppRoute.SavedTimetable,

            AppRoute.SemesterSettings or AppRoute.BackupRestore =>
                isFinalizedCollection ? AppRoute.ProjectList : AppRoute.SavedTimetable,

            AppRoute.AutoScheduleSettings => AppRoute.ProjectReadiness,
            AppRoute.AutoScheduleProgress or AppRoute.AutoScheduleFailure or
            AppRoute.SolutionPreview => AppRoute.AutoScheduleSettings,

            AppRoute.ManualEdit => isCreationFlowActive ? AppRoute.SolutionPreview : AppRoute.TimetableViewer,
            AppRoute.ValidationReport or AppRoute.Export => AppRoute.TimetableViewer,

            _ when IsSchedulingDataRoute(routeKey) =>
                isCreationFlowActive ? AppRoute.ProjectReadiness : AppRoute.SavedTimetable,

            _ => AppRoute.ProjectList
        };

    public static string? GetContextParent(string? sourceRoute, string targetRoute)
    {
        if (IsSchedulingDataRoute(targetRoute))
        {
            if (sourceRoute == AppRoute.ReadinessIssues)
                return AppRoute.ReadinessIssues;
            if (targetRoute == AppRoute.ReadinessIssues && sourceRoute is AppRoute.ProjectReadiness
                or AppRoute.AutoScheduleSettings or AppRoute.AutoScheduleFailure)
                return sourceRoute;
            if (targetRoute == AppRoute.ExcelImport && (IsSchedulingDataRoute(sourceRoute)
                || sourceRoute == AppRoute.ProjectReadiness))
                return sourceRoute;
            if (sourceRoute == AppRoute.ProjectReadiness)
                return AppRoute.ProjectReadiness;
        }

        return targetRoute switch
        {
            AppRoute.ManualEdit when sourceRoute == AppRoute.SolutionPreview => AppRoute.SolutionPreview,
            AppRoute.ManualEdit => AppRoute.TimetableViewer,
            AppRoute.Export when sourceRoute is AppRoute.ManualEdit or AppRoute.TimetableViewer => sourceRoute,
            AppRoute.ChangeHistory when sourceRoute == AppRoute.TimetableViewer => AppRoute.TimetableViewer,
            _ => null
        };
    }

    /// <summary>
    /// True when a sidebar click moves between two screens that share a parent. Such a move
    /// replaces the current back-stack entry instead of pushing, so browsing 교과목 → 교수 →
    /// 강의실 still leaves a single 뒤로가기 step back to the parent.
    /// </summary>
    public static bool IsSidebarSiblingNavigation(string? currentRoute, string targetRoute)
    {
        if (string.IsNullOrWhiteSpace(currentRoute) ||
            currentRoute == targetRoute ||
            !IsSidebarRoute(currentRoute) ||
            !IsSidebarRoute(targetRoute))
        {
            return false;
        }

        // Sidebar navigation always exits the creation workflow, so resolve parents in that state.
        var currentParent = GetParentRoute(currentRoute, isCreationFlowActive: false, isFinalizedCollection: false);
        var targetParent = GetParentRoute(targetRoute, isCreationFlowActive: false, isFinalizedCollection: false);
        return currentParent is not null && currentParent == targetParent;
    }

    private static bool IsSidebarRoute(string routeKey) => routeKey switch
    {
        AppRoute.ProjectList or AppRoute.SavedTimetable or AppRoute.ChangeHistory or
        AppRoute.CourseManagement or AppRoute.ProfessorManagement or AppRoute.RoomManagement or
        AppRoute.SchedulingRules or AppRoute.SemesterSettings or AppRoute.BackupRestore or
        AppRoute.AppSettings or AppRoute.Help => true,
        _ => false
    };
}
