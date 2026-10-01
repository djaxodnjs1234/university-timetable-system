using System.IO;
using System.Runtime.CompilerServices;

namespace TimetableScheduler.Wpf.Tests;

public class WinUiNavigationAndLayoutContractTests
{
    [Fact]
    public void TimetableViewer_IgnoresFilterEventsUntilPageInitializationCompletes()
    {
        var source = ReadWinUiFile("Views", "Pages", "TimetableViewerPage.xaml.cs");
        var handlerStart = source.IndexOf(
            "private void ViewerFilterComboBox_SelectionChanged",
            StringComparison.Ordinal);
        Assert.True(handlerStart >= 0);

        var nextMethodStart = source.IndexOf(
            "private void ViewerZoomInButton_Click",
            handlerStart,
            StringComparison.Ordinal);
        Assert.True(nextMethodStart > handlerStart);

        var handler = source[handlerStart..nextMethodStart];

        var readinessGuard = handler.IndexOf("if (!_isPageReady)", StringComparison.Ordinal);
        var filterButtonUpdate = handler.IndexOf("UpdateViewerFilterButton();", StringComparison.Ordinal);

        Assert.True(readinessGuard >= 0 && readinessGuard < filterButtonUpdate);
        Assert.Contains("return;", handler[readinessGuard..filterButtonUpdate]);
    }

    [Fact]
    public void ValidationReport_OnlyLoadsCurrentTimetableRows()
    {
        var source = ReadWinUiFile("Views", "Pages", "ValidationReportPage.xaml.cs");

        Assert.Contains("var currentTimetableId = _context.CurrentTimetableId;", source);
        Assert.Contains("Where(timetable => string.Equals(timetable.Id, currentTimetableId, StringComparison.Ordinal))", source);
    }

    [Fact]
    public void Sidebar_UsesSeparatedGroupsAndFlatFullWidthButtons()
    {
        var sidebar = ReadWinUiFile("Controls", "AppSidebar.xaml");
        var navigation = ReadWinUiFile("Styles", "Navigation.xaml");

        Assert.Contains("<StackPanel Spacing=\"{StaticResource Space8}\">", sidebar);
        Assert.Contains("x:Name=\"TimetableNavigationSection\"", sidebar);
        Assert.Contains("x:Name=\"DataNavigationSection\"", sidebar);
        Assert.Contains("Style=\"{StaticResource SidebarSectionLabelStyle}\"", sidebar);
        Assert.Contains("<Setter Property=\"HorizontalAlignment\" Value=\"Stretch\" />", navigation);
        Assert.Contains("<Setter Property=\"CornerRadius\" Value=\"{StaticResource RadiusInput}\" />", navigation);
        Assert.Contains("<Setter Property=\"Shadow\" Value=\"{x:Null}\" />", navigation);
        Assert.Contains("<Setter Property=\"MinHeight\" Value=\"40\" />", navigation);
        Assert.Contains("Padding=\"0\"", sidebar);

        var codeBehind = ReadWinUiFile("Controls", "AppSidebar.xaml.cs");
        Assert.Contains("TimetableNavigationSection.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;", codeBehind);
        Assert.Contains("DataNavigationSection.Visibility = isVisible && showDataNavigation", codeBehind);
    }

    [Fact]
    public void AutoScheduleSettings_LeavesBottomSpaceAfterActions()
    {
        var xaml = ReadWinUiFile("Views", "Pages", "AutoScheduleSettingsPage.xaml");

        Assert.Contains("HorizontalAlignment=\"Right\" Spacing=\"{StaticResource Space12}\" Margin=\"0,0,0,12\"", xaml);
    }

    [Fact]
    public void FirstEntry_OpensSchoolAndContactDialogOverShell()
    {
        var mainWindow = ReadWinUiFile("MainWindow.xaml.cs");
        var dialog = ReadWinUiFile("Dialogs", "SchoolOnboardingDialog.xaml");

        Assert.Contains("SchoolOnboardingSettings.IsCompleted", mainWindow);
        Assert.Contains("RootFrame.Navigate(typeof(ShellPage));", mainWindow);
        Assert.Contains("RootFrame.Loaded += RootFrame_Loaded;", mainWindow);
        Assert.DoesNotContain("RootFrame.Navigated += RootFrame_Navigated;", mainWindow);
        Assert.Contains("new SchoolOnboardingDialog", mainWindow);
        Assert.Contains("PrimaryButtonText=\"입력 완료\"", dialog);
        Assert.Contains("SecondaryButtonText=\"다음에 입력\"", dialog);
        Assert.Contains("담당자명", dialog);
    }

