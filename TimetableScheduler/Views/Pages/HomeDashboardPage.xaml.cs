using System.Collections.ObjectModel;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class HomeDashboardPage : Page, INotifyPropertyChanged
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();

    public ObservableCollection<DashboardTimetableItem> RecentTimetables { get; } = new();
    public ObservableCollection<DashboardActivityItem> PriorityIssues { get; } = new();
    public ObservableCollection<DashboardActivityItem> RecentHistoryEntries { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CurrentProjectName { get; private set; } = "DB 시간표 작업공간";
    public string CurrentProjectContext { get; private set; } = "로컬 DB 기준";
    public string CurrentProjectDescription { get; private set; } = "";
    public string CurrentProjectStatusText { get; private set; } = "준비됨";
    public double CurrentProjectProgress { get; private set; }
    public string CurrentProjectProgressText { get; private set; } = "0%";
    public string ActiveProjectCountText { get; private set; } = "1";
    public string ReviewProjectCountText { get; private set; } = "0";
    public string CompletedTimetableCountText { get; private set; } = "0";
    public string CurrentIssueCountText { get; private set; } = "오류 0 · 경고 0";
    public string CourseCountText { get; private set; } = "0개";
    public string ProfessorCountText { get; private set; } = "0명";
    public string RoomCountText { get; private set; } = "0개";
    public string RuleCountText { get; private set; } = "0개";
    public string NextTaskText { get; private set; } = "DB 입력 상태를 확인하세요.";
    private string _primaryRoute = AppRoute.ExcelImport;

    public HomeDashboardPage()
    {
        InitializeComponent();
        SizeChanged += (_, args) => ApplyResponsiveLayout(args.NewSize.Width);
        UpdateDashboard();
    }

    private void ApplyResponsiveLayout(double width)
    {
        var narrow = width < 900;
        HeaderActionColumn.Width = narrow ? new GridLength(0) : GridLength.Auto;
        Grid.SetRow(HeaderActions, narrow ? 1 : 0);
        Grid.SetColumn(HeaderActions, narrow ? 0 : 1);
        HeaderActions.HorizontalAlignment = narrow ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        HeaderActions.Margin = narrow ? new Thickness(0, 12, 0, 0) : new Thickness(0);
        MetricColumn3.Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        MetricColumn4.Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetRow(CompletedTimetableMetric, narrow ? 1 : 0);
        Grid.SetColumn(CompletedTimetableMetric, narrow ? 0 : 2);
        Grid.SetRow(IssueMetric, narrow ? 1 : 0);
        Grid.SetColumn(IssueMetric, narrow ? 1 : 3);

        var wide = width >= 1050;
        DashboardRightColumn.Width = wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Grid.SetRow(RightDashboardPanel, wide ? 0 : 1);
        Grid.SetColumn(RightDashboardPanel, wide ? 1 : 0);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        UpdateDashboard();
    }

    private void UpdateDashboard()
    {
        var workspace = _context.Workspace;
        var issues = _context.GetReadinessIssues();
        var blockingCount = issues.Count(issue => issue.BlocksSave);
        var warningCount = issues.Count(issue => !issue.BlocksSave && issue.RuleCode != "READY");
        var hasCoreData = workspace.Courses.Count > 0 && workspace.Professors.Count > 0 && workspace.Rooms.Count > 0;

        CurrentProjectName = "DB 시간표 작업공간";
        CurrentProjectContext = "로컬 SQLite DB · 자동 편성 데이터";
        CurrentProjectDescription =
            $"교과목 {workspace.Courses.Count}개, 교수 {workspace.Professors.Count}명, 강의실 {workspace.Rooms.Count}개를 DB에서 읽었습니다.";
        CurrentProjectStatusText = blockingCount > 0 ? "확인 필요" : "준비됨";
        var completedInputGroups = new[]
        {
            workspace.Courses.Count > 0,
            workspace.Professors.Count > 0,
            workspace.Rooms.Count > 0,
        }.Count(value => value);
        CurrentProjectProgress = completedInputGroups / 3d * 100d;
        CurrentProjectProgressText = $"{CurrentProjectProgress:0}%";
        ActiveProjectCountText = workspace.Courses.Count.ToString();
        ReviewProjectCountText = workspace.Professors.Count.ToString();
        CompletedTimetableCountText = workspace.Rooms.Count.ToString();
        CurrentIssueCountText = $"오류 {blockingCount} · 경고 {warningCount}";
        CourseCountText = $"{workspace.Courses.Count}개";
        ProfessorCountText = $"{workspace.Professors.Count}명";
        RoomCountText = $"{workspace.Rooms.Count}개";
        RuleCountText = $"{SchedulerDisplayText.BuildRules(_context).Count}개";
        NextTaskText = GetNextTask(hasCoreData, blockingCount, workspace.SavedTimetables.Count);

        RecentTimetables.Clear();
        foreach (var timetable in workspace.SavedTimetables.OrderByDescending(item => item.CreatedAt).Take(3))
            RecentTimetables.Add(new DashboardTimetableItem(timetable));

        PriorityIssues.Clear();
        foreach (var issue in issues.Where(issue => issue.BlocksSave).Take(5))
            PriorityIssues.Add(new DashboardActivityItem(issue.Title, $"{issue.RuleCode}\n{issue.Description}"));

        RecentHistoryEntries.Clear();
        foreach (var timetable in workspace.SavedTimetables.OrderByDescending(item => item.CreatedAt).Take(5))
            RecentHistoryEntries.Add(new DashboardActivityItem("저장 시간표", $"{timetable.Name}\n{timetable.CreatedAt:MM-dd HH:mm}"));

        TimetableEmptyState.Visibility = RecentTimetables.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        RecentTimetablesListView.Visibility = RecentTimetables.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        StartSchedulingButton.IsEnabled = hasCoreData && blockingCount == 0;
        ToolTipService.SetToolTip(StartSchedulingButton, StartSchedulingButton.IsEnabled
            ? "자동 편성 설정을 엽니다."
            : "교과목, 교수, 강의실을 준비하고 준비 오류를 해결한 뒤 자동 편성을 시작할 수 있습니다.");
        ConfigurePrimaryAction(hasCoreData, blockingCount, _context.Results.Solutions.Count, workspace.SavedTimetables.Count);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        Bindings.Update();
    }

    private static string GetNextTask(bool hasCoreData, int blockingCount, int savedTimetableCount)
    {
        if (!hasCoreData)
            return "교과목, 교수, 강의실 데이터를 먼저 DB에 입력하거나 Excel에서 가져오세요.";
        if (blockingCount > 0)
            return $"생성 전 차단 오류 {blockingCount}건을 준비 상태 화면에서 확인하세요.";
        if (savedTimetableCount == 0)
            return "입력 데이터가 준비되었습니다. 자동 편성 설정에서 시간표를 생성하세요.";
        return "저장된 시간표를 조회하거나 새 후보를 다시 생성할 수 있습니다.";
    }

    private void ConfigurePrimaryAction(bool hasCoreData, int blockingCount, int solutionCount, int savedCount)
    {
        if (!hasCoreData)
        {
            _primaryRoute = AppRoute.ExcelImport;
            NewProjectButton.Content = "Excel에서 데이터 가져오기";
            OpenSavedTimetableButton.Content = "직접 데이터 입력";
            OpenSavedTimetableButton.Visibility = Visibility.Visible;
            return;
        }

        if (blockingCount > 0)
        {
            _primaryRoute = AppRoute.ReadinessIssues;
            NewProjectButton.Content = "준비 문제 확인";
            OpenSavedTimetableButton.Content = "편성 데이터 수정";
            OpenSavedTimetableButton.Visibility = Visibility.Visible;
            return;
        }

        if (solutionCount > 0)
        {
            _primaryRoute = AppRoute.SolutionComparison;
            NewProjectButton.Content = "후보 비교";
            OpenSavedTimetableButton.Content = "새로 자동 편성";
            OpenSavedTimetableButton.Visibility = Visibility.Visible;
            return;
        }

        if (savedCount > 0)
        {
            _primaryRoute = AppRoute.TimetableViewer;
            NewProjectButton.Content = "최근 시간표 열기";
            OpenSavedTimetableButton.Content = "저장 시간표 목록";
            OpenSavedTimetableButton.Visibility = Visibility.Visible;
            return;
        }

        _primaryRoute = AppRoute.AutoScheduleSettings;
        NewProjectButton.Content = "자동 편성 시작";
        OpenSavedTimetableButton.Visibility = Visibility.Collapsed;
    }

    private void NewProjectButton_Click(object sender, RoutedEventArgs e) =>
        NavigationService.Instance.Navigate(_primaryRoute);

    private void OpenSavedTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        var route = _primaryRoute switch
        {
            AppRoute.ExcelImport => AppRoute.CourseManagement,
            AppRoute.ReadinessIssues => AppRoute.CourseManagement,
            AppRoute.SolutionComparison => AppRoute.AutoScheduleSettings,
            _ => AppRoute.SavedTimetable
        };
        NavigationService.Instance.Navigate(route);
    }

    private void NavigateButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string routeKey })
            NavigationService.Instance.Navigate(routeKey);
    }

    private void OpenTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string timetableId })
            _context.SelectSavedTimetable(timetableId);

        NavigationService.Instance.Navigate(AppRoute.SavedTimetable);
    }
}

public sealed class DashboardTimetableItem
{
    public DashboardTimetableItem(SavedTimetableRecord timetable)
    {
        Id = timetable.Id;
        Name = timetable.Name;
        Status = "저장됨";
        Summary = $"수업 {timetable.Assignments.Count} · Cross {timetable.ManualCrossLinks?.Count ?? 0} · {timetable.CreatedAt:yyyy-MM-dd HH:mm}";
    }

    public string Id { get; }
    public string Name { get; }
    public string Status { get; }
    public string Summary { get; }
}

public sealed class DashboardActivityItem
{
    public DashboardActivityItem(string title, string summary)
    {
        Title = title;
        Summary = summary;
    }

    public string Title { get; }
    public string Summary { get; }
}
