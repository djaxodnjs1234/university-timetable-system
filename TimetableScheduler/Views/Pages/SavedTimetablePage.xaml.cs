using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SavedTimetablePage : Page
{
    private const double PreviewZoomScale = 0.5;

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly UnifiedTimetableViewModel _previewGrid = new() { ExpandAllGrades = true };
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;
    private readonly Dictionary<string, SavedTimetableDisplayRow> _rowCache = new(StringComparer.Ordinal);
    private long _rowCacheRevision = -1;

    public ObservableCollection<SavedTimetableDisplayRow> FilteredTimetables { get; } = new();
    public SavedTimetableDisplayRow? SelectedTimetable { get; private set; }

    public SavedTimetablePage()
    {
        InitializeComponent();
        Apply();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        Apply();
    }

    private List<SavedTimetableDisplayRow> Rows()
    {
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
            var query = rows.Where(row => Contains(row.SearchText, SavedTimetableSearchBox.Text));

            FilteredTimetables.Clear();
            foreach (var row in query.OrderByDescending(row => row.UpdatedAt))
                FilteredTimetables.Add(row);

            SavedTimetableResultCountText.Text = $"전체 {rows.Count}개 중 {FilteredTimetables.Count}개";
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
            SavedTimetableEmptyState.Visibility = FilteredTimetables.Count == 0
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
        OpenSavedTimetableButton.IsEnabled = row is not null;
        ToolTipService.SetToolTip(
            OpenSavedTimetableButton,
            row is null ? "시간표를 선택하면 열 수 있습니다." : "선택한 시간표를 조회합니다.");

        if (row is not null)
            _context.Selection.SelectedTimetable = row.Record;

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
        SavedTimetablePreviewGrid.ZoomScale = PreviewZoomScale;
        SavedTimetablePreviewGrid.SetGrid(_previewGrid, "");
        SavedTimetablePreviewGrid.Visibility = Visibility.Visible;
        SavedTimetablePreviewEmptyText.Visibility = Visibility.Collapsed;
        SavedTimetablePreviewTitleText.Text = record.Name;
        SavedTimetablePreviewDetailText.Text =
            $"{row.CreatedAtDisplayText} · 수업 {row.AssignmentCount}개 · 오류 {row.ErrorCount}건 · 경고 {row.WarningCount}건";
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

    private void Reset_Click(object sender, RoutedEventArgs args)
    {
        SavedTimetableSearchBox.Text = "";
        Apply();
    }

    private void List_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedTimetable = SavedTimetableListView.SelectedItem as SavedTimetableDisplayRow;
        UpdateSelectionActions();
    }

    private void OpenSavedTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedTimetable is null)
            return;

        _context.SelectSavedTimetable(SelectedTimetable.Id);
        NavigationService.Instance.Navigate(AppRoute.TimetableViewer);
    }

    private void List_DoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e)
    {
        if (SelectedTimetable is null)
            return;

        if (!_context.StartManualEditFromSavedTimetable(SelectedTimetable.Record))
            return;

        NavigationService.Instance.Navigate(AppRoute.ManualEdit);
    }
}
