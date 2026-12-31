using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SavedTimetablePage : Page
{
    private const double PreviewZoomScale = 0.4;

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly UnifiedTimetableViewModel _previewGrid = new() { ExpandAllGrades = false };
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;
    private bool _isDeletingTimetable;
    private bool _isTimetableListCollapsed;
    private bool _isFinalizedCollection;
    private readonly Dictionary<string, SavedTimetableDisplayRow> _rowCache = new(StringComparer.Ordinal);
    private readonly HashSet<string> _checkedTimetableIds = new(StringComparer.Ordinal);
    private long _rowCacheRevision = -1;

    public ObservableCollection<SavedTimetableDisplayRow> FilteredTimetables { get; } = new();
    public SavedTimetableDisplayRow? SelectedTimetable { get; private set; }

    public SavedTimetablePage()
    {
        InitializeComponent();
        SavedTimetablePreviewGrid.ZoomScale = PreviewZoomScale;
        SavedTimetablePreviewGrid.FitToAvailableWidth = true;
        SavedTimetablePreviewGrid.FitRowsToAvailableHeight = true;
        NavigationIntent.Attach(this);
        Apply();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is FinalizedTimetableCollectionRequest)
            _context.BeginFinalizedTimetableCollection();
        else
            _context.EndFinalizedTimetableCollection();

        _isFinalizedCollection = _context.IsFinalizedTimetableCollectionActive;
        ConfigureFinalizedCollectionMode();
        _context.RefreshWorkspace();
        Apply();
    }

    private List<SavedTimetableDisplayRow> Rows()
    {
        if (_isFinalizedCollection)
        {
            return _context.Workspace.LoadProjects()
                .Select(project => new
                {
                    Project = project,
                    FinalizedTimetableId = _context.Workspace.LoadFinalizedTimetableId(project.Id),
                })
                .Where(item => !string.IsNullOrWhiteSpace(item.FinalizedTimetableId))
                .Select(item => new
                {
                    item.Project,
                    Record = _context.Workspace.LoadProjectTimetables(item.Project.Id)
                        .FirstOrDefault(record => string.Equals(record.Id, item.FinalizedTimetableId, StringComparison.Ordinal)),
                })
                .Where(item => item.Record is not null)
                .Select(item => new SavedTimetableDisplayRow(
                    item.Record!,
                    _context.Workspace,
                    () => _context.Workspace.LoadProjectSnapshot(item.Project.Id),
                    item.Project.Id,
                    item.Project.Name,
                    isFinalized: true))
                .ToList();
        }

        if (_rowCacheRevision != _context.Workspace.Revision)
        {
            _rowCache.Clear();
            _rowCacheRevision = _context.Workspace.Revision;
        }

        AppData? fallbackSnapshot = null;
        return _context.Workspace.SavedTimetables
            .Select(record =>
            {
                var key = CacheKey(record, _context.Workspace.Revision);
                if (_rowCache.TryGetValue(key, out var cached))
                    return cached;

                var row = new SavedTimetableDisplayRow(
                    record,
                    _context.Workspace,
                    () => fallbackSnapshot ??= _context.Workspace.SchedulingSnapshot());
                _rowCache[key] = row;
                return row;
            })
            .ToList();
    }

    private static string CacheKey(SavedTimetableRecord record, long workspaceRevision)
    {
        var hash = new HashCode();
        hash.Add(workspaceRevision);
        hash.Add(record.Id, StringComparer.Ordinal);
        hash.Add(record.CreatedAt);
        hash.Add(record.Name, StringComparer.Ordinal);
        hash.Add(record.SnapshotJson ?? "", StringComparer.Ordinal);
        foreach (var assignment in record.Assignments)
            hash.Add(assignment);
        foreach (var link in record.ManualCrossLinks ?? Array.Empty<SavedManualCrossLinkRow>())
            hash.Add(link);
        foreach (var pair in (record.LunchPeriodsByDay ?? new Dictionary<int, int>()).OrderBy(pair => pair.Key))
            hash.Add(pair);
        return hash.ToHashCode().ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private void Apply()
    {
        if (_isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            var previous = SelectedTimetable?.Id ?? _context.Selection.SelectedTimetable?.Id;
            var rows = Rows();
            _checkedTimetableIds.IntersectWith(rows.Where(row => row.CanModify).Select(row => row.Id));
            foreach (var row in rows)
                row.IsChecked = _checkedTimetableIds.Contains(row.Id);
            var query = rows.Where(row => Contains(row.SearchText, SavedTimetableSearchBox.Text));

            FilteredTimetables.Clear();
            foreach (var row in query.OrderByDescending(row => row.UpdatedAt))
                FilteredTimetables.Add(row);

            SavedTimetableResultCountText.Text = $"전체 {rows.Count}개 중 {FilteredTimetables.Count}개";
            UpdateTimetableDeleteButton();
            var selected = FilteredTimetables.FirstOrDefault(row => row.Id == previous)
                ?? FilteredTimetables.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedTimetable = selected;
            SavedTimetableListView.SelectedItem = selected;
            _isRestoringSelection = false;

            UpdateSelectionActions();

            SavedTimetableListView.Visibility = FilteredTimetables.Count == 0
                ? Visibility.Collapsed
                : Visibility.Visible;
            SavedTimetableEmptyPanel.Visibility = FilteredTimetables.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private void UpdateSelectionActions()
    {
        var row = SelectedTimetable;

        if (row is not null)
            _context.Selection.SelectedTimetable = row.Record;

        ViewSavedTimetableButton.IsEnabled = row is not null;
        OpenSavedTimetableButton.IsEnabled = row is { CanModify: true } && !_isFinalizedCollection;
        RenderSelectedPreview(row);
    }

    private void RenderSelectedPreview(SavedTimetableDisplayRow? row)
    {
        if (row is null)
        {
            SavedTimetablePreviewTitleText.Text = "시간표를 선택하세요.";
            SavedTimetablePreviewDetailText.Text = "선택한 시간표가 오른쪽에 작게 표시됩니다.";
            SavedTimetablePreviewGrid.MinimumTimetableColumns = 0;
            SavedTimetablePreviewGrid.SetGrid((UnifiedTimetableViewModel?)null, "");
            SavedTimetablePreviewGrid.Visibility = Visibility.Collapsed;
            SavedTimetablePreviewEmptyText.Visibility = Visibility.Visible;
            return;
        }

        var record = row.Record;
        var snapshot = ResolveSnapshot(record);
        var assignments = SchedulerDisplayText.SavedAssignments(record);
        _previewGrid.Render(
            assignments,
            snapshot.Courses,
            snapshot.Professors,
            snapshot.Rooms,
            snapshot.SchedulePolicy,
            record.LunchPeriodsByDay);
        SavedTimetablePreviewGrid.MinimumTimetableColumns = _previewGrid.DayGroups
            .Sum(group => Math.Max(1, group.TotalWidth));
        SavedTimetablePreviewGrid.SetGrid(_previewGrid, "");
        SavedTimetablePreviewGrid.Visibility = Visibility.Visible;
        SavedTimetablePreviewEmptyText.Visibility = Visibility.Collapsed;
        SavedTimetablePreviewTitleText.Text = row.Name;
        SavedTimetablePreviewDetailText.Text =
            $"생성 {row.CreatedAtDisplay} · {row.LastEditedAtDisplayText} · "
            + $"수업 {row.AssignmentCount}개 · 오류 {row.ErrorCount}건 · 경고 {row.WarningCount}건";
    }

    private AppData ResolveSnapshot(SavedTimetableRecord record)
    {
        var snapshot = SchedulerDisplayText.ResolveSavedSnapshot(record.SnapshotJson);
        return snapshot.Courses.Count == 0
            ? _context.Workspace.SchedulingSnapshot()
            : snapshot;
    }

    private static bool Contains(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query)
        || source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    private void Search_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        Apply();

    private void List_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedTimetable = SavedTimetableListView.SelectedItem as SavedTimetableDisplayRow;
        UpdateSelectionActions();
    }

    private void OpenSavedTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedTimetable is not { CanModify: true } row || _isFinalizedCollection)
            return;

        try
        {
            var timetable = OpenSelectedTimetable(row);
            if (timetable is null)
            {
                ShowSelectedTimetableUnavailable();
                return;
            }

            if (!_context.StartManualEditFromSavedTimetable(timetable))
            {
                SavedTimetablePreviewDetailText.Text = "선택한 시간표를 편집할 준비를 하지 못했습니다. 목록에서 다시 선택해 주세요.";
                return;
            }

            NavigationService.Instance.Navigate(AppRoute.ManualEdit);
        }
        catch (Exception)
        {
            SavedTimetablePreviewDetailText.Text = "시간표 편집을 열지 못했습니다. 목록에서 다시 선택해 주세요.";
        }
    }

    private void ViewSavedTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedTimetable is not { } row)
            return;

        try
        {
            var timetable = OpenSelectedTimetable(row);
            if (timetable is null)
            {
                ShowSelectedTimetableUnavailable();
                return;
            }

            if (!NavigationService.Instance.Navigate(AppRoute.TimetableViewer, new TimetableViewerRequest(timetable.Id)))
                SavedTimetablePreviewDetailText.Text = "시간표 조회 화면을 열지 못했습니다. 잠시 후 다시 시도해 주세요.";
        }
        catch (Exception ex)
        {
            App.ReportUnhandledException(ex, "저장 시간표 조회 준비 오류");
            SavedTimetablePreviewDetailText.Text = "시간표 조회를 준비하는 중 오류가 발생했습니다. 목록에서 다시 선택해 주세요.";
        }
    }

    private void CreateTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        _context.RefreshWorkspace();
        _context.BeginTimetableCreationWorkflow();
        NavigationService.Instance.Navigate(AppRoute.ProjectReadiness);
    }

    private void ConfigureFinalizedCollectionMode()
    {
        SavedTimetablePageHeader.Title = _isFinalizedCollection ? "과거 시간표 모아보기" : "전체 시간표";
        CreateTimetableButton.Visibility = _isFinalizedCollection ? Visibility.Collapsed : Visibility.Visible;
        DeleteCheckedTimetablesButton.Visibility = _isFinalizedCollection ? Visibility.Collapsed : Visibility.Visible;
        CreateFirstTimetableButton.Visibility = _isFinalizedCollection ? Visibility.Collapsed : Visibility.Visible;
        EditProjectInfoButton.Visibility = _isFinalizedCollection ? Visibility.Collapsed : Visibility.Visible;
        ToggleSavedTimetableListButton.Visibility = _isFinalizedCollection ? Visibility.Collapsed : Visibility.Visible;
        SavedTimetableSearchBox.PlaceholderText = _isFinalizedCollection ? "프로젝트 이름 검색" : "시간표 이름 검색";
    }

    private void ToggleSavedTimetableListButton_Click(object sender, RoutedEventArgs e)
    {
        _isTimetableListCollapsed = !_isTimetableListCollapsed;
        SavedTimetableListPanel.Visibility = _isTimetableListCollapsed ? Visibility.Collapsed : Visibility.Visible;
        SavedTimetableListColumn.Width = _isTimetableListCollapsed ? new GridLength(0) : new GridLength(540);
        SavedTimetableContentGrid.ColumnSpacing = _isTimetableListCollapsed ? 0 : (double)Application.Current.Resources["Space16"];
        Grid.SetColumn(SavedTimetablePreviewPanel, _isTimetableListCollapsed ? 0 : 1);
        Grid.SetColumnSpan(SavedTimetablePreviewPanel, _isTimetableListCollapsed ? 2 : 1);
        SavedTimetablePreviewGrid.FitToAvailableWidth = true;
        var label = _isTimetableListCollapsed ? "목록 펼치기" : "목록 접기";
        ToggleSavedTimetableListButton.Content = new FontIcon
        {
            Glyph = _isTimetableListCollapsed ? "\uE76C" : "\uE76B",
            FontSize = (double)Application.Current.Resources["IconSizeToolbar"],
        };
        ToolTipService.SetToolTip(ToggleSavedTimetableListButton, label);
        AutomationProperties.SetName(ToggleSavedTimetableListButton, label);
    }

    private void List_DoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e)
    {
        if (sender is not ListView { SelectedItem: SavedTimetableDisplayRow row })
            return;

        try
        {
            var timetable = OpenSelectedTimetable(row);
            if (timetable is null)
                ShowSelectedTimetableUnavailable();
            else if (!NavigationService.Instance.Navigate(AppRoute.TimetableViewer, new TimetableViewerRequest(timetable.Id)))
                SavedTimetablePreviewDetailText.Text = "시간표 조회 화면을 열지 못했습니다. 잠시 후 다시 시도해 주세요.";
        }
        catch (Exception ex)
        {
            App.ReportUnhandledException(ex, "저장 시간표 조회 준비 오류");
            SavedTimetablePreviewDetailText.Text = "시간표 조회를 준비하는 중 오류가 발생했습니다. 목록에서 다시 선택해 주세요.";
        }
    }

    private SavedTimetableRecord? OpenSelectedTimetable(SavedTimetableDisplayRow row)
    {
        if (!string.Equals(_context.Workspace.ActiveProjectId, row.ProjectId, StringComparison.Ordinal))
            _context.SelectProject(row.ProjectId);
        _context.RefreshWorkspace(force: true);
        return _context.SelectSavedTimetable(row.Id);
    }

    private void ShowSelectedTimetableUnavailable() =>
        SavedTimetablePreviewDetailText.Text = "선택한 시간표가 삭제되었거나 더 이상 존재하지 않습니다. 목록에서 다시 선택해 주세요.";

    private void TimetableDeleteCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { DataContext: SavedTimetableDisplayRow row } checkBox)
            return;
        if (checkBox.IsChecked == true)
            _checkedTimetableIds.Add(row.Id);
        else
            _checkedTimetableIds.Remove(row.Id);
        UpdateTimetableDeleteButton();
    }

    private void UpdateTimetableDeleteButton()
    {
        DeleteCheckedTimetablesButton.IsEnabled = !_isFinalizedCollection && _checkedTimetableIds.Count > 0;
    }

    private async void DeleteCheckedTimetablesButton_Click(object sender, RoutedEventArgs e)
    {
        var rows = Rows().Where(row => _checkedTimetableIds.Contains(row.Id) && row.CanModify).ToList();
        if (rows.Count == 0)
            return;

        if (_isFinalizedCollection)
            return;

        if (_isDeletingTimetable)
            return;

        _isDeletingTimetable = true;
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "시간표 삭제",
                Content = new TextBlock
                {
                    Text = $"선택한 시간표 {rows.Count}개를 삭제할까요? 이 작업은 되돌릴 수 없습니다.",
                    TextWrapping = TextWrapping.WrapWholeWords,
                },
                PrimaryButtonText = "삭제",
                CloseButtonText = "취소",
                DefaultButton = ContentDialogButton.Close,
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                return;

            foreach (var row in rows)
            {
                _context.Workspace.DeleteSavedTimetable(row.Id);
                _checkedTimetableIds.Remove(row.Id);
                if (_context.Selection.SelectedTimetable?.Id == row.Id)
                    _context.Selection.SelectedTimetable = null;
            }
            Apply();
        }
        catch (Exception ex)
        {
            Apply();
            await ShowMessageAsync("삭제 실패", $"시간표를 삭제할 수 없습니다.\n상세: {ex.Message}");
        }
        finally
        {
            _isDeletingTimetable = false;
        }
    }

    private void CloneSavedTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: SavedTimetableDisplayRow row })
            return;

        if (_isFinalizedCollection)
            return;

        var copy = _context.Workspace.CloneSavedTimetable(row.Id);
        _context.Selection.SelectedTimetable = copy;
        Apply();
    }

    private async Task ShowMessageAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.WrapWholeWords },
            CloseButtonText = "확인",
            DefaultButton = ContentDialogButton.Close,
        };
        await dialog.ShowAsync();
    }
}

public sealed record TimetableViewerRequest(string TimetableId);
