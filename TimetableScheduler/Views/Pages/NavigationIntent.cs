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
        ["EditProjectInfoButton"] = AppRoute.ProjectInfo,
        ["OpenAutoScheduleSettingsButton"] = AppRoute.AutoScheduleSettings,
        ["EditRulesButton"] = AppRoute.SchedulingRules,
        ["OpenExcelImportButton"] = AppRoute.ExcelImport,
        ["ValidateAllDataButton"] = AppRoute.ReadinessIssues,
        ["ImportCourseExcelButton"] = AppRoute.ExcelImport,
        ["ImportProfessorExcelButton"] = AppRoute.ExcelImport,
        ["ImportRoomExcelButton"] = AppRoute.ExcelImport,
        ["RecheckSchedulingDataButton"] = AppRoute.ReadinessIssues,
        ["GoToReadinessIssuesButton"] = AppRoute.ReadinessIssues,
        ["EditFailureTargetButton"] = AppRoute.ReadinessIssues,
        ["EditSchedulingDataButton"] = AppRoute.ReadinessIssues,
        ["RetryAutoScheduleButton"] = AppRoute.AutoScheduleSettings,
        ["EditCurrentSolutionButton"] = AppRoute.ManualEdit,
        ["OpenManualEditButton"] = AppRoute.ManualEdit,
        ["ExportViewerExcelButton"] = AppRoute.Export,
        ["DuplicateProjectInfoButton"] = AppRoute.NewProjectMethod,
        ["ReturnToProjectReadinessButton"] = AppRoute.ProjectReadiness
    };

    private static readonly IReadOnlyDictionary<string, string> BackFallbackRoutes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["CancelNewProjectButton"] = AppRoute.ProjectList,
        ["PreviousSetupButton"] = AppRoute.NewProjectMethod,
        ["CancelSetupButton"] = AppRoute.ProjectList,
        ["PreviousExcelStepButton"] = AppRoute.NewProjectSetup,
        ["CancelAutoScheduleSettingsButton"] = AppRoute.ProjectReadiness,
        ["BackToAutoScheduleSettingsButton"] = AppRoute.AutoScheduleSettings,
        ["CancelProjectInfoButton"] = AppRoute.ProjectReadiness,
        ["CancelSemesterSettingsButton"] = AppRoute.ProjectList,
        ["CancelAppSettingsButton"] = AppRoute.ProjectList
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

            // 취소 / 이전 / 돌아가기 share the shell 뒤로가기 rules: move to the declared parent screen
            // and keep the 시간표 생성 workflow alive unless that parent sits outside it.
            if (BackFallbackRoutes.TryGetValue(name, out var backRoute))
            {
                var preserveCreationWorkflow =
                    App.GetRequiredService<SchedulerAppContext>().IsTimetableCreationWorkflowActive
                    && AppBackPolicy.IsCreationFlowRoute(backRoute);
                NavigationService.Instance.NavigateToParent(backRoute, preserveCreationWorkflow);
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

public sealed record InputManagementRequest(bool ReturnToReadiness, string? EntityId = null);
