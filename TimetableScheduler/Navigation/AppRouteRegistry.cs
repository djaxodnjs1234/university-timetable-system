using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Views.Pages;

namespace TimetableScheduler.Navigation;

public static class AppRouteRegistry
{
    private static readonly IReadOnlyList<AppRouteDefinition> RouteDefinitions =
    [
        new(AppRoute.Home, typeof(HomeDashboardPage), "홈", "홈", "2026-1학기 · 컴퓨터공학과", AppRoute.Home),
        new(AppRoute.ProjectList, typeof(ProjectListPage), "전체 프로젝트", "프로젝트", "홈 > 프로젝트 > 전체 프로젝트", AppRoute.ProjectList),
        new(AppRoute.NewProjectMethod, typeof(NewProjectMethodPage), "새 프로젝트", "프로젝트", "홈 > 프로젝트 > 새 프로젝트", AppRoute.NewProjectMethod),
        new(AppRoute.NewProjectSetup, typeof(NewProjectSetupPage), "새 프로젝트 기본 정보", "프로젝트", "홈 > 프로젝트 > 새 프로젝트 > 기본 정보", AppRoute.NewProjectMethod),
        new(AppRoute.ProjectReadiness, typeof(ProjectReadinessPage), "프로젝트 준비 개요", "프로젝트", "홈 > 프로젝트 > 프로젝트 준비 개요", AppRoute.ProjectReadiness),
        new(AppRoute.ProjectInfo, typeof(ProjectInfoPage), "프로젝트 기본 정보", "프로젝트", "홈 > 프로젝트 > 프로젝트 기본 정보", AppRoute.ProjectInfo),

        new(AppRoute.CourseManagement, typeof(CourseManagementPage), "교과목·분반 관리", "편성 데이터", "홈 > 편성 데이터 > 교과목·분반 관리", AppRoute.CourseManagement),
        new(AppRoute.ProfessorManagement, typeof(ProfessorManagementPage), "교수·불가시간 관리", "편성 데이터", "홈 > 편성 데이터 > 교수·불가시간 관리", AppRoute.ProfessorManagement),
        new(AppRoute.RoomManagement, typeof(RoomManagementPage), "강의실·정원 관리", "편성 데이터", "홈 > 편성 데이터 > 강의실·정원 관리", AppRoute.RoomManagement),
        new(AppRoute.SchedulingRules, typeof(SchedulingRulesPage), "편성 규칙 관리", "편성 데이터", "홈 > 편성 데이터 > 편성 규칙 관리", AppRoute.SchedulingRules),
        new(AppRoute.ExcelImport, typeof(ExcelImportPage), "Excel 가져오기", "편성 데이터", "홈 > 편성 데이터 > Excel 가져오기", AppRoute.ExcelImport),
        new(AppRoute.ReadinessIssues, typeof(ReadinessIssuesPage), "준비 상태·오류 해결", "편성 데이터", "홈 > 편성 데이터 > 준비 상태·오류 해결", AppRoute.ReadinessIssues),

        new(AppRoute.AutoScheduleSettings, typeof(AutoScheduleSettingsPage), "자동 편성 설정", "자동 편성", "홈 > 자동 편성 > 편성 설정", AppRoute.AutoScheduleSettings),
        new(AppRoute.AutoScheduleProgress, typeof(AutoScheduleProgressPage), "자동 편성 진행", "자동 편성", "홈 > 자동 편성 > 편성 진행", AppRoute.AutoScheduleProgress),
        new(AppRoute.AutoScheduleFailure, typeof(AutoScheduleFailurePage), "자동 편성 실패 진단", "자동 편성", "홈 > 자동 편성 > 생성 실패", AppRoute.AutoScheduleFailure),
        new(AppRoute.SolutionComparison, typeof(SolutionComparisonPage), "시간표 안 비교", "자동 편성", "홈 > 자동 편성 > 시간표 안 비교", AppRoute.SolutionComparison),
        new(AppRoute.SolutionPreview, typeof(SolutionPreviewPage), "시간표 안 상세 미리보기", "자동 편성", "홈 > 자동 편성 > 시간표 안 비교 > 후보 상세", AppRoute.SolutionPreview),

        new(AppRoute.SavedTimetable, typeof(SavedTimetablePage), "저장 시간표", "시간표", "홈 > 시간표 > 저장 시간표", AppRoute.SavedTimetable),
        new(AppRoute.TimetableViewer, typeof(TimetableViewerPage), "시간표 조회", "시간표", "홈 > 시간표 > 시간표 조회", AppRoute.TimetableViewer),
        new(AppRoute.ManualEdit, typeof(ManualEditPage), "수동 편집", "시간표", "홈 > 시간표 > 수동 편집", AppRoute.ManualEdit),
        new(AppRoute.ValidationReport, typeof(ValidationReportPage), "전체 검증 보고서", "시간표", "홈 > 시간표 > 전체 검증", AppRoute.ValidationReport),
        new(AppRoute.Approval, typeof(ApprovalPage), "승인·확정", "시간표", "홈 > 시간표 > 승인·확정", AppRoute.Approval),
        new(AppRoute.Export, typeof(ExportPage), "내보내기", "시간표", "홈 > 시간표 > 내보내기", AppRoute.Export),

        new(AppRoute.SemesterSettings, typeof(SemesterSettingsPage), "학기 설정", "설정", "홈 > 설정 > 학기 설정", AppRoute.SemesterSettings),
        new(AppRoute.UserManagement, typeof(UserManagementPage), "사용자·권한 관리", "설정", "홈 > 설정 > 사용자·권한 관리", AppRoute.UserManagement),
        new(AppRoute.ChangeHistory, typeof(ChangeHistoryPage), "변경 이력", "설정", "홈 > 설정 > 변경 이력", AppRoute.ChangeHistory),
        new(AppRoute.BackupRestore, typeof(BackupRestorePage), "백업·복원", "설정", "홈 > 설정 > 백업 및 복원", AppRoute.BackupRestore),
        new(AppRoute.AppSettings, typeof(AppSettingsPage), "앱 설정", "설정", "홈 > 설정 > 앱 설정", AppRoute.AppSettings),
        new(AppRoute.Help, typeof(HelpPage), "도움말", "지원", "홈 > 도움말", AppRoute.Help),
        new(AppRoute.Notices, typeof(NoticePage), "공지사항", "지원", "홈 > 지원 > 공지사항", AppRoute.Notices),
        new(AppRoute.KeyboardShortcuts, typeof(KeyboardShortcutsPage), "키보드 단축키", "지원", "홈 > 지원 > 키보드 단축키", AppRoute.KeyboardShortcuts)
    ];

