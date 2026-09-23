using TimetableScheduler.Navigation;

namespace TimetableScheduler.Data.Tests;

/// <summary>
/// 상단 ← 는 이전 화면이 아니라 계층상 부모 화면으로 이동합니다. 그 계층 선언이
/// <see cref="AppBackPolicy"/> 하나에 모여 있으므로 여기서 라우트별로 직접 검증합니다.
/// </summary>
public class AppBackPolicyTests
{
    private const bool CreationFlow = true;
    private const bool Browsing = false;

    [Theory]
    // 프로젝트 생성 경로
    [InlineData(AppRoute.NewProjectMethod, AppRoute.ProjectList)]
    [InlineData(AppRoute.NewProjectSetup, AppRoute.NewProjectMethod)]
    [InlineData(AppRoute.SavedTimetable, AppRoute.ProjectList)]
    // 전체 시간표 아래
    [InlineData(AppRoute.ProjectInfo, AppRoute.SavedTimetable)]
    [InlineData(AppRoute.ProjectReadiness, AppRoute.SavedTimetable)]
    [InlineData(AppRoute.TimetableViewer, AppRoute.SavedTimetable)]
    [InlineData(AppRoute.ChangeHistory, AppRoute.SavedTimetable)]
    // 자동 편성
    [InlineData(AppRoute.AutoScheduleSettings, AppRoute.ProjectReadiness)]
    [InlineData(AppRoute.AutoScheduleProgress, AppRoute.AutoScheduleSettings)]
    [InlineData(AppRoute.AutoScheduleFailure, AppRoute.AutoScheduleSettings)]
    [InlineData(AppRoute.SolutionPreview, AppRoute.AutoScheduleSettings)]
    // 시간표 뷰어 아래
    [InlineData(AppRoute.ValidationReport, AppRoute.TimetableViewer)]
    [InlineData(AppRoute.Export, AppRoute.TimetableViewer)]
    public void ParentIsTheSameInBothEntryModes(string routeKey, string expectedParent)
    {
        Assert.Equal(expectedParent, AppBackPolicy.GetParentRoute(routeKey, CreationFlow, isFinalizedCollection: false));
        Assert.Equal(expectedParent, AppBackPolicy.GetParentRoute(routeKey, Browsing, isFinalizedCollection: false));
    }

    [Theory]
    [InlineData(AppRoute.CourseManagement)]
    [InlineData(AppRoute.ProfessorManagement)]
    [InlineData(AppRoute.RoomManagement)]
    [InlineData(AppRoute.SchedulingRules)]
    [InlineData(AppRoute.ExcelImport)]
    [InlineData(AppRoute.ReadinessIssues)]
    public void SchedulingDataRoutesFollowTheEntryMode(string routeKey)
    {
        Assert.True(AppBackPolicy.IsSchedulingDataRoute(routeKey));
        Assert.True(AppBackPolicy.IsCreationFlowRoute(routeKey));

        // 시간표 생성 중에는 시간표 준비로, 사이드바로 들어왔으면 전체 시간표로 돌아갑니다.
        Assert.Equal(AppRoute.ProjectReadiness, AppBackPolicy.GetParentRoute(routeKey, CreationFlow, isFinalizedCollection: false));
        Assert.Equal(AppRoute.SavedTimetable, AppBackPolicy.GetParentRoute(routeKey, Browsing, isFinalizedCollection: false));
    }

    [Fact]
    public void ManualEditFollowsTheEntryMode()
    {
        Assert.Equal(AppRoute.SolutionPreview, AppBackPolicy.GetParentRoute(AppRoute.ManualEdit, CreationFlow, isFinalizedCollection: false));
        Assert.Equal(AppRoute.TimetableViewer, AppBackPolicy.GetParentRoute(AppRoute.ManualEdit, Browsing, isFinalizedCollection: false));
    }

    [Theory]
    [InlineData(AppRoute.SemesterSettings)]
    [InlineData(AppRoute.BackupRestore)]
    public void SettingsRoutesReturnToProjectListOnlyInFinalizedCollection(string routeKey)
    {
        Assert.Equal(AppRoute.SavedTimetable, AppBackPolicy.GetParentRoute(routeKey, Browsing, isFinalizedCollection: false));
        Assert.Equal(AppRoute.ProjectList, AppBackPolicy.GetParentRoute(routeKey, Browsing, isFinalizedCollection: true));
    }

    [Fact]
    public void RootHasNoParentSoBackIsDisabledThere()
    {
        Assert.Null(AppBackPolicy.GetParentRoute(AppRoute.ProjectList, CreationFlow, isFinalizedCollection: false));
        Assert.Null(AppBackPolicy.GetParentRoute(AppRoute.ProjectList, Browsing, isFinalizedCollection: true));
    }