    [Fact]
    public void SchoolOnboarding_OpensBundledListAndRequiresSelection()
    {
        var dialog = ReadWinUiFile("Dialogs", "SchoolOnboardingDialog.xaml");
        var codeBehind = ReadWinUiFile("Dialogs", "SchoolOnboardingDialog.xaml.cs");

        Assert.Contains("GotFocus=\"OnSchoolNameGotFocus\"", dialog);
        Assert.Contains("MaxSuggestionListHeight=\"320\"", dialog);
        Assert.Contains("UpdateSchoolSuggestions(SchoolNameInput.Text);", codeBehind);
        Assert.Contains("? KoreanSchoolNames", codeBehind);
        Assert.Contains("SchoolNameInput.IsSuggestionListOpen = true;", codeBehind);
        Assert.Contains("_selectedSchoolName = null;", codeBehind);
        Assert.Contains("_selectedSchoolName = schoolName;", codeBehind);
        Assert.Contains("!string.Equals(schoolName, _selectedSchoolName, StringComparison.Ordinal)", codeBehind);
        Assert.Contains("학교 목록에서 학교를 선택하세요.", codeBehind);
    }

    [Fact]
    public void TimetableCreationWorkflow_UsesDeclaredParentForBackSidebarAndCancel()
    {
        var navigationService = ReadWinUiFile("Services", "NavigationService.cs");
        var shell = ReadWinUiFile("Views", "ShellPage.xaml.cs");
        var navigationIntent = ReadWinUiFile("Views", "Pages", "NavigationIntent.cs");

        Assert.Contains("NavigateExitingTimetableCreationWorkflow", navigationService);
        Assert.Contains("GoBackExitingTimetableCreationWorkflow", navigationService);
        Assert.Contains("context.EndTimetableCreationWorkflow();", navigationService);
        Assert.Contains("if (!navigated && wasActive)", navigationService);
        Assert.Contains("context.BeginTimetableCreationWorkflow();", navigationService);
        Assert.Contains("NavigationService.Instance.NavigateExitingTimetableCreationWorkflow(routeKey);", shell);
        Assert.Contains("preserveCreationWorkflow", shell);
        Assert.Contains("AppBackPolicy.IsCreationFlowRoute(parentRoute)", shell);
        Assert.Contains("NavigationService.Instance.NavigateToParent(parentRoute, preserveCreationWorkflow);", shell);
        Assert.Contains("NavigationService.Instance.GoBackExitingTimetableCreationWorkflow();", shell);
        Assert.Contains("AppBackPolicy.IsCreationFlowRoute(backRoute)", navigationIntent);
        Assert.Contains("NavigationService.Instance.NavigateToParent(backRoute, preserveCreationWorkflow);", navigationIntent);
        // 취소 버튼의 특례 분기는 사라졌습니다. BackFallbackRoutes 항목은 그대로 남습니다.
        Assert.DoesNotContain("name == \"CancelAutoScheduleSettingsButton\"", navigationIntent);
    }

