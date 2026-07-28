using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SavedTimetablePage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;
    private readonly Dictionary<string, SavedTimetableDisplayRow> _rowCache = new(StringComparer.Ordinal);
    private long _rowCacheRevision = -1;

    public ObservableCollection<SavedTimetableDisplayRow> FilteredTimetables { get; } = new();
    public SavedTimetableDisplayRow? SelectedTimetable { get; private set; }

    public SavedTimetablePage()
    {
        InitializeComponent();
        Init();
        _isInitialized = true;
        Apply();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        Init();
        Apply();
    }

    private void Init()
    {
        var rows = Rows();
        SetOptions(SavedTimetableYearFilterComboBox, rows.Select(row => row.Year).Distinct().OrderBy(text => text));
        SetOptions(SavedTimetableSemesterFilterComboBox, rows.Select(row => row.Semester).Distinct().OrderBy(text => text));
        SetOptions(SavedTimetableStatusFilterComboBox, rows.Select(row => row.Status).Distinct().OrderBy(text => text));
        SetOptions(SavedTimetableAuthorFilterComboBox, rows.Select(row => row.AuthorUserId).Distinct().OrderBy(text => text));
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

    private static void SetOptions(ComboBox comboBox, IEnumerable<string> values)
    {
        var selected = (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
        comboBox.Items.Clear();
        comboBox.Items.Add(new ComboBoxItem { Content = "전체" });
        foreach (var value in values.Where(value => !string.IsNullOrWhiteSpace(value)))
            comboBox.Items.Add(new ComboBoxItem { Content = value });
        comboBox.SelectedIndex = 0;

        if (string.IsNullOrWhiteSpace(selected))
            return;

        foreach (var item in comboBox.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Content?.ToString(), selected, StringComparison.Ordinal))
            {
                comboBox.SelectedItem = item;
                return;
            }
        }
    }

    private string V(ComboBox comboBox) =>
        (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "전체";

    private void Apply()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            var previous = SelectedTimetable?.Id ?? _context.Selection.SelectedTimetable?.Id;
            var rows = Rows();
            SavedTotalMetric.Value = rows.Count.ToString();
            SavedErrorFreeMetric.Value = rows.Count(row => row.ErrorCount == 0).ToString();
            SavedConfirmedMetric.Value = rows.Count(row => row.Status.Contains("확정", StringComparison.CurrentCultureIgnoreCase) || row.Status.Contains("confirmed", StringComparison.CurrentCultureIgnoreCase)).ToString();
            SavedAssignmentMetric.Value = rows.Sum(row => row.AssignmentCount).ToString();
            var query = rows.Where(row =>
                Contains(row.SearchText, SavedTimetableSearchBox.Text)
                && (IsAll(V(SavedTimetableYearFilterComboBox)) || row.Year == V(SavedTimetableYearFilterComboBox))
                && (IsAll(V(SavedTimetableSemesterFilterComboBox)) || row.Semester == V(SavedTimetableSemesterFilterComboBox))
                && (IsAll(V(SavedTimetableStatusFilterComboBox)) || row.Status == V(SavedTimetableStatusFilterComboBox))
                && (IsAll(V(SavedTimetableAuthorFilterComboBox)) || row.AuthorUserId == V(SavedTimetableAuthorFilterComboBox))
                && MatchesError(row.ErrorCount, V(SavedTimetableErrorFilterComboBox))
                && MatchesError(row.WarningCount, V(SavedTimetableWarningFilterComboBox)));

            FilteredTimetables.Clear();
            foreach (var row in query.OrderByDescending(row => row.UpdatedAt))
                FilteredTimetables.Add(row);

            SavedTimetableResultCountText.Text = $"전체 {rows.Count}개 중 {FilteredTimetables.Count}개 표시";
            var selected = FilteredTimetables.FirstOrDefault(row => row.Id == previous)
                ?? FilteredTimetables.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedTimetable = selected;
            SavedTimetableListView.SelectedItem = selected;
            _isRestoringSelection = false;

            if (selected is not null)
                _context.Selection.SelectedTimetable = selected.Record;

            SavedTimetableListView.Visibility = FilteredTimetables.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Collapsed
                : Microsoft.UI.Xaml.Visibility.Visible;
            SavedTimetableEmptyState.Visibility = FilteredTimetables.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Visible
                : Microsoft.UI.Xaml.Visibility.Collapsed;
            Detail();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private void Detail()
    {
        var row = SelectedTimetable;
        SavedTimetableDetailSelectionEmptyState.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
        SavedTimetableDetailContentPanel.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Collapsed
            : Microsoft.UI.Xaml.Visibility.Visible;

        if (row is null)
        {
            SavedTimetablePreviewGrid.SetGrid((TimetableScheduler.ViewModel.Grid.UnifiedTimetableViewModel?)null, "");
            OpenSavedTimetableButton.IsEnabled = false;
            ToolTipService.SetToolTip(OpenSavedTimetableButton, "시간표를 선택하면 열 수 있습니다.");
            return;
        }

        SavedTimetableDetailName.Text = row.Name;
        SavedTimetableDetailInfo.Text =
            $"{row.Id}\n" +
            $"{row.AcademicYear}-{row.Semester} · {row.Department} · {row.Status}\n" +
            $"작성자: {row.AuthorUserId}\n" +
            $"오류 {row.ErrorCount} · 경고 {row.WarningCount} · 수업 {row.AssignmentCount} · Cross {row.CrossLinkCount}\n" +
            $"생성 {row.UpdatedAt:yyyy-MM-dd HH:mm}";
        _context.Selection.SelectedTimetable = row.Record;
        SavedTimetablePreviewGrid.SetGrid(_context.Selection.Preview, "");
        OpenSavedTimetableButton.IsEnabled = true;
        ToolTipService.SetToolTip(OpenSavedTimetableButton, "선택한 저장 시간표를 조회합니다.");
    }

    private static bool Contains(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query)
        || source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    private static bool IsAll(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || value.Contains("전체", StringComparison.CurrentCultureIgnoreCase)
        || value.Contains("모든", StringComparison.CurrentCultureIgnoreCase);

    private static bool MatchesError(int count, string? option)
    {
        if (IsAll(option))
            return true;

        return option switch
        {
            not null when option.Contains("있음", StringComparison.CurrentCultureIgnoreCase) => count > 0,
            not null when option.Contains("없음", StringComparison.CurrentCultureIgnoreCase) => count == 0,
            _ => true,
        };
    }

    private void Search_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        Apply();

    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) =>
        Apply();

    private void Reset_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs args)
    {
        SavedTimetableSearchBox.Text = "";
        foreach (var comboBox in new[]
                 {
                     SavedTimetableYearFilterComboBox,
                     SavedTimetableSemesterFilterComboBox,
                     SavedTimetableStatusFilterComboBox,
                     SavedTimetableAuthorFilterComboBox,
                     SavedTimetableErrorFilterComboBox,
                     SavedTimetableWarningFilterComboBox
                 })
        {
            comboBox.SelectedIndex = 0;
        }
        Apply();
    }

    private void List_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_isApplyingFilters || _isRestoringSelection)
            return;

        SelectedTimetable = SavedTimetableListView.SelectedItem as SavedTimetableDisplayRow;
        if (SelectedTimetable is not null)
            _context.Selection.SelectedTimetable = SelectedTimetable.Record;
        Detail();
    }

    private void OpenSavedTimetableButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (SelectedTimetable is null)
            return;

        _context.SelectSavedTimetable(SelectedTimetable.Id);
        NavigationService.Instance.Navigate(AppRoute.TimetableViewer);
    }
}
