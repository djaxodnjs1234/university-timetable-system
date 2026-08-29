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
    private bool _suppressProjectOpen;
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
        _context.EndFinalizedTimetableCollection();
        _isSelectingDuplicateSource = e.Parameter is ProjectListRequest { SelectDuplicateSource: true };
        _selectedDuplicateSource = null;
        DuplicateSourceSelectionNotice.Visibility = _isSelectingDuplicateSource ? Visibility.Visible : Visibility.Collapsed;
        CreateProjectButton.Visibility = _isSelectingDuplicateSource ? Visibility.Collapsed : Visibility.Visible;
        SelectDuplicateSourceNextButton.Visibility = _isSelectingDuplicateSource ? Visibility.Visible : Visibility.Collapsed;
        FinalizedTimetableCollectionButton.Visibility = _isSelectingDuplicateSource ? Visibility.Collapsed : Visibility.Visible;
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
            latest?.LastModifiedAt ?? project.CreatedAt,
            savedTimetables.Count);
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

    private void FinalizedTimetableCollectionButton_Click(object sender, RoutedEventArgs e)
    {
        _context.BeginFinalizedTimetableCollection();
        NavigationService.Instance.Navigate(AppRoute.SavedTimetable, new FinalizedTimetableCollectionRequest());
    }

    private void TimetableListView_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (_suppressProjectOpen)
            return;

        if (sender is not ListView { SelectedItem: ProjectTimetableItem item })
            return;

        if (_isSelectingDuplicateSource)
        {
            SelectDuplicateSource(item);
            return;
        }

        OpenProject(item);
    }

    private void TimetableListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressProjectOpen)
            return;

        if (sender is not ListView { SelectedItem: ProjectTimetableItem item })
            return;

        if (_isSelectingDuplicateSource)
            SelectDuplicateSource(item);
        else
            OpenProject(item);
    }

    private void SelectDuplicateSource(ProjectTimetableItem item)
    {
        _selectedDuplicateSource = item;
        SelectDuplicateSourceNextButton.IsEnabled = true;
    }

    private void OpenProject(ProjectTimetableItem item)
    {
        try
        {
            ProjectStatusInfoBar.IsOpen = false;
            if (!string.Equals(_context.Workspace.ActiveProjectId, item.ProjectId, StringComparison.Ordinal))
                _context.SelectProject(item.ProjectId);

            NavigationService.Instance.Navigate(AppRoute.SavedTimetable);
        }
        catch (Exception ex)
        {
            ShowError("선택한 프로젝트의 시간표 목록을 열 수 없습니다.", ex);
        }
    }

    private void SelectDuplicateSourceNextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedDuplicateSource is null)
            return;

        NavigationService.Instance.Navigate(
            AppRoute.NewProjectSetup,
            new NewProjectSetupRequest(NewProjectStartMethod.Duplicate, _selectedDuplicateSource.ProjectId));
    }

    private void DeleteProjectButton_PointerPressed(object sender, PointerRoutedEventArgs e) =>
        _suppressProjectOpen = true;

    private async void DeleteProjectButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_isSelectingDuplicateSource || sender is not FrameworkElement { DataContext: ProjectTimetableItem item })
                return;

            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "프로젝트 삭제",
                Content = new TextBlock
                {
                    Text = $"‘{item.Name}’ 프로젝트와 포함된 시간표를 모두 삭제할까요? 이 작업은 되돌릴 수 없습니다.",
                    TextWrapping = TextWrapping.WrapWholeWords,
                },
                PrimaryButtonText = "삭제",
                CloseButtonText = "취소",
                DefaultButton = ContentDialogButton.Close,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                return;

            _context.DeleteProject(item.ProjectId);
            LoadProjects();
        }
        catch (Exception ex)
        {
            ShowError("프로젝트를 삭제할 수 없습니다.", ex);
        }
        finally
        {
            _suppressProjectOpen = false;
        }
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
    public DateTime LastModifiedAt { get; }
    public string? LatestTimetableId { get; }
    public int TimetableCount { get; }
    public string TimetableCountText => $"시간표 {TimetableCount}개";

    public ProjectTimetableItem(
        ProjectRecord project,
        string? latestTimetableId,
        DateTime lastModifiedAt,
        int timetableCount)
    {
        ProjectId = project.Id;
        Name = project.Name;
        LatestTimetableId = latestTimetableId;
        TimetableCount = timetableCount;
        LastModifiedAt = lastModifiedAt;
    }
}