    [Fact]
    public void ShellButtonsAreFlatAndSidebarShowsOnboardingSchoolName()
    {
        var buttons = ReadWinUiFile("Styles", "Buttons.xaml");
        var navigation = ReadWinUiFile("Styles", "Navigation.xaml");
        var titleBar = ReadWinUiFile("Controls", "AppTitleBar.xaml");
        var sidebar = ReadWinUiFile("Controls", "AppSidebar.xaml");
        var sidebarCode = ReadWinUiFile("Controls", "AppSidebar.xaml.cs");

        Assert.Contains("담당: {contactPersonName}", sidebarCode);

        Assert.Contains("x:Key=\"HeaderIconButtonStyle\"", buttons);
        Assert.Contains("<Setter Property=\"BorderThickness\" Value=\"0\" />", buttons);
        Assert.Contains("<Setter Property=\"BorderThickness\" Value=\"0\" />", navigation);
        Assert.Contains("Style=\"{StaticResource HeaderIconButtonStyle}\"", titleBar);
        Assert.DoesNotContain("2026-1학기 · 컴퓨터공학과 · 작성 중", sidebar);
        Assert.Contains("var schoolName = SchoolOnboardingSettings.SchoolName;", sidebarCode);
        Assert.Contains("\ud559\uad50: {schoolName}", sidebarCode);
    }

    [Fact]
    public void DataNavigationAppearsOnNonCreationDataRoutesAndRequestedHeaderButtonsAreLarger()
    {
        var shell = ReadWinUiFile("Views", "ShellPage.xaml.cs");
        var titleBar = ReadWinUiFile("Controls", "AppTitleBar.xaml");
        var breadcrumb = ReadWinUiFile("Controls", "AppBreadcrumb.xaml");

        Assert.Contains("var showDataNavigation = !isFinalizedCollection", shell);
        Assert.Contains("!context.IsTimetableCreationWorkflowActive", shell);
        Assert.Contains("AppBackPolicy.IsSchedulingDataRoute(routeKey)", shell);
        Assert.Equal(4, titleBar.Split("Width=\"40\" Height=\"40\"", StringSplitOptions.None).Length - 1);
        Assert.Contains("x:Name=\"AllProjectsButton\" Content=\"전체 프로젝트\" Style=\"{StaticResource GhostButtonStyle}\" FontSize=\"16\"", breadcrumb);
        Assert.Contains("x:Name=\"CurrentProjectButton\" Style=\"{StaticResource GhostButtonStyle}\" FontSize=\"16\"", breadcrumb);
        Assert.Contains("BorderThickness=\"0\" Shadow=\"{x:Null}\"", breadcrumb);
    }

    [Fact]
    public void ProjectFiltersSidebarBackIconAndAppFontFollowRequestedLayout()
    {
        var projectList = ReadWinUiFile("Views", "Pages", "ProjectListPage.xaml");
        var sidebar = ReadWinUiFile("Controls", "AppSidebar.xaml");
        var navigation = ReadWinUiFile("Styles", "Navigation.xaml");
        var titleBar = ReadWinUiFile("Controls", "AppTitleBar.xaml");
        var typography = ReadWinUiFile("Styles", "Typography.xaml");
        var mainWindow = ReadWinUiFile("MainWindow.xaml");

        var panelStart = projectList.IndexOf("<c:DataPanel Title=\"프로젝트 목록\"", StringComparison.Ordinal);
        var filterStart = projectList.IndexOf("x:Name=\"ProjectSearchBox\"", StringComparison.Ordinal);
        Assert.True(panelStart >= 0 && filterStart > panelStart);
        Assert.Contains("x:Name=\"ProjectListView\" Grid.Row=\"2\"", projectList);
        Assert.Contains("Padding=\"0,4,0,16\"", sidebar);
        Assert.Contains("Background=\"{ThemeResource SurfaceBrush}\"", sidebar);
        Assert.Contains("<Setter Property=\"Padding\" Value=\"12,8\" />", navigation);
        Assert.Contains("<FontIcon Glyph=\"&#xE72B;\"", titleBar);
        // The font file is registered by AppFonts at startup and referenced by family name:
        // a font-file URI does not resolve in an unpackaged WinUI 3 app.
        // The ms-appx file URI is what DirectWrite actually resolves; a GDI-registered family
        // name renders identically to a nonexistent one, so the registration was removed.
        const string pretendard = "ms-appx:///Assets/Fonts/Pretendard-Regular.otf#Pretendard";
        Assert.Contains($"<FontFamily x:Key=\"AppFontFamily\">{pretendard}</FontFamily>", typography);
        Assert.Contains($"<FontFamily x:Key=\"ContentControlThemeFontFamily\">{pretendard}</FontFamily>", typography);
        Assert.Throws<FileNotFoundException>(() => ReadWinUiFile("Services", "AppFonts.cs"));
        Assert.DoesNotContain("AppFonts", ReadWinUiFile("App.xaml.cs"));
        // Keyed styles replace the implicit one, so each has to carry the font through BasedOn.
        Assert.Contains("x:Key=\"AppTextBaseStyle\"", typography);
        Assert.Equal(
            typography.Split("TargetType=\"TextBlock\"", StringSplitOptions.None).Length - 1,
            typography.Split("BasedOn=\"{StaticResource AppTextBaseStyle}\"", StringSplitOptions.None).Length);
        Assert.Contains("<Style TargetType=\"Page\">", typography);
        Assert.Contains("<Setter Property=\"FontFamily\" Value=\"{StaticResource AppFontFamily}\" />", typography);
        Assert.DoesNotContain("FontFamily=\"{StaticResource AppFontFamily}\"", mainWindow);
    }

