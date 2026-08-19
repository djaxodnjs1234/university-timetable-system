using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class HomeDashboardPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();

    public ObservableCollection<HomeSemesterTimetableGroup> SemesterGroups { get; } = new();

    public HomeDashboardPage()
    {
        InitializeComponent();
        SizeChanged += (_, args) => ApplyResponsiveLayout(args.NewSize.Width);
        LoadTimetables();
    }

    private void ApplyResponsiveLayout(double width)
    {
        var narrow = width < 760;
        HeaderActionColumn.Width = narrow ? new GridLength(0) : GridLength.Auto;
        Grid.SetRow(CreateTimetableButton, narrow ? 1 : 0);
        Grid.SetColumn(CreateTimetableButton, narrow ? 0 : 1);
        CreateTimetableButton.HorizontalAlignment = narrow
            ? HorizontalAlignment.Stretch
            : HorizontalAlignment.Right;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        LoadTimetables();
    }

    private void LoadTimetables()
    {
        var rows = _context.Workspace.LoadProjects()
            .SelectMany(project => _context.Workspace.LoadProjectTimetables(project.Id)
                .Select(timetable => new HomeTimetableItem(project, timetable)))
            .ToList();

        SemesterGroups.Clear();
        foreach (var group in rows
                     .GroupBy(row => new { row.AcademicYear, row.SemesterName })
                     .OrderByDescending(group => group.Key.AcademicYear)
                     .ThenByDescending(group => group.Key.SemesterName, StringComparer.CurrentCulture))
        {
            SemesterGroups.Add(new HomeSemesterTimetableGroup(
                group.Key.AcademicYear,
                group.Key.SemesterName,
                group.OrderByDescending(row => row.CreatedAt).ToList()));
        }

        TimetableEmptyState.Visibility = SemesterGroups.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void CreateTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            HomeStatusInfoBar.IsOpen = false;
            _context.StartNewManualTimetable();
            NavigationService.Instance.Navigate(AppRoute.ManualEdit);
        }
        catch (Exception ex)
        {
            ShowError("새 시간표를 만들 수 없습니다.", ex);
        }
    }

    private void EditTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: HomeTimetableItem item })
            return;

        try
        {
            HomeStatusInfoBar.IsOpen = false;
            if (!string.Equals(_context.Workspace.ActiveProjectId, item.ProjectId, StringComparison.Ordinal))
                _context.SelectProject(item.ProjectId);

            var timetable = _context.Workspace.SavedTimetables
                .FirstOrDefault(row => string.Equals(row.Id, item.TimetableId, StringComparison.Ordinal));
            if (!_context.StartManualEditFromSavedTimetable(timetable))
            {
                ShowError("선택한 시간표를 찾을 수 없습니다.");
                return;
            }

            NavigationService.Instance.Navigate(AppRoute.ManualEdit);
        }
        catch (Exception ex)
        {
            ShowError("선택한 시간표를 열 수 없습니다.", ex);
        }
    }

    private void ShowError(string message, Exception? exception = null)
    {
        HomeStatusInfoBar.Title = message;
        HomeStatusInfoBar.Message = exception?.Message ?? "시간표 목록을 새로 고친 뒤 다시 시도하세요.";
        HomeStatusInfoBar.IsOpen = true;
    }
}

public sealed class HomeSemesterTimetableGroup
{
    public string Title { get; }
    public string Description { get; }
    public string CountText { get; }
    public IReadOnlyList<HomeTimetableItem> Timetables { get; }

    public HomeSemesterTimetableGroup(
        int academicYear,
        string semesterName,
        IReadOnlyList<HomeTimetableItem> timetables)
    {
        var semester = string.IsNullOrWhiteSpace(semesterName) ? "미지정 학기" : semesterName;
        Title = $"{academicYear}년 · {semester}";
        var projectCount = timetables.Select(row => row.ProjectId).Distinct(StringComparer.Ordinal).Count();
        Description = $"프로젝트 {projectCount}개에 저장된 시간표";
        CountText = $"{timetables.Count}개";
        Timetables = timetables;
    }
}

public sealed class HomeTimetableItem
{
    public string ProjectId { get; }
    public string TimetableId { get; }
    public string Name { get; }
    public string ProjectDisplay { get; }
    public string AssignmentCountText { get; }
    public string CrossCountText { get; }
    public string UpdatedAtDisplay { get; }
    public string AccessibleName { get; }
    public int AcademicYear { get; }
    public string SemesterName { get; }
    public DateTime CreatedAt { get; }

    public HomeTimetableItem(ProjectRecord project, SavedTimetableRecord timetable)
    {
        ProjectId = project.Id;
        TimetableId = timetable.Id;
        Name = timetable.Name;
        ProjectDisplay = project.Name;
        AssignmentCountText = $"수업 {timetable.Assignments.Count}개";
        CrossCountText = $"Cross {timetable.ManualCrossLinks?.Count ?? 0}개";
        UpdatedAtDisplay = timetable.CreatedAt.ToString("yyyy.MM.dd HH:mm");
        AccessibleName = $"{timetable.Name}, {project.Name}, 수동 편집";
        AcademicYear = project.CreatedAt.Year;
        SemesterName = project.SemesterName;
        CreatedAt = timetable.CreatedAt;
    }
}