    public static IReadOnlyList<AppRouteDefinition> Routes => RouteDefinitions;

    public static bool TryGetByKey(string key, out AppRouteDefinition route)
    {
        route = RouteDefinitions.FirstOrDefault(item => item.Key == key)!;
        return route is not null;
    }

    public static bool TryGetByPageType(Type pageType, out AppRouteDefinition route)
    {
        route = RouteDefinitions.FirstOrDefault(item => item.PageType == pageType)!;
        return route is not null;
    }

    public static AppRouteDefinition GetRequired(string key) =>
        TryGetByKey(key, out AppRouteDefinition route)
            ? route
            : throw new InvalidOperationException($"등록되지 않은 Route입니다: {key}");

    public static void Validate()
    {
        if (RouteDefinitions.Any(route => string.IsNullOrWhiteSpace(route.Key)))
            throw new InvalidOperationException("Route Key는 비어 있을 수 없습니다.");
        if (RouteDefinitions.GroupBy(route => route.Key).Any(group => group.Count() > 1))
            throw new InvalidOperationException("중복된 Route Key가 있습니다.");
        if (RouteDefinitions.GroupBy(route => route.PageType).Any(group => group.Count() > 1))
            throw new InvalidOperationException("중복된 PageType Route가 있습니다.");
        if (RouteDefinitions.Any(route => !typeof(Page).IsAssignableFrom(route.PageType)))
            throw new InvalidOperationException("모든 Route PageType은 Microsoft.UI.Xaml.Controls.Page를 상속해야 합니다.");
        if (RouteDefinitions.Count != 31)
            throw new InvalidOperationException("전체 사용자용 Shell Route 수는 31개여야 합니다.");
    }
}