    [Fact]
    public void CompactProjectFiltersAndHeaderSidebarAlignmentAreConsistent()
    {
        var projectList = ReadWinUiFile("Views", "Pages", "ProjectListPage.xaml");
        var buttons = ReadWinUiFile("Styles", "Buttons.xaml");
        var titleBar = ReadWinUiFile("Controls", "AppTitleBar.xaml");
        var sidebar = ReadWinUiFile("Controls", "AppSidebar.xaml");
        var sidebarCode = ReadWinUiFile("Controls", "AppSidebar.xaml.cs");
        var navigation = ReadWinUiFile("Styles", "Navigation.xaml");

        Assert.Contains("<Grid.ColumnDefinitions><ColumnDefinition Width=\"*\" /><ColumnDefinition Width=\"*\" /></Grid.ColumnDefinitions>", projectList);
        Assert.Contains("x:Name=\"ProjectSearchBox\"", projectList);
        Assert.Contains("x:Name=\"ProjectYearFilterComboBox\"", projectList);
        Assert.Contains("x:Name=\"ProjectSemesterFilterComboBox\"", projectList);
        Assert.Contains("x:Key=\"HeaderIconButtonStyle\"", buttons);
        // Buttons are rounded rectangles now; the pill radius is only for badges. The radius
        // scale collapsed to four values, so buttons share the input radius.
        Assert.Contains("<Setter Property=\"CornerRadius\" Value=\"{StaticResource RadiusInput}\" />", buttons);
        Assert.DoesNotContain("<Setter Property=\"CornerRadius\" Value=\"{StaticResource RadiusPill}\" />", buttons);
        Assert.DoesNotContain("RadiusButton", buttons);
        // Icon sizes come from the three-step scale rather than a literal.
        Assert.Equal(4, titleBar.Split("FontSize=\"{StaticResource IconSizeInline}\"", StringSplitOptions.None).Length - 1);
        Assert.Contains("x:Name=\"BrandMark\"", sidebar);
        Assert.Contains("<Setter Property=\"Margin\" Value=\"24,14,24,6\" />", navigation);
        Assert.Contains("HorizontalAlignment.Center", sidebarCode);
        Assert.Contains("new Thickness(0, 9, 0, 9)", sidebarCode);
        Assert.Contains("<Setter Property=\"Padding\" Value=\"12,8\" />", navigation);
    }

