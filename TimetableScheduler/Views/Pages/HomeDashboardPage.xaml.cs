using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Mock;
using TimetableScheduler.Mock.Models;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class HomeDashboardPage : Page, INotifyPropertyChanged
{
    public MockDataStore MockData { get; } = MockDataStore.Instance;
    public ObservableCollection<DashboardTimetableItem> RecentTimetables { get; } = new();
    public ObservableCollection<DashboardActivityItem> UnreadNotifications { get; } = new();
    public ObservableCollection<DashboardActivityItem> RecentHistoryEntries { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CurrentProjectName { get; private set; } = "현재 프로젝트가 없습니다";
    public string CurrentProjectContext { get; private set; } = "프로젝트를 선택하면 학기와 학과 정보를 표시합니다.";
    public string CurrentProjectDescription { get; private set; } = "";
    public string CurrentProjectStatusText { get; private set; } = "대기";
    public double CurrentProjectProgress { get; private set; }
    public string CurrentProjectProgressText { get; private set; } = "0%";
    public string ActiveProjectCountText { get; private set; } = "0";
    public string ReviewProjectCountText { get; private set; } = "0";
    public string CompletedTimetableCountText { get; private set; } = "0";
    public string CurrentIssueCountText { get; private set; } = "오류 0 · 경고 0";
    public string CourseCountText { get; private set; } = "0개";
    public string ProfessorCountText { get; private set; } = "0명";
    public string RoomCountText { get; private set; } = "0개";
    public string RuleCountText { get; private set; } = "0개";
    public string NextTaskText { get; private set; } = "다음 작업을 준비 중입니다.";

    public HomeDashboardPage()
    {
        InitializeComponent();
        UpdateDashboard();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        UpdateDashboard();
    }

    private void UpdateDashboard()
    {
        var project = MockData.CurrentProject;
        CurrentProjectName = project?.Name ?? "현재 프로젝트가 없습니다";
        CurrentProjectContext = project is null
            ? "프로젝트를 선택하면 학기와 학과 정보를 표시합니다."
            : $"{project.AcademicTermDisplay} · {project.Department}";
        CurrentProjectDescription = project?.Description ?? "프로젝트 정보를 확인하세요.";
        CurrentProjectStatusText = project?.Status ?? "대기";
        CurrentProjectProgress = project?.ProgressPercent ?? 0;
        CurrentProjectProgressText = $"{CurrentProjectProgress:0}%";
        ActiveProjectCountText = MockData.ActiveProjectCount.ToString();
        ReviewProjectCountText = MockData.Projects.Count(item => item.Status == "검토 중").ToString();
        CompletedTimetableCountText = MockData.Timetables.Count(item => item.Status == "확정").ToString();
        CurrentIssueCountText = project?.IssueCountDisplay ?? "오류 0 · 경고 0";
        CourseCountText = $"{MockData.Courses.Count}개";
        ProfessorCountText = $"{MockData.Professors.Count}명";
        RoomCountText = $"{MockData.Rooms.Count}개";
        RuleCountText = $"{MockData.ScheduleRules.Count}개";
        NextTaskText = GetNextTask(project);

        RecentTimetables.Clear();
        foreach (var timetable in MockData.Timetables.OrderByDescending(item => item.UpdatedAt).Take(3))
        {
            RecentTimetables.Add(new DashboardTimetableItem(timetable));
        }

        UnreadNotifications.Clear();
        foreach (var notification in MockData.Notifications.Where(item => !item.IsRead).OrderByDescending(item => item.CreatedAt).Take(5))
        {
            UnreadNotifications.Add(new DashboardActivityItem(notification.Title, $"{notification.Severity} · {notification.CreatedAt:MM-dd HH:mm}\n{notification.Description}"));
        }

        RecentHistoryEntries.Clear();
        var currentProjectId = MockData.AppState.CurrentProjectId;
        var historySource = MockData.HistoryEntries.Where(item => item.ProjectId == currentProjectId).ToList();
        var displayedHistory = historySource.Count > 0
            ? historySource.AsEnumerable()
            : MockData.HistoryEntries.AsEnumerable();
        foreach (var entry in displayedHistory.OrderByDescending(item => item.ChangedAt).Take(5))
        {
            RecentHistoryEntries.Add(new DashboardActivityItem(entry.Summary, $"{entry.Action} · {entry.ChangedAt:MM-dd HH:mm}\n{entry.TargetDisplay}"));
        }

        TimetableEmptyState.Visibility = RecentTimetables.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        RecentTimetablesListView.Visibility = RecentTimetables.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        Bindings.Update();
    }

    private static string GetNextTask(MockProject? project)
    {
        if (project is null) return "새 프로젝트를 만들고 교과목·교수·강의실 정보를 입력하세요.";
        if (project.ErrorCount > 0) return $"오류 {project.ErrorCount}건을 먼저 확인한 뒤 자동 편성을 시작하세요.";
        if (project.WarningCount > 0) return $"경고 {project.WarningCount}건을 검토하고 준비 상태를 확인하세요.";
        return "입력 데이터가 준비되었습니다. 자동 편성 설정을 검토하세요.";
    }

    private void NewProjectButton_Click(object sender, RoutedEventArgs e) => NavigationService.Instance.Navigate(AppRoute.NewProjectMethod);
    private void OpenSavedTimetableButton_Click(object sender, RoutedEventArgs e) => NavigationService.Instance.Navigate(AppRoute.SavedTimetable);
    private void NavigateButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string routeKey }) NavigationService.Instance.Navigate(routeKey);
    }

    private void OpenTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string timetableId })
        {
            MockData.SetCurrentTimetable(timetableId);
            NavigationService.Instance.Navigate(AppRoute.SavedTimetable);
        }
    }
}

public sealed class DashboardTimetableItem
{
    public DashboardTimetableItem(MockTimetable timetable)
    {
        Id = timetable.Id;
        Name = timetable.Name;
        Status = timetable.Status;
        Summary = $"오류 {timetable.ErrorCount} · 경고 {timetable.WarningCount} · {timetable.UpdatedAt:yyyy-MM-dd HH:mm}";
    }

    public string Id { get; }
    public string Name { get; }
    public string Status { get; }
    public string Summary { get; }
}

public sealed class DashboardActivityItem
{
    public DashboardActivityItem(string title, string summary) { Title = title; Summary = summary; }
    public string Title { get; }
    public string Summary { get; }
}
