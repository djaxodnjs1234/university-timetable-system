using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using Windows.Storage.Pickers;
using WinRT.Interop;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProjectListPage : Page
{
    private const double FinalizedPreviewZoomScale = 0.4;

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly UnifiedTimetableViewModel _finalizedPreviewGrid = new() { ExpandAllGrades = false };
    private readonly List<ProjectTimetableItem> _allProjects = new();
    private readonly HashSet<string> _checkedProjectIds = new(StringComparer.Ordinal);
    private bool _isSelectingDuplicateSource;
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private ProjectTimetableItem? _selectedProject;
    private ProjectTimetableItem? _selectedDuplicateSource;

    public ObservableCollection<ProjectTimetableItem> FilteredProjects { get; } = new();

    public ProjectListPage()
    {
        InitializeComponent();
        ProjectFinalizedPreviewGrid.ZoomScale = FinalizedPreviewZoomScale;
        ProjectFinalizedPreviewGrid.FitToAvailableWidth = true;
        ProjectFinalizedPreviewGrid.FitRowsToAvailableHeight = true;
        ProjectFinalizedPreviewGrid.ShowAssignmentDetails = false;
        _isInitialized = true;
        LoadProjects();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.EndFinalizedTimetableCollection();
        _isSelectingDuplicateSource = e.Parameter is ProjectListRequest { SelectDuplicateSource: true };
        if (_isSelectingDuplicateSource)
            _checkedProjectIds.Clear();
        _selectedDuplicateSource = null;
        DuplicateSourceSelectionNotice.Visibility = _isSelectingDuplicateSource ? Visibility.Visible : Visibility.Collapsed;
        CreateProjectButton.Visibility = _isSelectingDuplicateSource ? Visibility.Collapsed : Visibility.Visible;
        SelectDuplicateSourcePreviousButton.Visibility = _isSelectingDuplicateSource ? Visibility.Visible : Visibility.Collapsed;
        SelectDuplicateSourceNextButton.Visibility = _isSelectingDuplicateSource ? Visibility.Visible : Visibility.Collapsed;
        FinalizedTimetableCollectionButton.Visibility = _isSelectingDuplicateSource ? Visibility.Collapsed : Visibility.Visible;
        OpenSelectedProjectButton.Visibility = _isSelectingDuplicateSource ? Visibility.Collapsed : Visibility.Visible;
        DeleteSelectedProjectButton.Visibility = _isSelectingDuplicateSource ? Visibility.Collapsed : Visibility.Visible;
        ImportProjectButton.Visibility = _isSelectingDuplicateSource ? Visibility.Collapsed : Visibility.Visible;
        BackupProjectButton.Visibility = _isSelectingDuplicateSource ? Visibility.Collapsed : Visibility.Visible;
        SelectDuplicateSourceNextButton.IsEnabled = false;
        _context.RefreshWorkspace();
        LoadProjects();
    }

    private void LoadProjects()
    {
        var previousId = _selectedProject?.ProjectId;
        var projects = _context.Workspace.LoadProjects();
        _checkedProjectIds.IntersectWith(projects.Select(project => project.Id));
        _allProjects.Clear();
        _allProjects.AddRange(projects.Select(CreateProjectTimetableItem));
        foreach (var item in _allProjects)
        {
            item.IsChecked = _checkedProjectIds.Contains(item.ProjectId);
            item.CanDelete = !_isSelectingDuplicateSource;
        }
        UpdateProjectDeleteButton();
        _isApplyingFilters = true;
        try
        {
            InitializeFilterOptions();
        }
        finally
        {
            _isApplyingFilters = false;
        }
        ApplyFilters(previousId ?? _context.Workspace.ActiveProjectId);
    }

    private void InitializeFilterOptions()
    {
        SetFilterOptions(ProjectYearFilterComboBox,
            _allProjects.Select(item => item.AcademicYear.ToString()).Distinct().OrderByDescending(value => value));
        UpdateSemesterFilterOptions();
    }

    private void UpdateSemesterFilterOptions()
    {
        var selectedYear = FilterValue(ProjectYearFilterComboBox);
        var semesters = _allProjects
            .Where(item => IsAll(selectedYear) || item.AcademicYear.ToString() == selectedYear)
            .Select(item => item.SemesterName)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct()
            .OrderByDescending(SemesterOrder);
        SetFilterOptions(ProjectSemesterFilterComboBox, semesters);
    }

    private static void SetFilterOptions(ComboBox comboBox, IEnumerable<string> values)
    {
        var selected = (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
        comboBox.Items.Clear();
        comboBox.Items.Add(new ComboBoxItem
        {
            Content = comboBox.Name == "ProjectYearFilterComboBox" ? "전체 학년도" : "전체 학기"
        });
        foreach (var value in values)
            comboBox.Items.Add(new ComboBoxItem { Content = value });
        comboBox.SelectedIndex = 0;

        if (!string.IsNullOrWhiteSpace(selected))
            comboBox.SelectedItem = comboBox.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(item => string.Equals(item.Content?.ToString(), selected, StringComparison.Ordinal))
                ?? comboBox.Items[0];
    }

    private void ApplyFilters(string? preferredProjectId = null)
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            var search = ProjectSearchBox.Text?.Trim();
            var year = FilterValue(ProjectYearFilterComboBox);
            var semester = FilterValue(ProjectSemesterFilterComboBox);
            var selectedId = preferredProjectId ?? _selectedProject?.ProjectId;
            var rows = _allProjects
                .Where(item => string.IsNullOrWhiteSpace(search)
                    || item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
                .Where(item => IsAll(year) || item.AcademicYear.ToString() == year)
                .Where(item => IsAll(semester) || item.SemesterName == semester)
                .OrderByDescending(item => item.LastModifiedAt)
                .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            FilteredProjects.Clear();
            foreach (var item in rows)
                FilteredProjects.Add(item);

            ProjectResultCountText.Text = $"전체 {_allProjects.Count}개 중 {FilteredProjects.Count}개 표시";
            ProjectEmptyState.Visibility = FilteredProjects.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ProjectListView.Visibility = FilteredProjects.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            _selectedProject = FilteredProjects.FirstOrDefault(item => item.ProjectId == selectedId)
                ?? FilteredProjects.FirstOrDefault(item => item.IsLastActive)
                ?? FilteredProjects.FirstOrDefault();
            ProjectListView.SelectedItem = _selectedProject;
            if (_isSelectingDuplicateSource && _selectedProject is not null)
                SelectDuplicateSource(_selectedProject);
            UpdatePreview();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private ProjectTimetableItem CreateProjectTimetableItem(ProjectRecord project)
    {
        var savedTimetables = _context.Workspace.LoadProjectTimetables(project.Id);
        var latest = savedTimetables
            .Select(timetable => new { Timetable = timetable, LastModifiedAt = GetLastModifiedAt(timetable) })
            .OrderByDescending(item => item.LastModifiedAt)
            .FirstOrDefault();
        var finalizedTimetableId = _context.Workspace.LoadFinalizedTimetableId(project.Id);
        return new ProjectTimetableItem(project, latest?.Timetable.Id, latest?.LastModifiedAt ?? project.CreatedAt,
            savedTimetables.Count, string.Equals(project.Id, _context.Workspace.ActiveProjectId, StringComparison.Ordinal),
            finalizedTimetableId);
    }

    private DateTime GetLastModifiedAt(SavedTimetableRecord timetable)
    {
        var latestActivity = _context.Workspace.GetSavedTimetableActivities(timetable.Id)
            .Select(activity => activity.CreatedAt).DefaultIfEmpty(timetable.CreatedAt).Max();
        return latestActivity > timetable.CreatedAt ? latestActivity : timetable.CreatedAt;
    }

    // 학기 필터 드롭다운의 나열 순서. 목록 정렬은 최근 작업 순이라 여기에만 쓰입니다.
    private static int SemesterOrder(string semesterName) => semesterName switch
    {
        "겨울학기" => 4, "2학기" => 3, "여름학기" => 2, "1학기" => 1, _ => 0
    };

    private static string FilterValue(ComboBox comboBox) =>
        (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString()
        ?? (comboBox.Name == "ProjectYearFilterComboBox" ? "전체 학년도" : "전체 학기");

    private static bool IsAll(string value) => value.Contains("전체", StringComparison.Ordinal);

    private void ProjectSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => ApplyFilters();
    private void ProjectFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isApplyingFilters)
            return;

        if (ReferenceEquals(sender, ProjectYearFilterComboBox))
        {
            _isApplyingFilters = true;
            try
            {
                UpdateSemesterFilterOptions();
            }
            finally
            {
                _isApplyingFilters = false;
            }
        }

        ApplyFilters();
    }

    private void CreateProjectButton_Click(object sender, RoutedEventArgs e)
    {
        var draft = _context.NewProjectDraft;
        NavigationService.Instance.Navigate(
            draft is null ? AppRoute.NewProjectMethod : AppRoute.NewProjectSetup,
            draft?.Request);
    }

    private void FinalizedTimetableCollectionButton_Click(object sender, RoutedEventArgs e)
    {
        _context.BeginFinalizedTimetableCollection();
        NavigationService.Instance.Navigate(AppRoute.SavedTimetable, new FinalizedTimetableCollectionRequest());
    }

    private void ProjectListView_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (_selectedProject is null) return;
        if (_isSelectingDuplicateSource) SelectDuplicateSource(_selectedProject);
        else OpenProject(_selectedProject);
    }

    private void ProjectListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isApplyingFilters) return;
        _selectedProject = ProjectListView.SelectedItem as ProjectTimetableItem;
        if (_isSelectingDuplicateSource && _selectedProject is not null) SelectDuplicateSource(_selectedProject);
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        var item = _selectedProject;
        BackupProjectButton.IsEnabled = item is not null;
        ProjectPreviewEmptyState.Visibility = item is null ? Visibility.Visible : Visibility.Collapsed;
        ProjectPreviewScrollViewer.Visibility = item is null ? Visibility.Collapsed : Visibility.Visible;
        if (item is null) return;
        ProjectPreviewNameText.Text = item.Name;
        ProjectTimetableCountText.Text = $"저장된 시간표 {item.TimetableCount}개";
        ProjectTermText.Text = item.AcademicTermDisplay;
        ProjectPreviewModifiedText.Text = item.LastModifiedText;
        var names = _context.Workspace.LoadProjectTimetables(item.ProjectId)
            .OrderByDescending(GetLastModifiedAt)
            .Select(timetable => timetable.Name)
            .ToList();
        ProjectPreviewTimetableNamesText.Text = names.Count == 0
            ? "저장된 시간표 없음"
            : string.Join(" · ", names.Take(3)) + (names.Count > 3 ? $" 외 {names.Count - 3}개" : "");
        ProjectLastActiveBadge.Visibility = item.IsLastActive ? Visibility.Visible : Visibility.Collapsed;
        RenderFinalizedTimetablePreview(item);
    }

    private void RenderFinalizedTimetablePreview(ProjectTimetableItem item)
    {
        var record = string.IsNullOrWhiteSpace(item.FinalizedTimetableId)
            ? null
            : _context.Workspace.LoadProjectTimetables(item.ProjectId)
                .FirstOrDefault(timetable => string.Equals(
                    timetable.Id,
                    item.FinalizedTimetableId,
                    StringComparison.Ordinal));
        if (record is null)
        {
            ProjectFinalizedPreviewPanel.Visibility = Visibility.Collapsed;
            ProjectFinalizedPreviewGrid.MinimumTimetableColumns = 0;
            ProjectFinalizedPreviewGrid.SetGrid((UnifiedTimetableViewModel?)null, "");
            return;
        }

        var snapshot = SchedulerDisplayText.ResolveSavedSnapshot(record.SnapshotJson);
        if (snapshot.Courses.Count == 0)
            snapshot = _context.Workspace.LoadProjectSnapshot(item.ProjectId);
        _finalizedPreviewGrid.Render(
            SchedulerDisplayText.SavedAssignments(record),
            snapshot.Courses,
            snapshot.Professors,
            snapshot.Rooms,
            snapshot.SchedulePolicy,
            record.LunchPeriodsByDay);
        ProjectFinalizedPreviewGrid.MinimumTimetableColumns = _finalizedPreviewGrid.DayGroups
            .Sum(group => Math.Max(1, group.TotalWidth));
        ProjectFinalizedPreviewGrid.SetGrid(_finalizedPreviewGrid, "");
        ProjectFinalizedPreviewPanel.Visibility = Visibility.Visible;
    }

    private void SelectDuplicateSource(ProjectTimetableItem item)
    {
        _selectedDuplicateSource = item;
        SelectDuplicateSourceNextButton.IsEnabled = true;
    }

    private void OpenSelectedProjectButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedProject is not null) OpenProject(_selectedProject);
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
        catch (Exception ex) { ShowError("선택한 프로젝트의 시간표 목록을 열 수 없습니다.", ex); }
    }

    private void SelectDuplicateSourceNextButton_Click(object sender, RoutedEventArgs e)
    {
        var source = ProjectListView.SelectedItem as ProjectTimetableItem ?? _selectedDuplicateSource;
        if (source is null)
        {
            ShowError("복제할 원본 프로젝트를 선택하세요.");
            return;
        }

        _selectedDuplicateSource = source;
        NavigationService.Instance.Navigate(AppRoute.NewProjectSetup,
            new NewProjectSetupRequest(NewProjectStartMethod.Duplicate, source.ProjectId));
    }

    private void SelectDuplicateSourcePreviousButton_Click(object sender, RoutedEventArgs e) =>
        NavigationService.Instance.NavigateReplacingCurrent(AppRoute.ProjectList);

    private async void DeleteSelectedProjectButton_Click(object sender, RoutedEventArgs e)
    {
        var items = _allProjects.Where(item => _checkedProjectIds.Contains(item.ProjectId)).ToList();
        if (_isSelectingDuplicateSource || items.Count == 0) return;
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "프로젝트 삭제",
                Content = new TextBlock { Text = $"선택한 프로젝트 {items.Count}개와 포함된 시간표를 모두 삭제할까요? 이 작업은 되돌릴 수 없습니다.", TextWrapping = TextWrapping.WrapWholeWords },
                PrimaryButtonText = "삭제",
                CloseButtonText = "취소",
                DefaultButton = ContentDialogButton.Close,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            foreach (var item in items)
            {
                _context.DeleteProject(item.ProjectId);
                _checkedProjectIds.Remove(item.ProjectId);
            }
            _selectedProject = null;
            LoadProjects();
        }
        catch (Exception ex) { LoadProjects(); ShowError("프로젝트를 삭제할 수 없습니다.", ex); }
    }

    private void ProjectDeleteCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { DataContext: ProjectTimetableItem item } checkBox)
            return;
        if (checkBox.IsChecked == true)
            _checkedProjectIds.Add(item.ProjectId);
        else
            _checkedProjectIds.Remove(item.ProjectId);
        UpdateProjectDeleteButton();
    }

    private void UpdateProjectDeleteButton()
    {
        DeleteSelectedProjectButton.IsEnabled = !_isSelectingDuplicateSource && _checkedProjectIds.Count > 0;
    }

    private void ShowError(string title, Exception? exception = null)
    {
        if (exception is not null) AppDiagnostics.Record(exception, title);
        ProjectStatusInfoBar.Severity = InfoBarSeverity.Error;
        ProjectStatusInfoBar.Title = title;
        ProjectStatusInfoBar.Message = exception?.Message ?? "목록을 새로 고친 뒤 다시 시도하세요.";
        ProjectStatusInfoBar.IsOpen = true;
    }

    private async void BackupProjectButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedProject is not { } project) return;
        try
        {
            var name = project.Name;
            foreach (var character in Path.GetInvalidFileNameChars()) name = name.Replace(character, '_');
            var picker = new FileSavePicker { SuggestedFileName = $"{name}_{DateTime.Now:yyyyMMdd_HHmmss}" };
            picker.FileTypeChoices.Add("프로젝트 백업", new List<string> { ".db" });
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
            var file = await picker.PickSaveFileAsync();
            if (file is null) return;
            IsEnabled = false;
            await _context.Workspace.ExportProjectAsync(project.ProjectId, file.Path);
            ShowTransferSuccess("프로젝트 백업 완료", $"‘{project.Name}’의 입력, 편성 규칙, 시간표와 이력을 저장했습니다.");
        }
        catch (Exception ex) { ShowError("프로젝트를 백업할 수 없습니다.", ex); }
        finally { IsEnabled = true; }
    }

    private async void ImportProjectButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".db");
            picker.FileTypeFilter.Add(".sqlite");
            picker.FileTypeFilter.Add(".sqlite3");
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;
            IsEnabled = false;
            var projects = await Task.Run(() => SqliteRepository.ReadBackupProjects(file.Path));
            if (!ReferenceEquals(Frame?.Content, this)) return;
            if (projects.Count == 0) throw new InvalidDataException("백업 파일에 프로젝트가 없습니다.");
            var choices = new ComboBox
            {
                ItemsSource = projects, DisplayMemberPath = nameof(ProjectRecord.Name),
                SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var content = new StackPanel { Spacing = 12 };
            content.Children.Add(new TextBlock
            {
                Text = "선택한 프로젝트를 새 프로젝트로 추가합니다. 기존 프로젝트와 학교·담당자 정보는 유지됩니다. 이름이 같으면 번호가 붙습니다.",
                TextWrapping = TextWrapping.Wrap
            });
            content.Children.Add(choices);
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot, Title = "프로젝트 불러오기", Content = content,
                PrimaryButtonText = "새 프로젝트로 추가", CloseButtonText = "취소", DefaultButton = ContentDialogButton.Primary
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || choices.SelectedItem is not ProjectRecord source) return;
            var project = await _context.Workspace.ImportProjectAsync(file.Path, source.Id);
            if (!ReferenceEquals(Frame?.Content, this)) return;
            _context.SelectProject(project.Id);
            ProjectSearchBox.Text = "";
            ProjectYearFilterComboBox.SelectedIndex = 0;
            ProjectSemesterFilterComboBox.SelectedIndex = 0;
            _selectedProject = null;
            LoadProjects();
            ShowTransferSuccess("프로젝트 불러오기 완료", $"‘{project.Name}’를 새 프로젝트로 추가했습니다. 기존 프로젝트는 유지되었습니다.");
        }
        catch (Exception ex) { ShowError("프로젝트를 불러올 수 없습니다.", ex); }
        finally { IsEnabled = true; }
    }

    private void ShowTransferSuccess(string title, string message)
    {
        ProjectStatusInfoBar.Severity = InfoBarSeverity.Success;
        ProjectStatusInfoBar.Title = title;
        ProjectStatusInfoBar.Message = message;
        ProjectStatusInfoBar.IsOpen = true;
    }
}