    [Fact]
    public void FilterLabelsCompactDescriptionsBreadcrumbAndTimetableTitlesAreReadable()
    {
        var projectList = ReadWinUiFile("Views", "Pages", "ProjectListPage.xaml");
        var sidebar = ReadWinUiFile("Controls", "AppSidebar.xaml.cs");
        var breadcrumb = ReadWinUiFile("Controls", "AppBreadcrumb.xaml");
        var savedTimetables = ReadWinUiFile("Views", "Pages", "SavedTimetablePage.xaml");

        Assert.Contains("RowSpacing=\"{StaticResource Space8}\" Margin=\"0,-8,0,0\"", projectList);
        Assert.DoesNotContain("<AutoSuggestBox.Header>", projectList);
        Assert.DoesNotContain("<ComboBox.Header>", projectList);
        Assert.Contains("BrandPanel.Visibility = Visibility.Visible;", sidebar);
        Assert.Contains("ProjectSectionText.Visibility = descriptionVisibility;", sidebar);
        Assert.Contains("TimetableSectionText.Visibility = !IsCompact", sidebar);
        // Five sidebar groups became three: TIMETABLE folded into PLANNING, SYSTEM into SUPPORT.
        var sidebarXamlSections = ReadWinUiFile("Controls", "AppSidebar.xaml");
        Assert.Contains("Text=\"PLANNING\"", sidebarXamlSections);
        Assert.Contains("Text=\"SUPPORT\"", sidebarXamlSections);
        Assert.DoesNotContain("Text=\"TIMETABLE\"", sidebarXamlSections);
        Assert.DoesNotContain("Text=\"SYSTEM\"", sidebarXamlSections);
        Assert.Contains("SettingsSectionText.Visibility = descriptionVisibility;", sidebar);
        Assert.DoesNotContain("SupportSectionText", sidebar);
        Assert.Equal(5, breadcrumb.Split("FontSize=\"16\"", StringSplitOptions.None).Length - 1);
        Assert.Contains("Style=\"{StaticResource TablePrimaryTextStyle}\" VerticalAlignment=\"Center\"", savedTimetables);
        // A saved-timetable row is one line now - name and status badge - so the stacked panel
        // that held the created and quality lines under it is gone.
        Assert.Contains("Orientation=\"Horizontal\" Spacing=\"{StaticResource Space8}\" VerticalAlignment=\"Center\"", savedTimetables);
        Assert.DoesNotContain("CreatedLine", savedTimetables);
        Assert.DoesNotContain("QualityLine", savedTimetables);
    }

    [Fact]
    public void ListSpacingSidebarFootprintAndZoomIconsFollowRequestedAlignment()
    {
        var projectList = ReadWinUiFile("Views", "Pages", "ProjectListPage.xaml");
        var sidebarXaml = ReadWinUiFile("Controls", "AppSidebar.xaml");
        var sidebarCode = ReadWinUiFile("Controls", "AppSidebar.xaml.cs");
        var dataPanel = ReadWinUiFile("Controls", "DataPanel.xaml");
        var dataPanelCode = ReadWinUiFile("Controls", "DataPanel.xaml.cs");
        var savedTimetables = ReadWinUiFile("Views", "Pages", "SavedTimetablePage.xaml");
        var viewer = ReadWinUiFile("Views", "Pages", "TimetableViewerPage.xaml");
        var manualEdit = ReadWinUiFile("Views", "Pages", "ManualEditPage.xaml");

        Assert.Contains("RowSpacing=\"{StaticResource Space8}\" Margin=\"0,0,0,12\"", projectList);
        Assert.Contains("x:Name=\"BrandPanel\" Height=\"Auto\"", sidebarXaml);
        Assert.Contains("x:Name=\"BrandMark\"", sidebarXaml);
        Assert.Contains("Padding=\"{StaticResource CardPadding}\"", sidebarXaml);
        Assert.Contains("new Thickness(12, 8, 12, 8)", sidebarCode);
        Assert.Contains("HeaderTextVerticalAlignment, Mode=OneWay", dataPanel);
        Assert.Contains("HeaderTextVerticalAlignmentProperty", dataPanelCode);
        Assert.Contains("x:Name=\"SavedTimetableListPanel\"", savedTimetables);
        // The list card now owns its own padded top section instead of a negative-margin grid.
        Assert.Contains("Margin=\"16,16,16,12\"", savedTimetables);
        Assert.Contains("x:Name=\"ViewerZoomOutButton\"", viewer);
        Assert.Contains("Glyph=\"&#xE738;\" FontSize=\"{StaticResource IconSizeToolbar}\"", viewer);
        Assert.Contains("Glyph=\"&#xE710;\" FontSize=\"{StaticResource IconSizeToolbar}\"", viewer);
        Assert.Contains("x:Name=\"ManualZoomOutButton\"", manualEdit);
        Assert.Contains("Glyph=\"&#xE738;\" FontSize=\"{StaticResource IconSizeToolbar}\"", manualEdit);
        Assert.Contains("Glyph=\"&#xE710;\" FontSize=\"{StaticResource IconSizeToolbar}\"", manualEdit);
    }

