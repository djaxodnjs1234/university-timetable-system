using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Utilities;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class SavedTimetablePage : Page
{
    private readonly SchedulerAppContext _context;
    private readonly TimetableGridViewModel _previewGrid = new();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<SavedTimetableDisplayRow> FilteredTimetables { get; } = new();
    public SavedTimetableDisplayRow? SelectedTimetable { get; private set; }

    public SavedTimetablePage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        InitializeFilterOptions();
        _isInitialized = true;
        Apply();
    }

    private void InitializeFilterOptions()
    {
        FillCombo(SavedTimetableYearFilterComboBox, _context.Workspace.SavedTimetables.Select(record => record.CreatedAt.Year.ToString()));
        FillCombo(SavedTimetableSemesterFilterComboBox, new[] { "-" });
        FillCombo(SavedTimetableStatusFilterComboBox, new[] { "저장됨" });
        FillCombo(SavedTimetableAuthorFilterComboBox, new[] { "local" });
    }

    private static void FillCombo(ComboBox comboBox, IEnumerable<string> values)
    {
        comboBox.Items.Clear();
        comboBox.Items.Add(new ComboBoxItem { Content = "전체" });
        foreach (var value in values.Distinct().OrderBy(value => value))
            comboBox.Items.Add(new ComboBoxItem { Content = value });
        comboBox.SelectedIndex = 0;
    }

    private static string ValueOf(ComboBox comboBox) =>
        (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "전체";

    private void Apply()
    {
        if (!_isInitialized || _isApplyingFilters)
            return;

        try
        {
            _isApplyingFilters = true;
            _context.RefreshSelection();

            var previousId = SelectedTimetable?.Id;
            var source = _context.Workspace.SavedTimetables
                .Select(record => new SavedTimetableDisplayRow(record))
                .ToList();

            var rows = source
                .Where(MatchesFilters)
                .OrderByDescending(row => row.Record.CreatedAt)
                .ToList();

            FilteredTimetables.Clear();
            foreach (var row in rows)
                FilteredTimetables.Add(row);

            SavedTimetableResultCountText.Text = $"전체 {source.Count}개 중 {FilteredTimetables.Count}개 표시";

            var selected = FilteredTimetables.FirstOrDefault(row => row.Id == previousId)
                ?? FilteredTimetables.FirstOrDefault(row => row.Id == _context.Selection.SelectedTimetable?.Id)
                ?? FilteredTimetables.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedTimetable = selected;
            SavedTimetableListView.SelectedItem = selected;
            _isRestoringSelection = false;
            if (selected is not null)
                _context.Selection.SelectedTimetable = selected.Record;

            SavedTimetableListView.Visibility = FilteredTimetables.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            SavedTimetableEmptyState.Visibility = FilteredTimetables.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Detail();
        }
        finally
        {
            _isApplyingFilters = false;
        }
    }

    private bool MatchesFilters(SavedTimetableDisplayRow row)
    {
        return MockFilterHelper.ContainsIgnoreCase(row.SearchText, SavedTimetableSearchBox.Text)
            && (MockFilterHelper.IsAllOption(ValueOf(SavedTimetableYearFilterComboBox)) || row.Year == ValueOf(SavedTimetableYearFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(SavedTimetableSemesterFilterComboBox)) || row.Semester == ValueOf(SavedTimetableSemesterFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(SavedTimetableStatusFilterComboBox)) || row.Status == ValueOf(SavedTimetableStatusFilterComboBox))
            && (MockFilterHelper.IsAllOption(ValueOf(SavedTimetableAuthorFilterComboBox)) || row.Author == ValueOf(SavedTimetableAuthorFilterComboBox))
            && (ValueOf(SavedTimetableErrorFilterComboBox) == "전체" || (ValueOf(SavedTimetableErrorFilterComboBox) == "오류 있음" ? row.ErrorCount > 0 : row.ErrorCount == 0))
            && (ValueOf(SavedTimetableWarningFilterComboBox) == "전체" || (ValueOf(SavedTimetableWarningFilterComboBox) == "경고 있음" ? row.WarningCount > 0 : row.WarningCount == 0));
    }

    private void Detail()
    {
        var row = SelectedTimetable;
        SavedTimetableDetailSelectionEmptyState.Visibility = row is null ? Visibility.Visible : Visibility.Collapsed;
        SavedTimetableDetailContentPanel.Visibility = row is null ? Visibility.Collapsed : Visibility.Visible;

        if (row is null)
        {
            SavedTimetablePreviewGrid.SetGrid((TimetableGridViewModel?)null, "저장 시간표");
            return;
        }

        SavedTimetableDetailName.Text = row.Name;
        SavedTimetableDetailInfo.Text =
            $"{row.Id}\n" +
            $"{row.Status} · {row.Department}\n" +
            $"수업 배정 {row.AssignmentCount}개 · Cross {row.CrossLinkCount}개\n" +
            $"오류 {row.ErrorCount} · 경고 {row.WarningCount}\n" +
            $"생성 {row.Record.CreatedAt:yyyy-MM-dd HH:mm}";
        RenderPreview(row);
    }

    private void RenderPreview(SavedTimetableDisplayRow row)
    {
        var snapshot = SchedulerDisplayText.ResolveSavedSnapshot(row.Record.SnapshotJson);
        if (snapshot.Courses.Count == 0)
            snapshot = _context.Workspace.SchedulingSnapshot();

        _previewGrid.Render(
            SchedulerDisplayText.SavedAssignments(row.Record),
            snapshot.Courses,
            professors: snapshot.Professors,
            rooms: snapshot.Rooms,
            schedulePolicy: snapshot.SchedulePolicy,
            lunchPeriodsByDay: row.Record.LunchPeriodsByDay);
        SavedTimetablePreviewGrid.SetGrid(_previewGrid, row.Name);
    }

    private void Search_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => Apply();
    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) => Apply();

    private void Reset_Click(object sender, RoutedEventArgs args)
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

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        InitializeFilterOptions();
        Apply();
    }
}