    [Theory]
    [InlineData(AppRoute.AppSettings)]
    [InlineData(AppRoute.Help)]
    public void OverlayRoutesHaveNoPlaceInTheHierarchy(string routeKey)
    {
        Assert.True(AppBackPolicy.IsOverlayRoute(routeKey));
        Assert.Null(AppBackPolicy.GetParentRoute(routeKey, CreationFlow, isFinalizedCollection: false));
        Assert.Null(AppBackPolicy.GetParentRoute(routeKey, Browsing, isFinalizedCollection: false));
    }

    [Theory]
    [InlineData(AppRoute.ProjectReadiness)]
    [InlineData(AppRoute.AutoScheduleSettings)]
    [InlineData(AppRoute.AutoScheduleProgress)]
    [InlineData(AppRoute.AutoScheduleFailure)]
    [InlineData(AppRoute.SolutionPreview)]
    [InlineData(AppRoute.ManualEdit)]
    public void CreationFlowCoversEveryStepOfTheWorkflow(string routeKey) =>
        Assert.True(AppBackPolicy.IsCreationFlowRoute(routeKey));

    [Theory]
    [InlineData(AppRoute.ProjectList)]
    [InlineData(AppRoute.SavedTimetable)]
    [InlineData(AppRoute.TimetableViewer)]
    [InlineData(AppRoute.AppSettings)]
    // 전체 시간표로 ← 하는 순간 흐름이 끝나야 하므로 이 라우트들은 흐름 밖입니다.
    public void RoutesOutsideTheWorkflowEndIt(string routeKey) =>
        Assert.False(AppBackPolicy.IsCreationFlowRoute(routeKey));

    [Fact]
    public void SiblingSidebarMovesReplaceTheCurrentEntry()
    {
        // 교과목 → 교수 → 강의실 은 부모가 같으므로 스택을 쌓지 않습니다.
        Assert.True(AppBackPolicy.IsSidebarSiblingNavigation(AppRoute.CourseManagement, AppRoute.ProfessorManagement));
        Assert.True(AppBackPolicy.IsSidebarSiblingNavigation(AppRoute.ProfessorManagement, AppRoute.RoomManagement));
        Assert.True(AppBackPolicy.IsSidebarSiblingNavigation(AppRoute.RoomManagement, AppRoute.SchedulingRules));
    }

    [Theory]
    // 부모-자식 관계이지 형제가 아닙니다.
    [InlineData(AppRoute.SavedTimetable, AppRoute.CourseManagement)]
    [InlineData(AppRoute.CourseManagement, AppRoute.SavedTimetable)]
    // 같은 화면으로의 이동, 그리고 사이드바에 없는 라우트.
    [InlineData(AppRoute.CourseManagement, AppRoute.CourseManagement)]
    [InlineData(AppRoute.ProjectReadiness, AppRoute.CourseManagement)]
    [InlineData("", AppRoute.CourseManagement)]
    public void NonSiblingMovesKeepTheirBackStackEntry(string currentRoute, string targetRoute) =>
        Assert.False(AppBackPolicy.IsSidebarSiblingNavigation(currentRoute, targetRoute));

    [Theory]
    // 오류 해결 화면에서 고치러 들어간 데이터 화면은 선언된 부모가 아니라 그 작업 화면으로 돌아갑니다.
    [InlineData(AppRoute.ReadinessIssues, AppRoute.ProfessorManagement, AppRoute.ReadinessIssues)]
    [InlineData(AppRoute.ProjectReadiness, AppRoute.ReadinessIssues, AppRoute.ProjectReadiness)]
    [InlineData(AppRoute.AutoScheduleSettings, AppRoute.ReadinessIssues, AppRoute.AutoScheduleSettings)]
    [InlineData(AppRoute.CourseManagement, AppRoute.ExcelImport, AppRoute.CourseManagement)]
    // 수동 편집과 내보내기도 진입한 화면을 기억합니다.
    [InlineData(AppRoute.SolutionPreview, AppRoute.ManualEdit, AppRoute.SolutionPreview)]
    [InlineData(AppRoute.Export, AppRoute.ManualEdit, AppRoute.TimetableViewer)]
    [InlineData(AppRoute.ManualEdit, AppRoute.Export, AppRoute.ManualEdit)]
    [InlineData(AppRoute.TimetableViewer, AppRoute.ChangeHistory, AppRoute.TimetableViewer)]
    public void ContextParentRemembersTheTaskScreenYouCameFrom(string sourceRoute, string targetRoute, string expected) =>
        Assert.Equal(expected, AppBackPolicy.GetContextParent(sourceRoute, targetRoute));

    [Theory]
    // 문맥상 부모가 없으면 선언된 계층을 그대로 씁니다.
    [InlineData(AppRoute.SavedTimetable, AppRoute.CourseManagement)]
    [InlineData(AppRoute.ProjectList, AppRoute.SavedTimetable)]
    [InlineData(AppRoute.SavedTimetable, AppRoute.ChangeHistory)]
    public void ContextParentIsNullWhenTheHierarchyAlreadyAnswers(string sourceRoute, string targetRoute) =>
        Assert.Null(AppBackPolicy.GetContextParent(sourceRoute, targetRoute));
}
