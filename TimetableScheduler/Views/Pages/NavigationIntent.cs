using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public static class NavigationIntent
{
    private static readonly ConditionalWeakTable<Page, object> AttachedPages = new();
    private static readonly IReadOnlyDictionary<string, string> Routes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["LoginButton"] = AppRoute.Home,
        ["NextNewProjectButton"] = AppRoute.NewProjectSetup,
        ["NextSetupButton"] = AppRoute.ProjectReadiness,
        ["NextExcelStepButton"] = AppRoute.ProjectReadiness,
        ["ExecuteExcelImportButton"] = AppRoute.ProjectReadiness,
        ["EditProjectInfoButton"] = AppRoute.ProjectInfo,
        ["OpenAutoScheduleSettingsButton"] = AppRoute.AutoScheduleSettings,
        ["EditCoursesButton"] = AppRoute.CourseManagement,
        ["EditProfessorsButton"] = AppRoute.ProfessorManagement,
        ["EditRoomsButton"] = AppRoute.RoomManagement,
        ["EditRulesButton"] = AppRoute.SchedulingRules,
        ["OpenExcelImportButton"] = AppRoute.ExcelImport,
        ["ValidateAllDataButton"] = AppRoute.ReadinessIssues,
        ["ImportCourseExcelButton"] = AppRoute.ExcelImport,
        ["ImportProfessorExcelButton"] = AppRoute.ExcelImport,
        ["ImportRoomExcelButton"] = AppRoute.ExcelImport,
        ["RecheckSchedulingDataButton"] = AppRoute.ReadinessIssues,
        ["StartAutoScheduleButton"] = AppRoute.AutoScheduleProgress,
        ["StopAutoScheduleButton"] = AppRoute.AutoScheduleFailure,
        ["EditFailureTargetButton"] = AppRoute.ReadinessIssues,
        ["EditSchedulingDataButton"] = AppRoute.ReadinessIssues,
        ["BackToAutoScheduleSettingsButton"] = AppRoute.AutoScheduleSettings,
        ["RetryAutoScheduleButton"] = AppRoute.AutoScheduleSettings,
        ["SelectCurrentSolutionButton"] = AppRoute.TimetableViewer,
        ["EditCurrentSolutionButton"] = AppRoute.ManualEdit,
        ["OpenManualEditButton"] = AppRoute.ManualEdit,
        ["OpenValidationReportButton"] = AppRoute.ValidationReport,
        ["ExportViewerExcelButton"] = AppRoute.Export,
        ["RunFullValidationButton"] = AppRoute.ValidationReport,
        ["ExportManualExcelButton"] = AppRoute.Export,
        ["ViewApprovalChangesButton"] = AppRoute.ChangeHistory,
        ["ComparePreviousVersionButton"] = AppRoute.TimetableViewer,
        ["RequestRevisionButton"] = AppRoute.ManualEdit,
        ["ConfirmTimetableButton"] = AppRoute.Export,
        ["ExecuteExportButton"] = AppRoute.SavedTimetable,
        ["DuplicateProjectInfoButton"] = AppRoute.NewProjectMethod
    };

    private static readonly IReadOnlyDictionary<string, string> BackFallbackRoutes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["CancelNewProjectButton"] = AppRoute.ProjectList,
        ["PreviousSetupButton"] = AppRoute.NewProjectMethod,
        ["CancelSetupButton"] = AppRoute.ProjectList,
        ["CancelExcelImportButton"] = AppRoute.ProjectReadiness,
        ["PreviousExcelStepButton"] = AppRoute.NewProjectSetup,
        ["CancelAutoScheduleSettingsButton"] = AppRoute.ProjectReadiness,
        ["BackToSolutionComparisonButton"] = AppRoute.SolutionComparison,
        ["CancelProjectInfoButton"] = AppRoute.ProjectReadiness,
        ["CancelExportButton"] = AppRoute.TimetableViewer,
        ["CancelSemesterSettingsButton"] = AppRoute.Home,
        ["CancelAppSettingsButton"] = AppRoute.Home
    };

    public static void Attach(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (!AttachedPages.TryGetValue(page, out _))
        {
            AttachedPages.Add(page, new object());
            page.Loaded += (_, _) => AttachButtons(page);
        }

        AttachButtons(page);
    }

    private static void AttachButtons(Page page)
    {
        foreach (var name in Routes.Keys)
            AttachButton(page, name);
        foreach (var name in BackFallbackRoutes.Keys)
            AttachButton(page, name);
    }

    private static void AttachButton(Page page, string name)
    {
        if (page.FindName(name) is not Button button)
            return;

        button.Click -= Navigate;
        button.Click += Navigate;
    }

    private static void Navigate(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not FrameworkElement { Name: var name } || string.IsNullOrWhiteSpace(name))
                return;

            if (BackFallbackRoutes.TryGetValue(name, out var fallbackRoute))
            {
                if (!NavigationService.Instance.GoBack())
                    NavigationService.Instance.Navigate(fallbackRoute);
                return;
            }

            if (Routes.TryGetValue(name, out var route))
                NavigationService.Instance.Navigate(route);
        }
        catch (Exception ex)
        {
            App.ReportUnhandledException(ex, "버튼 이동 실패");
        }
    }
}