    [Fact]
    public void DuplicateAndExcelProjectFlowsUseCurrentSelectionAndSkipImportPage()
    {
        var projectList = ReadWinUiFile("Views", "Pages", "ProjectListPage.xaml.cs");
        var setup = ReadWinUiFile("Views", "Pages", "NewProjectSetupPage.xaml.cs");

        Assert.Contains("ProjectListView.SelectedItem as ProjectTimetableItem ?? _selectedDuplicateSource", projectList);
        Assert.Contains("ShowError(\"복제할 원본 프로젝트를 선택하세요.\")", projectList);
        Assert.Contains("_context.Workspace.ApplyExcelImport(excelImportPreview!)", setup);
        Assert.Contains("NavigationService.Instance.NavigateReplacingCurrent(AppRoute.SavedTimetable);", setup);
        Assert.DoesNotContain("new ExcelImportRequest(excelFilePath!)", setup);
    }

    [Fact]
    public void RequestedTimetableAndInputCopyIsApplied()
    {
        var routes = ReadWinUiFile("Navigation", "AppRouteRegistry.cs");
        var savedXaml = ReadWinUiFile("Views", "Pages", "SavedTimetablePage.xaml");
        var savedCode = ReadWinUiFile("Views", "Pages", "SavedTimetablePage.xaml.cs");
        var projectInfo = ReadWinUiFile("Views", "Pages", "ProjectInfoPage.xaml.cs");
        var course = ReadWinUiFile("Views", "Pages", "CourseManagementPage.xaml.cs");
        var professorPage = ReadWinUiFile("Views", "Pages", "ProfessorManagementPage.xaml");
        var professorMatrix = ReadWinUiFile("Controls", "ProfessorPreferenceMatrix.xaml");

        Assert.Contains("\"전체 시간표\", \"시간표\", \"홈 > 시간표 > 전체 시간표\"", routes);
        Assert.Contains("Title=\"전체 시간표\"", savedXaml);
        // The project name is the breadcrumb's job now, not a caption under the page title.
        Assert.DoesNotContain("현재 프로젝트", savedCode);
        Assert.Contains("NavigationService.Instance.Navigate(AppRoute.SavedTimetable);", projectInfo);
        Assert.DoesNotContain("SectionTitle(\"교과목 상세\")", course);
        Assert.Contains("BuildSectionCountPanel(item)", course);
        Assert.Contains("BuildBasicPanel(item, rep)", course);
        Assert.Contains("BuildOperationPanel(item)", course);
        Assert.DoesNotContain("Excel 가져오기 항목은", professorPage);
        Assert.Contains("상태: 가능 · 불가", professorMatrix);
        Assert.DoesNotContain("선호는 배치 우선", professorMatrix);
    }

    [Fact]
    public void CourseAndRoomDetailsFollowRequestedEditors()
    {
        var courseXaml = ReadWinUiFile("Views", "Pages", "CourseManagementPage.xaml");
        var courseCode = ReadWinUiFile("Views", "Pages", "CourseManagementPage.xaml.cs");
        var roomXaml = ReadWinUiFile("Views", "Pages", "RoomManagementPage.xaml");
        var roomCode = ReadWinUiFile("Views", "Pages", "RoomManagementPage.xaml.cs");

        Assert.Contains("SectionTitle(\"대표 교수\")", courseCode);
        Assert.Contains("BuildRepresentativeProfessorEditor(item.Sections[0])", courseCode);
        Assert.Contains("Header = \"고급 기능 · 분반별 교수 지정\"", courseCode);
        Assert.Contains("!isSchoolFixed && !isRepresentativeSection", courseCode);
        Assert.DoesNotContain("Text = \"수강 인원\"", courseCode);
        Assert.DoesNotContain("ExpectedEnrollment", courseCode);
        Assert.DoesNotContain("Description=\"WPF처럼 같은 교과목", courseXaml);

        Assert.Contains("x:Name=\"RoomIsLabToggle\"", roomXaml);
        Assert.DoesNotContain("RoomTypeComboBox", roomXaml);
        Assert.DoesNotContain("장비 정보", roomXaml);
        Assert.DoesNotContain("RoomEquipmentInfoText", roomCode);
        Assert.Contains("item.Room.IsLab = RoomIsLabToggle.IsOn;", roomCode);
        Assert.DoesNotContain("Description=\"Excel 가져오기 항목은", roomXaml);
    }

