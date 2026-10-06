namespace TimetableScheduler.Data.Tests;

public sealed class NavigationRegressionTests
{
    [Fact]
    public void ApprovalRouteDoesNotExist()
    {
        Assert.DoesNotContain("Approval", ReadAppFile("Navigation", "AppRoute.cs"), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Approval", ReadAppFile("Navigation", "AppRouteRegistry.cs"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ApprovalPageIsNotRegistered()
    {
        Assert.False(File.Exists(AppPath("Views", "Pages", "ApprovalPage.xaml")));
        Assert.False(File.Exists(AppPath("Views", "Pages", "ApprovalPage.xaml.cs")));
    }

    [Fact]
    public void ExportRouteStillExists()
    {
        var route = ReadAppFile("Navigation", "AppRoute.cs");
        var registry = ReadAppFile("Navigation", "AppRouteRegistry.cs");

        Assert.Contains("Export = \"timetable.export\"", route, StringComparison.Ordinal);
        Assert.Contains("new(AppRoute.Export, typeof(ExportPage)", registry, StringComparison.Ordinal);
    }

    [Fact]
    public void RegisteredRoutesPointToExistingPages()
    {
        var registry = ReadAppFile("Navigation", "AppRouteRegistry.cs");
        var pageTypes = System.Text.RegularExpressions.Regex.Matches(
                registry,
                @"typeof\((?<page>\w+Page)\)")
            .Select(match => match.Groups["page"].Value)
            .Distinct(StringComparer.Ordinal);

        foreach (var pageType in pageTypes)
        {
            Assert.True(
                File.Exists(AppPath("Views", "Pages", $"{pageType}.xaml")),
                $"Registered page is missing: {pageType}");
        }
    }

    [Fact]
    public void SidebarItemsReferenceRegisteredRoutes()
    {
        var sidebar = ReadAppFile("Controls", "AppSidebar.xaml");
        var routeValuesByName = System.Text.RegularExpressions.Regex.Matches(
                ReadAppFile("Navigation", "AppRoute.cs"),
                "public const string (?<name>\\w+) = \\\"(?<route>[^\\\"]+)\\\"")
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["route"].Value, StringComparer.Ordinal);
        var registeredRoutes = System.Text.RegularExpressions.Regex.Matches(
                ReadAppFile("Navigation", "AppRouteRegistry.cs"),
                "new\\(AppRoute\\.(?<name>\\w+),")
            .Select(match => match.Groups["name"].Value)
            .Where(routeValuesByName.ContainsKey)
            .Select(name => routeValuesByName[name])
            .ToHashSet(StringComparer.Ordinal);
        var sidebarRoutes = System.Text.RegularExpressions.Regex.Matches(
                sidebar,
                "Tag=\\\"(?<route>[^\\\"]+)\\\"")
            .Select(match => match.Groups["route"].Value);

        Assert.All(sidebarRoutes, route => Assert.Contains(route, registeredRoutes));
    }

    [Fact]
    public void AutoScheduleCompletionWaitsForNext()
    {
        var progress = ReadAppFile("Views", "Pages", "AutoScheduleProgressPage.xaml.cs");

        var runGeneration = progress.Substring(
            progress.IndexOf("private async Task RunGenerationAsync()", StringComparison.Ordinal),
            progress.IndexOf("private void UpdateProgressUi()", StringComparison.Ordinal)
            - progress.IndexOf("private async Task RunGenerationAsync()", StringComparison.Ordinal));
        Assert.DoesNotContain("AppRoute.SolutionPreview", runGeneration, StringComparison.Ordinal);
        Assert.Contains("NextAutoScheduleButton_Click", progress, StringComparison.Ordinal);
        Assert.Contains("NavigateReplacingCurrent(AppRoute.SolutionPreview)", progress, StringComparison.Ordinal);
        Assert.DoesNotContain("SolutionComparison", progress, StringComparison.Ordinal);
    }

    [Fact]
    public void AutoScheduleRunLogShowsNewestEntryFirst()
    {
        var progress = ReadAppFile("Views", "Pages", "AutoScheduleProgressPage.xaml.cs");

        Assert.Contains("OrderByDescending(log => log.Sequence)", progress, StringComparison.Ordinal);
    }

    [Fact]
    public void AppStartsAtProjectList()
    {
        var shell = ReadAppFile("Views", "ShellPage.xaml.cs");

        Assert.Contains("Navigate(AppRoute.ProjectList)", shell, StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectNavigationOpensTimetableList()
    {
        var projectList = ReadAppFile("Views", "Pages", "ProjectListPage.xaml.cs");
        var setup = ReadAppFile("Views", "Pages", "NewProjectSetupPage.xaml.cs");

        Assert.Contains("_context.SelectProject(item.ProjectId)", projectList, StringComparison.Ordinal);
        Assert.Contains("NavigationService.Instance.Navigate(AppRoute.SavedTimetable)", projectList, StringComparison.Ordinal);
        Assert.Equal(3, setup.Split("NavigateReplacingCurrent(AppRoute.SavedTimetable)", StringSplitOptions.None).Length - 1);
        Assert.Contains("_context.Workspace.ApplyExcelImport(excelImportPreview!)", setup, StringComparison.Ordinal);
        Assert.DoesNotContain("new ExcelImportRequest(excelFilePath!)", setup, StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectLibrarySupportsMasterDetailSearchAndTermFilters()
    {
        var xaml = ReadAppFile("Views", "Pages", "ProjectListPage.xaml");
        var page = ReadAppFile("Views", "Pages", "ProjectListPage.xaml.cs");

        Assert.Contains("ProjectSearchBox", xaml, StringComparison.Ordinal);
        Assert.Contains("ProjectYearFilterComboBox", xaml, StringComparison.Ordinal);
        Assert.Contains("ProjectSemesterFilterComboBox", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"ProjectPreviewScrollViewer\"", xaml, StringComparison.Ordinal);
        Assert.Contains("ProjectPreviewScrollViewer.Visibility = item is null ? Visibility.Collapsed : Visibility.Visible", page, StringComparison.Ordinal);
        Assert.Contains("ItemsSource=\"{x:Bind FilteredProjects", xaml, StringComparison.Ordinal);
        Assert.Contains("item.Name.Contains(search", page, StringComparison.Ordinal);
        Assert.Contains("item.AcademicYear.ToString() == year", page, StringComparison.Ordinal);
        Assert.Contains("item.SemesterName == semester", page, StringComparison.Ordinal);
        Assert.Contains("item.IsLastActive", page, StringComparison.Ordinal);
    }

    [Fact]
    public void SidebarAndRuleFiltersHaveClearSectionsAndLabels()
    {
        var sidebar = ReadAppFile("Controls", "AppSidebar.xaml");
        var rules = ReadAppFile("Views", "Pages", "SchedulingRulesPage.xaml");

        Assert.Contains("x:Name=\"TimetableSectionText\"", sidebar, StringComparison.Ordinal);
        Assert.True(sidebar.IndexOf("TimetableSectionText", StringComparison.Ordinal)
                    < sidebar.IndexOf("TimetableListNavigationButton", StringComparison.Ordinal));
        Assert.Contains("RuleSearchBox", rules, StringComparison.Ordinal);
        Assert.DoesNotContain("RuleRequiredFilterComboBox", rules, StringComparison.Ordinal);
        Assert.DoesNotContain("RuleStatusFilterComboBox", rules, StringComparison.Ordinal);
    }

    [Fact]
    public void NewTimetableStartsInputWorkflow()
    {
        var saved = ReadAppFile("Views", "Pages", "SavedTimetablePage.xaml");
        var savedCode = ReadAppFile("Views", "Pages", "SavedTimetablePage.xaml.cs");

        Assert.Contains("새 시간표 만들기", saved, StringComparison.Ordinal);
        Assert.Contains("NavigationService.Instance.Navigate(AppRoute.ProjectReadiness)", savedCode, StringComparison.Ordinal);
    }

    [Fact]
    public void WorkflowStepMappingIsCorrect()
    {
        Assert.Equal(1, TimetableScheduler.ViewModel.WorkflowStepResolver.Resolve("data.courses"));
        Assert.Equal(2, TimetableScheduler.ViewModel.WorkflowStepResolver.Resolve("schedule.progress"));
        Assert.Equal(3, TimetableScheduler.ViewModel.WorkflowStepResolver.Resolve("schedule.preview"));
        Assert.Equal(4, TimetableScheduler.ViewModel.WorkflowStepResolver.Resolve("timetable.export"));
        Assert.Null(TimetableScheduler.ViewModel.WorkflowStepResolver.Resolve("project.list"));
    }

    [Fact]
    public void ReadinessMovesToAutoScheduleSettings()
    {
        var intents = ReadAppFile("Views", "Pages", "NavigationIntent.cs");

        Assert.Contains("[\"OpenAutoScheduleSettingsButton\"] = AppRoute.AutoScheduleSettings", intents, StringComparison.Ordinal);
    }

    [Fact]
    public void SavedCandidateCanEnterManualEdit()
    {
        var preview = ReadAppFile("Views", "Pages", "SolutionPreviewPage.xaml.cs");

        Assert.Contains("StartManualEditFromSavedTimetable(record)", preview, StringComparison.Ordinal);
        Assert.Contains("NavigationService.Instance.Navigate(AppRoute.ManualEdit)", preview, StringComparison.Ordinal);
    }

    [Fact]
    public void ManualEditCompleteReturnsToTimetableList()
    {
        var manual = ReadAppFile("Views", "Pages", "ManualEditPage.xaml.cs");
        var xaml = ReadAppFile("Views", "Pages", "ManualEditPage.xaml");

        Assert.Contains("SaveManualTimetableButton\" Content=\"저장\"", xaml, StringComparison.Ordinal);
        Assert.Contains("SaveManualTimetableAsButton\" Content=\"다른 이름으로 저장\"", xaml, StringComparison.Ordinal);
        Assert.Contains("NavigationService.Instance.Navigate(AppRoute.SavedTimetable)", manual, StringComparison.Ordinal);
    }

    [Fact]
    public void SolutionComparisonIsNotForcedIntoMainFlowAndRemainsAvailableInCodebase()
    {
        Assert.True(File.Exists(AppPath("Views", "Pages", "SolutionComparisonPage.xaml")));
        Assert.True(File.Exists(AppPath("Views", "Pages", "SolutionComparisonPage.xaml.cs")));
        Assert.DoesNotContain(
            "SolutionComparison",
            ReadAppFile("Views", "Pages", "AutoScheduleProgressPage.xaml.cs"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void ExportUsesCurrentTimetableContext()
    {
        var viewerXaml = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml");
        var viewer = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml.cs");
        var export = ReadAppFile("Views", "Pages", "ExportPage.xaml.cs");

        Assert.Contains("x:Name=\"ExportViewerExcelButton\"", viewerXaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"OpenValidationReportButton\"", viewerXaml, StringComparison.Ordinal);
        Assert.Contains("_context.SelectSavedTimetable(", viewer, StringComparison.Ordinal);
        Assert.Contains("_context.Selection.SelectedTimetable?.Id", export, StringComparison.Ordinal);
    }

    [Fact]
    public void FinalValidationUsesTheSelectedSavedTimetable()
    {
        var viewer = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml.cs");
        var report = ReadAppFile("Views", "Pages", "ValidationReportPage.xaml.cs");

        Assert.Contains("OpenValidationReportButton_Click", viewer, StringComparison.Ordinal);
        Assert.Contains("_context.SelectSavedTimetable(_currentTimetable.Id)", viewer, StringComparison.Ordinal);
        Assert.Contains("ValidateSavedTimetable(timetable)", report, StringComparison.Ordinal);
        Assert.Contains("FinalizeSelectedSavedTimetable", report, StringComparison.Ordinal);
        Assert.Contains("ValidationReportHeader.Title = activeTimetable?.Name", report, StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectListDoesNotDisplayLastModifiedTime()
    {
        var projectList = ReadAppFile("Views", "Pages", "ProjectListPage.xaml");

        Assert.DoesNotContain("UpdatedAtDisplay", projectList, StringComparison.Ordinal);
        Assert.DoesNotContain("DepartmentName", projectList, StringComparison.Ordinal);
        Assert.DoesNotContain("ProjectPreviewDepartmentText", projectList, StringComparison.Ordinal);
        // The project list is the subject; the preview panel supports it, so the list takes the wider share.
        Assert.Contains("<ColumnDefinition Width=\"3*\" /><ColumnDefinition Width=\"2*\" />", projectList, StringComparison.Ordinal);
    }

    [Fact]
    public void SavedTimetableListHidesEditTimeAndKeepsTheDefaultLatestFirstOrder()
    {
        var list = ReadAppFile("Views", "Pages", "SavedTimetablePage.xaml");
        var viewer = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml.cs");

        Assert.DoesNotContain("CreatedAtDisplayText", list, StringComparison.Ordinal);
        // The list card is now a table surface; the search sits in its own top section.
        Assert.Contains("TableSurfaceStyle", list, StringComparison.Ordinal);
        Assert.DoesNotContain("Text=\"최신순\"", list, StringComparison.Ordinal);
        Assert.DoesNotContain("ResetSavedTimetableFiltersButton", list, StringComparison.Ordinal);
        Assert.Contains("SavedTimetableSearchBox", list, StringComparison.Ordinal);
        Assert.Contains("SavedTimetableResultCountText", list, StringComparison.Ordinal);
        // The page subtitle is gone app-wide; the viewer keeps this line in its toolbar card.
        Assert.Contains("최근 편집 일시", viewer, StringComparison.Ordinal);
        Assert.Contains("ViewerSummaryText", ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml"), StringComparison.Ordinal);
        var listCodeBehind = ReadAppFile("Views", "Pages", "SavedTimetablePage.xaml.cs");
        var displayModels = ReadAppFile("Services", "SchedulerDisplayModels.cs");
        Assert.Contains("LastEditedAtDisplayText", listCodeBehind, StringComparison.Ordinal);
        Assert.Contains("최근 작업 {UpdatedAtDisplay}", displayModels, StringComparison.Ordinal);
        Assert.Contains("OrderByDescending(row => row.UpdatedAt)", listCodeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void FinalizationIsDisabledAfterAProjectTimetableIsFinalized()
    {
        var report = ReadAppFile("Views", "Pages", "ValidationReportPage.xaml.cs");
        var reportXaml = ReadAppFile("Views", "Pages", "ValidationReportPage.xaml");
        var listXaml = ReadAppFile("Views", "Pages", "SavedTimetablePage.xaml");

        Assert.Contains("string.IsNullOrWhiteSpace(finalizedTimetableId)", report, StringComparison.Ordinal);
        Assert.Contains("ReturnToViewerButton", reportXaml, StringComparison.Ordinal);
        Assert.DoesNotContain("AccentLimeBrush", listXaml, StringComparison.Ordinal);
        var displayModels = ReadAppFile("Services", "SchedulerDisplayModels.cs");
        Assert.Contains("FinalizedStatus => \"✓\"", displayModels, StringComparison.Ordinal);
        Assert.Contains("FinalizedStatusVisibility", displayModels, StringComparison.Ordinal);
    }

    [Fact]
    public void CandidateSaveUsesPlainTimetableNameAndRequiresConfirmation()
    {
        var context = ReadAppFile("Services", "SchedulerAppContext.cs");
        var preview = ReadAppFile("Views", "Pages", "SolutionPreviewPage.xaml.cs");
        var list = ReadAppFile("Views", "Pages", "SavedTimetablePage.xaml.cs");

        Assert.Contains("$\"자동 생성 시간표 {DateTime.Now:yyyy-MM-dd HH:mm}\"", context, StringComparison.Ordinal);
        Assert.DoesNotContain("선택 후보 시간표", context, StringComparison.Ordinal);
        Assert.Contains("PlaceholderText = \"시간표 이름\"", preview, StringComparison.Ordinal);
        Assert.Contains("if (string.IsNullOrWhiteSpace(name))", preview, StringComparison.Ordinal);
        Assert.Contains("SavedTimetableContentGrid.ColumnSpacing = _isTimetableListCollapsed ? 0", list, StringComparison.Ordinal);
        Assert.Contains("Grid.SetColumnSpan(SavedTimetablePreviewPanel, _isTimetableListCollapsed ? 2 : 1)", list, StringComparison.Ordinal);
        Assert.Contains("SavedTimetablePreviewGrid.FitToAvailableWidth = true", list, StringComparison.Ordinal);
        Assert.Contains("FitToAvailableWidth", ReadAppFile("Controls", "RealTimetableGrid.xaml.cs"), StringComparison.Ordinal);
        Assert.Contains("NavigationService.Instance.Navigate(AppRoute.SavedTimetable)", ReadAppFile("Views", "Pages", "ManualEditPage.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void ExcelImportAppliesThenReturnsToTheAppropriateDestinationWithoutObsoleteActions()
    {
        var xaml = ReadAppFile("Views", "Pages", "ExcelImportPage.xaml");
        var page = ReadAppFile("Views", "Pages", "ExcelImportPage.xaml.cs");
        var intents = ReadAppFile("Views", "Pages", "NavigationIntent.cs");

        Assert.DoesNotContain("CancelExcelImportButton", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("NextExcelStepButton", xaml, StringComparison.Ordinal);
        Assert.Contains("ExcelDropZone.Visibility = Visibility.Collapsed", page, StringComparison.Ordinal);
        Assert.Contains("NavigateReplacingCurrent(", page, StringComparison.Ordinal);
        Assert.Contains("_returnToSavedTimetableList ? AppRoute.SavedTimetable : AppRoute.ProjectReadiness", page, StringComparison.Ordinal);
        Assert.DoesNotContain("CancelExcelImportButton", intents, StringComparison.Ordinal);
        Assert.DoesNotContain("NextExcelStepButton", intents, StringComparison.Ordinal);
    }

    [Fact]
    public void FinalizedCollectionExportReturnsToTheCollectionList()
    {
        var export = ReadAppFile("Views", "Pages", "ExportPage.xaml.cs");
        var intents = ReadAppFile("Views", "Pages", "NavigationIntent.cs");

        Assert.Contains("new FinalizedTimetableCollectionRequest()", export, StringComparison.Ordinal);
        Assert.Contains("_context.IsFinalizedTimetableCollectionActive", export, StringComparison.Ordinal);
        Assert.DoesNotContain("[\"ExecuteExportButton\"] = AppRoute.SavedTimetable", intents, StringComparison.Ordinal);
        Assert.DoesNotContain("[\"CancelExportButton\"] = AppRoute.TimetableViewer", intents, StringComparison.Ordinal);
    }

    [Fact]
    public void CandidateScreensUseTheCompactPreviewLayout()
    {
        var preview = ReadAppFile("Views", "Pages", "SolutionPreviewPage.xaml");
        var progress = ReadAppFile("Views", "Pages", "AutoScheduleProgressPage.xaml");
        var report = ReadAppFile("Views", "Pages", "ValidationReportPage.xaml.cs");

        Assert.DoesNotContain("ScrollViewer", preview, StringComparison.Ordinal);
        Assert.DoesNotContain("SolutionPreviewStatusBadge", preview, StringComparison.Ordinal);
        Assert.Contains("<c:DataPanel.HeaderContent>", preview, StringComparison.Ordinal);
        Assert.DoesNotContain("후보 품질 요약", preview, StringComparison.Ordinal);
        Assert.DoesNotContain("현재 생성 결과", progress, StringComparison.Ordinal);
        Assert.DoesNotContain("ProgressPreviewGrid", progress, StringComparison.Ordinal);
        Assert.Contains("? \"확정 취소\"", report, StringComparison.Ordinal);
    }

    [Fact]
    public void TimetablePresentationUsesSingleLineHeadersAndCompactManualControls()
    {
        var header = ReadAppFile("Controls", "PageHeader.xaml");
        var grid = ReadAppFile("Controls", "RealTimetableGrid.xaml.cs");
        var manual = ReadAppFile("Views", "Pages", "ManualEditPage.xaml.cs");
        var manualXaml = ReadAppFile("Views", "Pages", "ManualEditPage.xaml");
        var viewer = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml");
        var settings = File.ReadAllText(Path.Combine(RepositoryRoot(), "Shared", "TimetableScheduler.ViewModel", "Pages", "ManualEditUserSettings.cs"));
        var savedTimetablesPage = ReadAppFile("Views", "Pages", "SavedTimetablePage.xaml.cs");
        var displayModels = ReadAppFile("Services", "SchedulerDisplayModels.cs");

        Assert.DoesNotContain("Text=\"{x:Bind Eyebrow}\"", header, StringComparison.Ordinal);
        Assert.DoesNotContain("Text=\"{x:Bind Description}\"", header, StringComparison.Ordinal);
        Assert.Contains("PointerWheelChanged=\"TimetableScrollViewer_PointerWheelChanged\"", ReadAppFile("Controls", "RealTimetableGrid.xaml"), StringComparison.Ordinal);
        Assert.Contains("x:Name=\"TimetableRootGrid\"", ReadAppFile("Controls", "RealTimetableGrid.xaml"), StringComparison.Ordinal);
        Assert.Contains("FitRowsToAvailableHeight", grid, StringComparison.Ordinal);
        Assert.Contains("ShowAssignmentDetails ? 11 : 15", grid, StringComparison.Ordinal);
        Assert.Contains("ManualScopeComboBox.Visibility = _viewMode == ManualViewMode.Unified", manual, StringComparison.Ordinal);
        Assert.Contains("ManualEditPreviewGrid.ShowAssignmentDetails", manual, StringComparison.Ordinal);
        Assert.Contains("OnContent=\"\" OffContent=\"\"", manualXaml, StringComparison.Ordinal);
        Assert.Contains("<TextBlock Text=\"강의실 상세\"", manualXaml, StringComparison.Ordinal);
        Assert.Contains("_context.Manual.ShowRoomAdditionalInfo = true", manual, StringComparison.Ordinal);
        Assert.Contains("ViewerFiltersScrollViewer", viewer, StringComparison.Ordinal);
        Assert.Contains("Visibility=\"Collapsed\"", viewer, StringComparison.Ordinal);
        Assert.Contains("ViewerGradeFilterPanel", viewer, StringComparison.Ordinal);
        Assert.Contains("ViewerProfessorFilterPanel", viewer, StringComparison.Ordinal);
        Assert.Contains("ViewerRoomFilterPanel", viewer, StringComparison.Ordinal);
        // The viewer toolbar is one flow row now, so the zoom controls are pinned by name and
        // by the segmented track they sit beside rather than by a grid column index.
        Assert.Contains("x:Name=\"ViewerZoomOutButton\"", viewer, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"ViewerZoomInButton\"", viewer, StringComparison.Ordinal);
        Assert.Contains("SegmentedTrackStyle", viewer, StringComparison.Ordinal);
        Assert.Contains("item.Project.Name", savedTimetablesPage, StringComparison.Ordinal);
        Assert.Contains("DisplayName ?? Record.Name", displayModels, StringComparison.Ordinal);
        Assert.Contains("ShowRoomAdditionalInfo { get; set; } = true", settings, StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectPreparationAndValidationUseTheRequestedActions()
    {
        var projectInfo = ReadAppFile("Views", "Pages", "ProjectInfoPage.xaml");
        var readiness = ReadAppFile("Views", "Pages", "ProjectReadinessPage.xaml");
        var readinessCode = ReadAppFile("Views", "Pages", "ProjectReadinessPage.xaml.cs");
        var savedTimetables = ReadAppFile("Views", "Pages", "SavedTimetablePage.xaml");
        var rules = ReadAppFile("Views", "Pages", "SchedulingRulesPage.xaml");
        var issues = ReadAppFile("Views", "Pages", "ReadinessIssuesPage.xaml");
        var settings = ReadAppFile("Views", "Pages", "AutoScheduleSettingsPage.xaml");
        var viewer = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml");
        var report = ReadAppFile("Views", "Pages", "ValidationReportPage.xaml.cs");

        Assert.Contains("CancelProjectInfoButton", projectInfo, StringComparison.Ordinal);
        Assert.Contains("DepartmentTextBox\" Header=\"학과\" IsEnabled=\"False\"", projectInfo, StringComparison.Ordinal);
        Assert.Contains("Title=\"시간표 준비\"", readiness, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateProjectFromReadinessButton", readiness, StringComparison.Ordinal);
        // Readiness is now a checklist; its steps link out instead of a grid of shortcut buttons,
        // and the 자동 편성 button's enabled state is computed from the steps in code-behind.
        Assert.Contains("ReadinessChecklistPanel", readiness, StringComparison.Ordinal);
        Assert.Contains("OpenAutoScheduleSettingsButton", readiness, StringComparison.Ordinal);
        Assert.Contains("OpenAutoScheduleSettingsButton.IsEnabled = allDone;", readinessCode, StringComparison.Ordinal);
        Assert.Contains("EditProjectInfoButton", savedTimetables, StringComparison.Ordinal);
        Assert.Contains("ReturnToProjectReadinessButton", rules, StringComparison.Ordinal);
        Assert.Contains("ReturnToProjectReadinessButton", issues, StringComparison.Ordinal);
        // 생성 설정 is now one two-column form instead of two 3-up NumberBox rows,
        // and the preference conditions are titled toggle rows under 최적화 목표.
        Assert.Contains("Title=\"기본 정보 설정\"", settings, StringComparison.Ordinal);
        Assert.Contains("Title=\"최적화 목표\"", settings, StringComparison.Ordinal);
        Assert.Equal(4, settings.Split("<ToggleSwitch x:Name=\"UseSc", StringSplitOptions.None).Length - 1);
        Assert.Contains("<TextBlock Text=\"학년\"", viewer, StringComparison.Ordinal);
        Assert.Contains("SelectMany(BuildTimetableRows)", report, StringComparison.Ordinal);
        Assert.Contains("row.TimetableId == activeTimetableId", report, StringComparison.Ordinal);
        Assert.Contains("UnfinalizeSelectedSavedTimetable", report, StringComparison.Ordinal);
        Assert.Contains("FinalizedTimetableCollectionButton", ReadAppFile("Views", "Pages", "ProjectListPage.xaml"), StringComparison.Ordinal);
        Assert.Contains("new FinalizedTimetableCollectionRequest()", ReadAppFile("Views", "Pages", "ProjectListPage.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void SchedulingRulesUsesCatalog()
    {
        var page = ReadAppFile("Views", "Pages", "SchedulingRulesPage.xaml.cs");

        Assert.Contains("SchedulingRuleCatalog.Create()", page, StringComparison.Ordinal);
        Assert.DoesNotContain("SchedulerDisplayText.BuildRules", page, StringComparison.Ordinal);
    }

    [Fact]
    public void NavigationCoreFlowHasNoDeadEnd()
    {
        var registry = ReadAppFile("Navigation", "AppRouteRegistry.cs");
        var intents = ReadAppFile("Views", "Pages", "NavigationIntent.cs");
        var setup = ReadAppFile("Views", "Pages", "NewProjectSetupPage.xaml.cs");
        Assert.Contains("AppRoute.SavedTimetable", setup, StringComparison.Ordinal);
        Assert.Contains("AppRoute.ExcelImport", intents, StringComparison.Ordinal);
        Assert.Contains("AppRoute.SolutionPreview", ReadAppFile("Views", "Pages", "AutoScheduleProgressPage.xaml.cs"), StringComparison.Ordinal);
        Assert.Contains("OpenValidationReportButton_Click", ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml.cs"), StringComparison.Ordinal);
        Assert.Contains("AppRoute.Export", intents, StringComparison.Ordinal);
        Assert.Contains("AppRoute.ManualEdit", intents, StringComparison.Ordinal);

        foreach (var route in new[] { "CourseManagement", "ExcelImport", "SolutionPreview", "ValidationReport", "Export", "ManualEdit" })
            Assert.Contains($"AppRoute.{route}", registry, StringComparison.Ordinal);
    }

    [Fact]
    public void StatefulFlowPagesAreNotSidebarShortcuts()
    {
        var sidebar = ReadAppFile("Controls", "AppSidebar.xaml");

        Assert.DoesNotContain("schedule.progress", sidebar, StringComparison.Ordinal);
        Assert.DoesNotContain("schedule.failure", sidebar, StringComparison.Ordinal);
        Assert.DoesNotContain("schedule.preview", sidebar, StringComparison.Ordinal);
        Assert.DoesNotContain("timetable.manual", sidebar, StringComparison.Ordinal);
        Assert.DoesNotContain("timetable.export", sidebar, StringComparison.Ordinal);
    }

    [Fact]
    public void FinalizedCollectionIsReadOnlyAndDoesNotLeakIntoNewProjects()
    {
        var context = ReadAppFile("Services", "SchedulerAppContext.cs");
        var projectList = ReadAppFile("Views", "Pages", "ProjectListPage.xaml.cs");
        var projectListXaml = ReadAppFile("Views", "Pages", "ProjectListPage.xaml");
        var savedList = ReadAppFile("Views", "Pages", "SavedTimetablePage.xaml.cs");
        var viewer = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml.cs");
        var shell = ReadAppFile("Views", "ShellPage.xaml.cs");

        Assert.Contains("BeginFinalizedTimetableCollection", context, StringComparison.Ordinal);
        Assert.Contains("EndFinalizedTimetableCollection();", context, StringComparison.Ordinal);
        Assert.Contains("_context.EndFinalizedTimetableCollection();", projectList, StringComparison.Ordinal);
        Assert.Contains("_context.BeginFinalizedTimetableCollection();", projectList, StringComparison.Ordinal);
        Assert.True(projectListXaml.IndexOf("FinalizedTimetableCollectionButton", StringComparison.Ordinal)
                    < projectListXaml.IndexOf("CreateProjectButton", StringComparison.Ordinal));
        Assert.Contains("_isFinalizedCollection = _context.IsFinalizedTimetableCollectionActive", savedList, StringComparison.Ordinal);
        Assert.Contains("ViewerEditButton.IsEnabled = !isFinalizedCollection", viewer, StringComparison.Ordinal);
        Assert.Contains("OpenValidationReportButton.IsEnabled = !isFinalizedCollection", viewer, StringComparison.Ordinal);
        Assert.Contains("ViewerChangeHistoryButton.IsEnabled = !isFinalizedCollection", viewer, StringComparison.Ordinal);
        Assert.Contains("IsFinalizedTimetableCollectionActive", shell, StringComparison.Ordinal);
        Assert.Contains("AppRoute.SavedTimetable or AppRoute.TimetableViewer or AppRoute.Export", shell, StringComparison.Ordinal);
        Assert.Contains("PreviewExportButton.IsEnabled = !_context.IsFinalizedTimetableCollectionActive", ReadAppFile("Views", "Pages", "ExportPage.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void FinalizedCollectionDoesNotReuseItsTimetableListForRegularProjects()
    {
        var navigation = ReadAppFile("Services", "NavigationService.cs");
        var shell = ReadAppFile("Views", "ShellPage.xaml.cs");
        var breadcrumb = ReadAppFile("Controls", "AppBreadcrumb.xaml.cs");
        var savedList = ReadAppFile("Views", "Pages", "SavedTimetablePage.xaml.cs");

        Assert.Contains("includeFinalizedTimetableCollection: route.Key != AppRoute.SavedTimetable", navigation, StringComparison.Ordinal);
        Assert.Contains("entry.Parameter is not FinalizedTimetableCollectionRequest", navigation, StringComparison.Ordinal);
        Assert.Contains("과거 시간표 모아보기", shell, StringComparison.Ordinal);
        Assert.Contains("과거 시간표 모아보기", breadcrumb, StringComparison.Ordinal);
        // The 현재 프로젝트 caption is gone; the page title carries the collection instead,
        // and the breadcrumb above already carries the project name.
        Assert.DoesNotContain("현재 프로젝트", savedList, StringComparison.Ordinal);
        Assert.Contains("SavedTimetablePageHeader.Title = _isFinalizedCollection ? \"과거 시간표 모아보기\"", savedList, StringComparison.Ordinal);
    }

    [Fact]
    public void FinalizedCollectionBreadcrumbReopensTheCollectionRequest()
    {
        var breadcrumb = ReadAppFile("Controls", "AppBreadcrumb.xaml.cs");
        var navigation = ReadAppFile("Services", "NavigationService.cs");
        var setup = ReadAppFile("Views", "Pages", "NewProjectSetupPage.xaml.cs");

        Assert.Contains("context.BeginFinalizedTimetableCollection();", breadcrumb, StringComparison.Ordinal);
        Assert.Contains("new FinalizedTimetableCollectionRequest()", breadcrumb, StringComparison.Ordinal);
        Assert.Contains("!resetProjectListSelection && parameter is null", navigation, StringComparison.Ordinal);
        Assert.Contains("SuggestAvailableProjectName", setup, StringComparison.Ordinal);
        Assert.DoesNotContain("SuggestAvailableProjectName(projectName)", setup, StringComparison.Ordinal);
    }

    [Fact]
    public void WorkflowInputAndViewerControlsFollowTheirPageContext()
    {
        var viewer = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml.cs");
        var rules = ReadAppFile("Views", "Pages", "SchedulingRulesPage.xaml.cs");
        var issues = ReadAppFile("Views", "Pages", "ReadinessIssuesPage.xaml.cs");
        var course = ReadAppFile("Views", "Pages", "CourseManagementPage.xaml.cs");
        var professor = ReadAppFile("Views", "Pages", "ProfessorManagementPage.xaml.cs");
        var room = ReadAppFile("Views", "Pages", "RoomManagementPage.xaml.cs");
        var roomXaml = ReadAppFile("Views", "Pages", "RoomManagementPage.xaml");
        var sidebar = ReadAppFile("Controls", "AppSidebar.xaml.cs");
        var shell = ReadAppFile("Views", "ShellPage.xaml.cs");
        var titleBar = ReadAppFile("Controls", "AppTitleBar.xaml");
        var stepIndicator = ReadAppFile("Controls", "StepIndicator.xaml.cs");

        Assert.Contains("ViewerGradeFilterPanel.Visibility = _viewerMode == TimetableViewerMode.Grade", viewer, StringComparison.Ordinal);
        Assert.Contains("ReturnToProjectReadinessButton.Visibility = _context.IsTimetableCreationWorkflowActive", rules, StringComparison.Ordinal);
        Assert.Contains("CompleteInputButton.Visibility = _context.IsTimetableCreationWorkflowActive", course, StringComparison.Ordinal);
        Assert.Contains("CompleteInputButton.Visibility = _context.IsTimetableCreationWorkflowActive", professor, StringComparison.Ordinal);
        Assert.Contains("CompleteInputButton.Visibility = _context.IsTimetableCreationWorkflowActive", room, StringComparison.Ordinal);
        Assert.Contains("isVisible && showDataNavigation", sidebar, StringComparison.Ordinal);
        Assert.Contains("SchedulingRulesNavigationButton", sidebar, StringComparison.Ordinal);
        Assert.Contains("ReturnToProjectReadinessButton.Visibility = _context.IsTimetableCreationWorkflowActive", issues, StringComparison.Ordinal);
        Assert.Contains("var showDataNavigation = !isFinalizedCollection", shell, StringComparison.Ordinal);
        Assert.Contains("&& !context.IsTimetableCreationWorkflowActive", shell, StringComparison.Ordinal);
        Assert.Contains("|| AppBackPolicy.IsSchedulingDataRoute(routeKey)", shell, StringComparison.Ordinal);
        Assert.DoesNotContain("RoomAvailabilityMatrix", roomXaml, StringComparison.Ordinal);
        Assert.DoesNotContain("SaveRoomAvailabilityButton", roomXaml, StringComparison.Ordinal);
        // The steps take the filler column instead of covering the whole bar, and the
        // breadcrumb stands down while they are on screen.
        Assert.Contains("x:Name=\"TitleWorkflowSteps\" Grid.Column=\"3\"", titleBar, StringComparison.Ordinal);
        Assert.DoesNotContain("Grid.ColumnSpan=\"7\"", titleBar, StringComparison.Ordinal);
        Assert.Contains(
            "context.IsTimetableCreationWorkflowActive",
            ReadAppFile("Controls", "AppBreadcrumb.xaml.cs"),
            StringComparison.Ordinal);
        Assert.Contains("AccentLimeSoftBrush", stepIndicator, StringComparison.Ordinal);
    }

    [Fact]
    public void RequestedActionLayoutAndCandidateScoreArePresent()
    {
        var setup = ReadAppFile("Views", "Pages", "NewProjectSetupPage.xaml");
        var preview = ReadAppFile("Views", "Pages", "SolutionPreviewPage.xaml.cs");
        var previewMarkup = ReadAppFile("Views", "Pages", "SolutionPreviewPage.xaml");
        var manual = ReadAppFile("Views", "Pages", "ManualEditPage.xaml");

        Assert.DoesNotContain("CancelSetupButton", setup, StringComparison.Ordinal);
        Assert.Contains("PreviousSetupButton", setup, StringComparison.Ordinal);
        Assert.Contains("SolutionTotalScoreBadge", previewMarkup, StringComparison.Ordinal);
        Assert.Contains("SolutionTotalScoreBadge.Value = $\"총점 {selected.Score.Total:0.###}\"", preview, StringComparison.Ordinal);
        Assert.True(manual.IndexOf("ManualUndoButton", StringComparison.Ordinal)
            < manual.IndexOf("ManualUnifiedViewButton", StringComparison.Ordinal));
        Assert.True(manual.IndexOf("ManualRedoButton", StringComparison.Ordinal)
            < manual.IndexOf("ManualUnifiedViewButton", StringComparison.Ordinal));
        Assert.Contains("ManualUndoButton\" IsEnabled=\"False\"", manual, StringComparison.Ordinal);
        Assert.Contains("ManualRedoButton\" IsEnabled=\"False\"", manual, StringComparison.Ordinal);
        Assert.Contains("UpdateUndoRedoButtons();", ReadAppFile("Views", "Pages", "ManualEditPage.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void AutomaticSchedulingUsesTheSingleListManualCrossLayout()
    {
        var settings = ReadAppFile("Views", "Pages", "AutoScheduleSettingsPage.xaml");
        var settingsCode = ReadAppFile("Views", "Pages", "AutoScheduleSettingsPage.xaml.cs");

        Assert.Contains("ManualCrossCourseListView", settings, StringComparison.Ordinal);
        Assert.Contains("SelectionMode=\"Multiple\"", settings, StringComparison.Ordinal);
        Assert.Contains("ScrollViewer.VerticalScrollBarVisibility=\"Auto\"", settings, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding CourseName}\"", settings, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding BlockDisplay}\"", settings, StringComparison.Ordinal);
        Assert.Contains("IsMultiSelectCheckBoxEnabled=\"False\"", settings, StringComparison.Ordinal);
        Assert.Contains("Visibility=\"{Binding CheckmarkVisibility}\"", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("ManualCrossFirstCourseListView", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("ManualCrossSecondCourseListView", settings, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"SettingsInspector\"", settings, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"ManualCrossPanel\"", settings, StringComparison.Ordinal);
        Assert.Contains("BuildManualCrossCourseListItem", settingsCode, StringComparison.Ordinal);
        Assert.Contains("ValidatePair(selectedCourseIds[0], option.BaseId)", settingsCode, StringComparison.Ordinal);
        Assert.Contains("GetCourseOptions", settingsCode, StringComparison.Ordinal);
        Assert.Contains("IsHitTestVisible\" Value=\"{Binding IsEnabled}", settings, StringComparison.Ordinal);
        Assert.Contains("RetainEligibleManualCrossCourseIds", settingsCode, StringComparison.Ordinal);
        Assert.Contains("SelectedEnabledManualCrossCourseIds", settingsCode, StringComparison.Ordinal);
    }

    [Fact]
    public void AutomaticSchedulingSettingsBindsProjectInputBeforeLoadingControls()
    {
        var settings = ReadAppFile("Views", "Pages", "AutoScheduleSettingsPage.xaml.cs");
        var navigation = settings.IndexOf("protected override void OnNavigatedTo", StringComparison.Ordinal);
        var projectInput = settings.IndexOf("_context.Input.UseProjectWorkspace();", navigation, StringComparison.Ordinal);
        var loadControls = settings.IndexOf("LoadControlsFromInput();", navigation, StringComparison.Ordinal);

        Assert.True(navigation >= 0 && projectInput > navigation && loadControls > projectInput);
    }

    [Fact]
    public void NewProjectDraftReturnsFromProjectListAndDuplicateSelectionCanExitToTheList()
    {
        var context = ReadAppFile("Services", "SchedulerAppContext.cs");
        var setup = ReadAppFile("Views", "Pages", "NewProjectSetupPage.xaml.cs");
        var projectList = ReadAppFile("Views", "Pages", "ProjectListPage.xaml.cs");
        var projectListXaml = ReadAppFile("Views", "Pages", "ProjectListPage.xaml");

        Assert.Contains("NewProjectSetupDraft? NewProjectDraft", context, StringComparison.Ordinal);
        Assert.Contains("SaveNewProjectDraft", context, StringComparison.Ordinal);
        Assert.Contains("RestoreDraft(draft)", setup, StringComparison.Ordinal);
        Assert.Contains("_projectNameEditedByUser = draft.ProjectNameEditedByUser", setup, StringComparison.Ordinal);
        Assert.Contains("SaveDraft()", setup, StringComparison.Ordinal);
        Assert.Contains("draft?.Request", projectList, StringComparison.Ordinal);
        Assert.Contains("NavigateReplacingCurrent(AppRoute.ProjectList)", projectList, StringComparison.Ordinal);
        Assert.Contains("Content=\"전체 프로젝트 목록\"", projectListXaml, StringComparison.Ordinal);
    }

    [Fact]
    public void InputManagementActionsReflectEditingAndUnsavedState()
    {
        var room = ReadAppFile("Views", "Pages", "RoomManagementPage.xaml.cs");
        var roomXaml = ReadAppFile("Views", "Pages", "RoomManagementPage.xaml");
        var professorXaml = ReadAppFile("Views", "Pages", "ProfessorManagementPage.xaml");
        var course = ReadAppFile("Views", "Pages", "CourseManagementPage.xaml.cs");
        var shell = ReadAppFile("Views", "ShellPage.xaml");

        Assert.Contains("UpdateRoomInfoSaveState", room, StringComparison.Ordinal);
        Assert.Contains("SaveRoomInfoButton\" Content=\"기본 정보 저장\" Style=\"{StaticResource PrimaryButtonStyle}\"", roomXaml, StringComparison.Ordinal);
        Assert.Contains("SaveProfessorPreferencesButton\" Content=\"불가능 시간 저장\" Style=\"{StaticResource PrimaryButtonStyle}\"", professorXaml, StringComparison.Ordinal);
        Assert.Contains("force: true", course, StringComparison.Ordinal);
        // Reference footer: one wide primary action beside a narrow secondary.
        Assert.Contains("Content = \"변경사항 저장\"", course, StringComparison.Ordinal);
        Assert.Contains("Content = \"취소\", Style = (Style)Application.Current.Resources[\"OutlineButtonStyle\"]", course, StringComparison.Ordinal);
        Assert.Contains("Style = (Style)Application.Current.Resources[\"PrimaryButtonStyle\"]", course, StringComparison.Ordinal);
        Assert.Contains("if (!item.IsEditing)", course, StringComparison.Ordinal);
        Assert.DoesNotContain("AppStatusBar", shell, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadinessRulesAndProfessorPreferencesUseBoundedInteractiveState()
    {
        var dataPanel = ReadAppFile("Controls", "DataPanel.xaml");
        var readiness = ReadAppFile("Views", "Pages", "ReadinessIssuesPage.xaml");
        var rules = ReadAppFile("Views", "Pages", "SchedulingRulesPage.xaml");
        var settings = ReadAppFile("Views", "Pages", "AutoScheduleSettingsPage.xaml");
        var preview = ReadAppFile("Views", "Pages", "SolutionPreviewPage.xaml.cs");
        var professor = ReadAppFile("Views", "Pages", "ProfessorManagementPage.xaml.cs");
        var matrix = ReadAppFile("Controls", "ProfessorPreferenceMatrix.xaml.cs");

        Assert.Contains("<RowDefinition Height=\"*\" />", dataPanel, StringComparison.Ordinal);
        Assert.Contains("ScrollViewer.VerticalScrollBarVisibility=\"Auto\"", readiness, StringComparison.Ordinal);
        Assert.Contains("ScrollViewer.VerticalScrollBarVisibility=\"Auto\"", rules, StringComparison.Ordinal);
        Assert.DoesNotContain("RecheckSchedulingDataButton", settings, StringComparison.Ordinal);
        Assert.Contains("SolutionPreviewGrid.FitRowsToAvailableHeight = true", preview, StringComparison.Ordinal);
        Assert.Contains("ProfessorPreferenceMatrixControl.HasChanges", professor, StringComparison.Ordinal);
        Assert.Contains("ProfessorAvailableBrush", matrix, StringComparison.Ordinal);
        Assert.DoesNotContain("ProfessorPreferredBrush", matrix, StringComparison.Ordinal);
        Assert.DoesNotContain("ProfessorDiscouragedBrush", matrix, StringComparison.Ordinal);
        Assert.Contains("ProfessorUnavailableBrush", matrix, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidationReportPrioritizesTheCurrentlyViewedTimetable()
    {
        var report = ReadAppFile("Views", "Pages", "ValidationReportPage.xaml.cs");

        Assert.Contains("var activeTimetable = _context.SelectSavedTimetable(_context.CurrentTimetableId)", report, StringComparison.Ordinal);
        Assert.True(
            report.IndexOf("FilteredValidationIssues.FirstOrDefault(row => row.TimetableId == activeTimetableId)", StringComparison.Ordinal)
            < report.IndexOf("FilteredValidationIssues.FirstOrDefault(row => row.Id == previous)", StringComparison.Ordinal));
    }

    [Fact]
    public void WorkspaceReloadPreservesTheSelectedClonedTimetableId()
    {
        var context = ReadAppFile("Services", "SchedulerAppContext.cs");
        var capture = context.IndexOf("var selectedTimetableId = CurrentTimetableId;", StringComparison.Ordinal);
        var reload = context.IndexOf("Workspace.Reload();", capture, StringComparison.Ordinal);
        var restore = context.IndexOf("timetable.Id, selectedTimetableId", reload, StringComparison.Ordinal);

        Assert.True(capture >= 0);
        Assert.True(reload > capture);
        Assert.True(restore > reload);
    }

    [Fact]
    public void CreationWorkflowAndCompletionActionsUseTheExpectedDestinations()
    {
        var excel = ReadAppFile("Views", "Pages", "ExcelImportPage.xaml.cs");
        var course = ReadAppFile("Views", "Pages", "CourseManagementPage.xaml.cs");
        var professor = ReadAppFile("Views", "Pages", "ProfessorManagementPage.xaml.cs");
        var manual = ReadAppFile("Views", "Pages", "ManualEditPage.xaml.cs");
        var failure = ReadAppFile("Views", "Pages", "AutoScheduleFailurePage.xaml");
        var report = ReadAppFile("Views", "Pages", "ValidationReportPage.xaml.cs");
        var export = ReadAppFile("Views", "Pages", "ExportPage.xaml.cs");

        Assert.Contains("_returnToSavedTimetableList ? AppRoute.SavedTimetable : AppRoute.ProjectReadiness", excel, StringComparison.Ordinal);
        Assert.Contains("_returnToReadiness || _context.IsTimetableCreationWorkflowActive", course, StringComparison.Ordinal);
        Assert.Contains("_returnToReadiness || _context.IsTimetableCreationWorkflowActive", professor, StringComparison.Ordinal);
        Assert.Contains("_context.EndTimetableCreationWorkflow();", manual, StringComparison.Ordinal);
        Assert.Contains("NavigationService.Instance.Navigate(AppRoute.SavedTimetable);", manual, StringComparison.Ordinal);
        Assert.DoesNotContain("GoToReadinessIssuesButton", failure, StringComparison.Ordinal);
        Assert.DoesNotContain("GoToInputManagementButton", failure, StringComparison.Ordinal);
        Assert.Contains("ValidationReportHeader.Title = activeTimetable?.Name", report, StringComparison.Ordinal);
        Assert.DoesNotContain("RuleCode = \"VALID\"", report, StringComparison.Ordinal);
        Assert.Contains("await Launcher.LaunchFileAsync(file);", export, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadinessPageRefreshesCurrentInputAndDeletionDialogsDescribeCleanup()
    {
        var readiness = ReadAppFile("Views", "Pages", "ReadinessIssuesPage.xaml.cs");
        var display = ReadAppFile("Services", "SchedulerDisplayModels.cs");
        var professor = ReadAppFile("Views", "Pages", "ProfessorManagementPage.xaml.cs");
        var room = ReadAppFile("Views", "Pages", "RoomManagementPage.xaml.cs");
        var rules = ReadAppFile("Views", "Pages", "SchedulingRulesPage.xaml");

        Assert.Contains("RefreshWorkspace(force: true)", readiness, StringComparison.Ordinal);
        Assert.Contains("GetReadinessIssues(force: true)", readiness, StringComparison.Ordinal);
        Assert.Contains("BuildDiagnosticReadinessIssue", display, StringComparison.Ordinal);
        Assert.Contains("팀티칭 연결", professor, StringComparison.Ordinal);
        Assert.Contains("고정 강의실 연결", room, StringComparison.Ordinal);
        Assert.DoesNotContain("<StackPanel Spacing=\"{StaticResource Space12}\">", rules, StringComparison.Ordinal);
    }

    [Fact]
    public void TimetableViewerRefreshesRenamedTitleAndHidesAnEmptyFilteredGrid()
    {
        var viewer = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml.cs");
        var pageHeader = ReadAppFile("Controls", "PageHeader.xaml.cs");

        Assert.Contains("_currentTimetable = renamed;", viewer, StringComparison.Ordinal);
        Assert.Contains("ViewerPageHeader.Title = record.Name;", viewer, StringComparison.Ordinal);
        Assert.Contains("ViewerTimetableGrid.Visibility = hasVisibleAssignments ? Visibility.Visible : Visibility.Collapsed;", viewer, StringComparison.Ordinal);
        Assert.Contains("ViewerEmptyResultText.Visibility = hasVisibleAssignments ? Visibility.Collapsed : Visibility.Visible;", viewer, StringComparison.Ordinal);
        Assert.Contains("nameof(Title), typeof(string), typeof(PageHeader)", pageHeader, StringComparison.Ordinal);
    }

    [Fact]
    public void SharedTimetableGridContainsAVisibleGradeLegend()
    {
        var grid = ReadAppFile("Controls", "RealTimetableGrid.xaml");
        var gridCode = ReadAppFile("Controls", "RealTimetableGrid.xaml.cs");

        Assert.Contains("x:Name=\"GradeLegendPanel\"", grid, StringComparison.Ordinal);
        Assert.Contains("RenderGradeLegend();", gridCode, StringComparison.Ordinal);
        Assert.Contains("model.Cells.Select(cell => cell.Grade)", gridCode, StringComparison.Ordinal);
    }

    [Fact]
    public void TimetableViewerDetailToggleControlsTheSharedGrid()
    {
        var viewer = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml");
        var viewerCode = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml.cs");

        Assert.Contains("x:Name=\"ViewerAssignmentDetailsToggle\"", viewer, StringComparison.Ordinal);
        Assert.Contains("Text=\"상세 정보 보기\"", viewer, StringComparison.Ordinal);
        Assert.Contains("ViewerTimetableGrid.ShowAssignmentDetails = ViewerAssignmentDetailsToggle.IsOn;", viewerCode, StringComparison.Ordinal);
    }

    [Fact]
    public void DarkThemeDefinesReadableButtonStatesAndConflictSurfaces()
    {
        var colors = ReadAppFile("Styles", "Colors.xaml");
        var buttons = ReadAppFile("Styles", "Buttons.xaml");
        var conflictDialog = ReadAppFile("Services", "WinUiConflictDialogService.cs");

        Assert.Equal(2, colors.Split("x:Key=\"ButtonForegroundPointerOver\"", StringSplitOptions.None).Length - 1);
        Assert.Equal(2, colors.Split("x:Key=\"ButtonForegroundDisabled\"", StringSplitOptions.None).Length - 1);
        Assert.Contains("<Setter Property=\"Foreground\" Value=\"{ThemeResource InkBrush}\" />", buttons, StringComparison.Ordinal);
        Assert.Contains("x:Key=\"AccentButtonTextStyle\"", buttons, StringComparison.Ordinal);
        Assert.Contains("ThemeBrushes.Get(themeSource, \"BorderBrush\")", conflictDialog, StringComparison.Ordinal);
        Assert.Contains("ThemeBrushes.Get(themeSource, \"InkBrush\")", conflictDialog, StringComparison.Ordinal);
        Assert.Contains("ThemeBrushes.Get(themeSource, \"InkSecondaryBrush\")", conflictDialog, StringComparison.Ordinal);
        Assert.DoesNotContain("0xFF, 0xF8, 0xF8", conflictDialog, StringComparison.Ordinal);
    }

    [Fact]
    public void ViewerExcelExportButtonNavigatesToTheExportPageAndUsesDarkAccentColor()
    {
        var navigationIntent = ReadAppFile("Views", "Pages", "NavigationIntent.cs");
        var colors = ReadAppFile("Styles", "Colors.xaml");

        Assert.Contains("[\"ExportViewerExcelButton\"] = AppRoute.Export", navigationIntent, StringComparison.Ordinal);
        Assert.Contains("<SolidColorBrush x:Key=\"AccentLimeBrush\" Color=\"#A7BE5D\" />", colors, StringComparison.Ordinal);
    }

    [Fact]
    public void ViewerExcelExportButtonUsesDarkTextNormallyAndWhiteTextOnHover()
    {
        var viewer = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml");
        var viewerCode = ReadAppFile("Views", "Pages", "TimetableViewerPage.xaml.cs");
        var colors = ReadAppFile("Styles", "Colors.xaml");

        Assert.Contains("Foreground=\"{ThemeResource InkOnAccentBrush}\"", viewer, StringComparison.Ordinal);
        Assert.Contains("PointerEntered=\"ExportViewerExcelButton_PointerEntered\"", viewer, StringComparison.Ordinal);
        Assert.Contains("SetViewerExportButtonContentForeground(new SolidColorBrush(Microsoft.UI.Colors.White))", viewerCode, StringComparison.Ordinal);
        Assert.Contains("AccentButtonForegroundPointerOver\" Color=\"#FFFFFF\"", colors, StringComparison.Ordinal);
    }

    [Fact]
    public void ManualBlockEditorUsesCollapsibleStorageAndReadOnlyInspectorFlow()
    {
        var page = ReadAppFile("Views", "Pages", "ManualEditPage.xaml");
        var codeBehind = ReadAppFile("Views", "Pages", "ManualEditPage.xaml.cs");
        var viewModelPath = Path.Combine(RepositoryRoot(), "Shared", "TimetableScheduler.ViewModel", "Pages", "ManualEditViewModel.cs");
        var viewModel = File.ReadAllText(viewModelPath);

        Assert.Contains("Grid.Column=\"1\"", page, StringComparison.Ordinal);
        Assert.Contains("Header=\"블럭 보관함\"", page, StringComparison.Ordinal);
        Assert.Contains("Header=\"속성\"", page, StringComparison.Ordinal);
        Assert.Contains("HorizontalContentAlignment=\"Stretch\"", page, StringComparison.Ordinal);
        Assert.Contains("ManualToolOverlayTransform", page, StringComparison.Ordinal);
        Assert.Contains("Content=\"새로운 블럭 만들기\"", page, StringComparison.Ordinal);
        Assert.Contains("Content = \"해당 블럭만 변경\"", codeBehind, StringComparison.Ordinal);
        Assert.Contains("Content = \"교과목 전체 변경\"", codeBehind, StringComparison.Ordinal);
        Assert.Contains("ApplyBlockEditorToWholeCourse()", viewModel, StringComparison.Ordinal);
        Assert.Contains("GetStagedCardHeight(item.RowSpan)", codeBehind, StringComparison.Ordinal);
        Assert.Contains("AnimateManualToolOverlay(show: true)", codeBehind, StringComparison.Ordinal);
    }

    private static string ReadAppFile(params string[] parts) => File.ReadAllText(AppPath(parts));

    private static string AppPath(params string[] parts) => Path.Combine(RepositoryRoot(), "TimetableScheduler", Path.Combine(parts));

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "TimetableScheduler")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Repository root was not found.");
    }
}
