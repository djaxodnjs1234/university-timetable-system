using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProjectListPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isSelectingDuplicateSource;
    private ProjectTimetableItem? _selectedDuplicateSource;

    public ObservableCollection<SemesterProjectGroup> SemesterGroups { get; } = new();

    public ProjectListPage()
    {
        InitializeComponent();
        LoadProjects();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _isSelectingDuplicateSource = e.Parameter is ProjectListRequest { SelectDuplicateSource: true };
        _selectedDuplicateSource = null;
        DuplicateSourceSelectionNotice.Visibility = _isSelectingDuplicateSource ? Visibility.Visible : Visibility.Collapsed;
        CreateProjectButton.Visibility = _isSelectingDuplicateSource ? Visibility.Collapsed : Visibility.Visible;
        SelectDuplicateSourceNextButton.Visibility = _isSelectingDuplicateSource ? Visibility.Visible : Visibility.Collapsed;
        SelectDuplicateSourceNextButton.IsEnabled = false;
        _context.RefreshWorkspace();
        LoadProjects();
    }

    private void LoadProjects()
    {
        var projects = _context.Workspace.LoadProjects();
        SemesterGroups.Clear();

        foreach (var group in projects
                     .GroupBy(project => new { project.AcademicYear, project.SemesterName })
                     .OrderByDescending(group => group.Key.AcademicYear)
                     .ThenByDescending(group => SemesterOrder(group.Key.SemesterName)))
        {
            var timetables = group
                .Select(CreateProjectTimetableItem)
                .OrderByDescending(item => item.LastModifiedAt)
                .ToList();

            SemesterGroups.Add(new SemesterProjectGroup(
                group.Key.AcademicYear,
                group.Key.SemesterName,
                timetables));
        }

        ProjectEmptyState.Visibility = SemesterGroups.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private ProjectTimetableItem CreateProjectTimetableItem(ProjectRecord project)
    {
        var savedTimetables = _context.Workspace.LoadProjectTimetables(project.Id);
        var latest = savedTimetables
            .Select(timetable => new { Timetable = timetable, LastModifiedAt = GetLastModifiedAt(timetable) })
            .OrderByDescending(item => item.LastModifiedAt)
            .FirstOrDefault();
        return new ProjectTimetableItem(
            project,
            latest?.Timetable.Id,
            latest?.LastModifiedAt ?? project.CreatedAt);
    }

    private DateTime GetLastModifiedAt(SavedTimetableRecord timetable)
    {
        var latestActivity = _context.Workspace.GetSavedTimetableActivities(timetable.Id)
            .Select(activity => activity.CreatedAt)
            .DefaultIfEmpty(timetable.CreatedAt)
            .Max();
        return latestActivity > timetable.CreatedAt ? latestActivity : timetable.CreatedAt;
    }

    private static int SemesterOrder(string semesterName) => semesterName switch
    {
        "겨울학기" => 4,
        "2학기" => 3,
        "여름학기" => 2,
        "1학기" => 1,
        _ => 0
    };

    private void CreateProjectButton_Click(object sender, RoutedEventArgs e) =>
        NavigationService.Instance.Navigate(AppRoute.NewProjectMethod);

    private void TimetableListView_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (sender is not ListView { SelectedItem: ProjectTimetableItem item })
            return;

        if (_isSelectingDuplicateSource)
        {
            SelectDuplicateSource(item);
            return;
        }

        try
        {
            ProjectStatusInfoBar.IsOpen = false;
            if (!string.Equals(_context.Workspace.ActiveProjectId, item.ProjectId, StringComparison.Ordinal))
                _context.SelectProject(item.ProjectId);

            if (string.IsNullOrWhiteSpace(item.LatestTimetableId))
            {
                _context.StartNewManualTimetable();
            }
            else
            {
                var timetable = _context.Workspace.SavedTimetables
                    .FirstOrDefault(row => string.Equals(row.Id, item.LatestTimetableId, StringComparison.Ordinal));
                if (!_context.StartManualEditFromSavedTimetable(timetable))
                {
                    ShowError("선택한 시간표를 찾을 수 없습니다.");
                    return;
                }
            }

            NavigationService.Instance.Navigate(AppRoute.ManualEdit);
        }
        catch (Exception ex)
        {
            ShowError("선택한 시간표를 열 수 없습니다.", ex);
        }
    }

    private void TimetableListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSelectingDuplicateSource && sender is ListView { SelectedItem: ProjectTimetableItem item })
            SelectDuplicateSource(item);
    }

    private void SelectDuplicateSource(ProjectTimetableItem item)
    {
        _selectedDuplicateSource = item;
        SelectDuplicateSourceNextButton.IsEnabled = true;
    }

    private void SelectDuplicateSourceNextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedDuplicateSource is null)
            return;

        NavigationService.Instance.Navigate(
            AppRoute.NewProjectSetup,
            new NewProjectSetupRequest(NewProjectStartMethod.Duplicate, _selectedDuplicateSource.ProjectId));
    }

    private void ShowError(string title, Exception? exception = null)
    {
        ProjectStatusInfoBar.Title = title;
        ProjectStatusInfoBar.Message = exception?.Message ?? "목록을 새로 고친 뒤 다시 시도하세요.";
        ProjectStatusInfoBar.IsOpen = true;
    }
}

public sealed class SemesterProjectGroup
{
    public string Title { get; }
    public IReadOnlyList<ProjectTimetableItem> Timetables { get; }

    public SemesterProjectGroup(int academicYear, string semesterName, IReadOnlyList<ProjectTimetableItem> timetables)
    {
        var semester = string.IsNullOrWhiteSpace(semesterName) ? "미지정 학기" : semesterName;
        Title = $"{academicYear}년 · {semester}";
        Timetables = timetables;
    }
}

public sealed class ProjectTimetableItem
{
    public string ProjectId { get; }
    public string Name { get; }
    public string UpdatedAtDisplay { get; }
    public DateTime LastModifiedAt { get; }
    public string? LatestTimetableId { get; }

    public ProjectTimetableItem(
        ProjectRecord project,
        string? latestTimetableId,
        DateTime lastModifiedAt)
    {
        ProjectId = project.Id;
        Name = project.Name;
        LatestTimetableId = latestTimetableId;
        LastModifiedAt = lastModifiedAt;
        UpdatedAtDisplay = $"마지막 수정 {LastModifiedAt:yyyy.MM.dd HH:mm}";
    }
}