    [Fact]
    public void SlopUiAudit_UsesReadableMutedTextAndMeaningfulStateIndicators()
    {
        var colors = ReadWinUiFile("Styles", "Colors.xaml");
        var spacing = ReadWinUiFile("Styles", "Spacing.xaml");
        var buttons = ReadWinUiFile("Styles", "Buttons.xaml");
        var import = ReadWinUiFile("Views", "Pages", "ExcelImportPage.xaml");
        var importCode = ReadWinUiFile("Views", "Pages", "ExcelImportPage.xaml.cs");
        var export = ReadWinUiFile("Views", "Pages", "ExportPage.xaml");
        var exportCode = ReadWinUiFile("Views", "Pages", "ExportPage.xaml.cs");
        var help = ReadWinUiFile("Views", "Pages", "HelpPage.xaml");
        var failure = ReadWinUiFile("Views", "Pages", "AutoScheduleFailurePage.xaml");
        var progress = ReadWinUiFile("Views", "Pages", "AutoScheduleProgressPage.xaml");
        var settings = ReadWinUiFile("Views", "Pages", "AutoScheduleSettingsPage.xaml");

        Assert.Contains("x:Key=\"InkMutedBrush\" Color=\"#657062\"", colors);
        Assert.Contains("x:Key=\"InkMutedBrush\" Color=\"#858E82\"", colors);
        Assert.Contains("x:Key=\"RadiusCircle36\"", spacing);
        Assert.Contains("x:Key=\"RadiusCircle20\"", spacing);
        Assert.Contains("x:Key=\"FinalizedCollectionButtonStyle\"", buttons);
        Assert.Contains("Value=\"{ThemeResource SurfaceSubtleBrush}\"", buttons);
        Assert.DoesNotContain("InfoBrush", buttons[buttons.IndexOf("FinalizedCollectionButtonStyle", StringComparison.Ordinal)..]);

        Assert.Contains("x:Name=\"ExcelPreviewCounts\"", import);
        Assert.DoesNotContain("ExcelCourseCountBadge", import);
        Assert.Contains("ExcelCourseCountText.Text", importCode);
        Assert.Contains("x:Name=\"ExportAssignmentCountText\"", export);
        Assert.Contains("x:Name=\"ExportFileFormatText\"", export);
        Assert.DoesNotContain("ExportStatusBadge", export);
        Assert.Contains("ExportFileFormatText.Text", exportCode);

        Assert.DoesNotContain("Windows App SDK", help);
        Assert.DoesNotContain("데이터베이스 v1.0", help);
        Assert.Contains("수정한 뒤 시간표 후보 생성을 다시 실행하세요.", failure);
        Assert.Contains("생성 상태와 남은 시간을 확인하세요.", progress);
        Assert.Contains("자동 편성에 사용할 기준을 확인하고 설정하세요.", settings);
    }

    private static string ReadWinUiFile(params string[] relativeParts)
    {
        foreach (var start in new[]
                 {
                     AppContext.BaseDirectory,
                     Directory.GetCurrentDirectory(),
                     Path.GetDirectoryName(GetSourceFilePath()) ?? ""
                 })
        {
            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                var parts = new[] { directory.FullName, "TimetableScheduler" }.Concat(relativeParts).ToArray();
                var candidate = Path.Combine(parts);
                if (File.Exists(candidate))
                    return File.ReadAllText(candidate);

                directory = directory.Parent;
            }
        }

        throw new FileNotFoundException($"Could not find WinUI file: {Path.Combine(relativeParts)}");
    }

    private static string GetSourceFilePath([CallerFilePath] string sourceFile = "") => sourceFile;
}