public sealed class ProjectTimetableItem
{
    public bool IsChecked { get; set; }
    public bool CanDelete { get; set; } = true;
    public string ProjectId { get; }
    public string Name { get; }
    public string SemesterName { get; }
    public int AcademicYear { get; }
    public DateTime LastModifiedAt { get; }
    public string? LatestTimetableId { get; }
    public string? FinalizedTimetableId { get; }
    public string FinalizedStatus => "✓";
    public Visibility FinalizedStatusVisibility => string.IsNullOrWhiteSpace(FinalizedTimetableId)
        ? Visibility.Collapsed
        : Visibility.Visible;
    public int TimetableCount { get; }
    public bool IsLastActive { get; }
    public string AcademicTermDisplay => $"{AcademicYear}년 · {SemesterName}";
    public string TimetableCountText => $"시간표 {TimetableCount}개";
    public string LastModifiedText => LastModifiedAt.ToString("yyyy-MM-dd HH:mm");
    public string SummaryLine =>
        $"{AcademicTermDisplay}  |  {TimetableCountText}  |  최근 작업: {LastModifiedText}";

    public ProjectTimetableItem(
        ProjectRecord project,
        string? latestTimetableId,
        DateTime lastModifiedAt,
        int timetableCount,
        bool isLastActive,
        string? finalizedTimetableId)
    {
        ProjectId = project.Id;
        Name = project.Name;
        SemesterName = string.IsNullOrWhiteSpace(project.SemesterName) ? "미지정 학기" : project.SemesterName;
        AcademicYear = project.AcademicYear;
        LatestTimetableId = latestTimetableId;
        FinalizedTimetableId = finalizedTimetableId;
        TimetableCount = timetableCount;
        LastModifiedAt = lastModifiedAt;
        IsLastActive = isLastActive;
    }
}
