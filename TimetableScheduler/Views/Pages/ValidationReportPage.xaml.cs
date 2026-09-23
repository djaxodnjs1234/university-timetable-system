using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ValidationReportPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isInitialized;
    private bool _isApplyingFilters;
    private bool _isRestoringSelection;

    public ObservableCollection<ReadinessIssueDisplayRow> FilteredValidationIssues { get; } = new();
    public ReadinessIssueDisplayRow? SelectedValidationIssue { get; private set; }

    public ValidationReportPage()
    {
        InitializeComponent();
        InitializeFilterOptions();
        _isInitialized = true;
        Apply();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        InitializeFilterOptions();
        Apply();
    }

    private void InitializeFilterOptions()
    {
        var rows = SourceRows();
        SetOptions(ValidationSeverityFilterComboBox, rows.Select(row => row.Severity).Distinct().OrderBy(text => text));
        SetOptions(ValidationRuleFilterComboBox, rows.Select(row => row.RuleCode).Distinct().OrderBy(text => text));
        SetOptions(ValidationTargetTypeFilterComboBox, rows.Select(row => row.TargetType).Distinct().OrderBy(text => text));
        SetOptions(ValidationStatusFilterComboBox, rows.Select(row => row.Status).Distinct().OrderBy(text => text));
    }

    private IReadOnlyList<ReadinessIssueDisplayRow> SourceRows()
    {
        var currentTimetableId = _context.CurrentTimetableId;
        return _context.Workspace.SavedTimetables
            .Where(timetable => string.Equals(timetable.Id, currentTimetableId, StringComparison.Ordinal))
            .SelectMany(BuildTimetableRows)
            .ToList();
    }

    private IReadOnlyList<ReadinessIssueDisplayRow> BuildTimetableRows(TimetableScheduler.Data.SavedTimetableRecord timetable)
    {
        var assignments = timetable.Assignments
            .Select(row => new TimetableScheduler.Solver.SolutionAssignment(row.CourseId, row.Day, row.Period, row.RoomId, row.AssignmentId ?? ""))
            .ToList();
        var rows = TimetableScheduler.ViewModel.TimetableValidator
            .Validate(_context.Workspace, assignments, timetable.LunchPeriodsByDay)
            .Select((issue, index) => new ReadinessIssueDisplayRow
            {
                Id = $"timetable:{timetable.Id}:{index}",
                TimetableId = timetable.Id,
                Title = issue.IsError ? "시간표 오류" : "시간표 경고",
                RuleCode = issue.Code,
                TargetType = "시간표",
                TargetDisplay = $"{timetable.Name} · {issue.CourseId ?? issue.RoomId ?? "-"}",
                LocationDisplay = issue.Day.HasValue ? $"{issue.Day.Value + 1}일 · {issue.Period}교시" : "-",
                Description = issue.Description,
                Severity = issue.IsError ? "오류" : "경고",
                Status = issue.IsError ? "미해결" : "확인 필요",
                BlocksSave = issue.IsError,
            }).ToList();

        if (rows.Count > 0)
            return rows;

        return new[]
        {
            new ReadinessIssueDisplayRow
            {
                Id = $"timetable:{timetable.Id}:valid",
                TimetableId = timetable.Id,
                Title = timetable.Name,
                RuleCode = "VALID",
                TargetType = "시간표",
                TargetDisplay = timetable.Name,
                LocationDisplay = "저장 시간표",
                Description = "최종 검증 통과: 저장과 확정을 차단하는 시간표 오류가 없습니다.",
                Severity = "정보",
                Status = "확정 가능",
                BlocksSave = false,
            }
        };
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
            var activeTimetable = _context.SelectSavedTimetable(_context.CurrentTimetableId);
            var activeTimetableId = activeTimetable?.Id;
            ValidationReportHeader.Title = activeTimetable?.Name ?? "최종 검증 보고서";
            var previous = SelectedValidationIssue?.Id;
            var rows = SourceRows();

            ValidationErrorCountText.Text = rows.Count(row => row.BlocksSave).ToString();
            ValidationWarningCountText.Text = rows.Count(row => !row.BlocksSave && row.RuleCode is not ("READY" or "VALID")).ToString();
            ValidationInfoCountText.Text = rows.Count(row => row.RuleCode is "READY" or "VALID").ToString();
            ValidationBlocksSaveCountText.Text = rows.Count(row => row.BlocksSave).ToString();
            ErrorSummaryTile.Value = $"{ValidationErrorCountText.Text}건";
            WarningSummaryTile.Value = $"{ValidationWarningCountText.Text}건";
            InfoSummaryTile.Text = $"검증 통과 {ValidationInfoCountText.Text}건";
            UpdateFinalizationState(rows);

            var query = rows.Where(row =>
                Contains(row.SearchText, ValidationSearchBox.Text)
                && (IsAll(V(ValidationSeverityFilterComboBox)) || row.Severity == V(ValidationSeverityFilterComboBox))
                && (IsAll(V(ValidationRuleFilterComboBox)) || row.RuleCode == V(ValidationRuleFilterComboBox))
                && (IsAll(V(ValidationTargetTypeFilterComboBox)) || row.TargetType == V(ValidationTargetTypeFilterComboBox))
                && (IsAll(V(ValidationStatusFilterComboBox)) || row.Status == V(ValidationStatusFilterComboBox))
                && MatchesBlocked(row.BlocksSave, V(ValidationBlocksSaveFilterComboBox)));

            FilteredValidationIssues.Clear();
            foreach (var row in query)
                FilteredValidationIssues.Add(row);

            ValidationResultCountText.Text = $"전체 {rows.Count}개 중 {FilteredValidationIssues.Count}개 표시";
            var selected = FilteredValidationIssues.FirstOrDefault(row => row.TimetableId == activeTimetableId)
                ?? FilteredValidationIssues.FirstOrDefault(row => row.Id == previous)
                ?? FilteredValidationIssues.FirstOrDefault();
            _isRestoringSelection = true;
            SelectedValidationIssue = selected;
            ValidationIssueListView.SelectedItem = selected;
            _isRestoringSelection = false;

            ValidationIssueListView.Visibility = FilteredValidationIssues.Count == 0
                ? Microsoft.UI.Xaml.Visibility.Collapsed
                : Microsoft.UI.Xaml.Visibility.Visible;
            ValidationIssueEmptyState.Visibility = FilteredValidationIssues.Count == 0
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
        var row = SelectedValidationIssue;
        ValidationIssueDetailSelectionEmptyState.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Visible
            : Microsoft.UI.Xaml.Visibility.Collapsed;
        ValidationIssueDetailContentPanel.Visibility = row is null
            ? Microsoft.UI.Xaml.Visibility.Collapsed
            : Microsoft.UI.Xaml.Visibility.Visible;

        if (row is null)
            return;

        ValidationIssueDetailSeverityBadge.Value = row.Severity;
        ValidationIssueDetailSeverityBadge.Variant = row.Severity switch
        {
            "오류" => "Error",
            "경고" => "Warning",
            _ => "Info",
        };
        ValidationIssueDetailName.Text = row.Title;
        ValidationIssueDetailDescription.Text = row.Description;
        ValidationIssueDetailTargetText.Text = $"{row.TargetType}: {row.TargetDisplay}";
        ValidationIssueDetailLocationText.Text = row.LocationDisplay;
        ValidationIssueDetailResolutionText.Text = row.ResolutionHint;
        ValidationIssueDetailStateText.Text =
            $"{(row.BlocksSave ? "저장 차단" : "저장 가능")} · {row.Status}";
    }

    private static bool Contains(string? source, string? query) =>
        string.IsNullOrWhiteSpace(query)
        || source?.Contains(query.Trim(), StringComparison.CurrentCultureIgnoreCase) == true;

    private static bool IsAll(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || value.Contains("전체", StringComparison.CurrentCultureIgnoreCase)
        || value.Contains("모든", StringComparison.CurrentCultureIgnoreCase);

    private static bool MatchesBlocked(bool actual, string? option)
    {
        if (IsAll(option))
            return true;

        return option switch
        {
            not null when option.Contains("차단", StringComparison.CurrentCultureIgnoreCase) => actual,
            not null when option.Contains("가능", StringComparison.CurrentCultureIgnoreCase) => !actual,
            _ => true,
        };
    }

    private void Search_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
        Apply();

    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs args) =>
        Apply();

    private void Reset_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs args)
    {
        ValidationSearchBox.Text = "";
        foreach (var comboBox in new[]
                 {
                     ValidationSeverityFilterComboBox,
                     ValidationRuleFilterComboBox,
                     ValidationTargetTypeFilterComboBox,
                     ValidationStatusFilterComboBox,
                     ValidationBlocksSaveFilterComboBox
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

        SelectedValidationIssue = ValidationIssueListView.SelectedItem as ReadinessIssueDisplayRow;
        Detail();
    }

    private void UpdateFinalizationState(IReadOnlyList<ReadinessIssueDisplayRow> rows)
    {
        var timetable = _context.SelectSavedTimetable(_context.CurrentTimetableId);
        var selectedRows = rows.Where(row => row.TimetableId == timetable?.Id).ToList();
        var hasErrors = selectedRows.Any(row => row.BlocksSave);
        var finalizedTimetableId = _context.Workspace.FinalizedTimetableId;
        var isSelectedTimetableFinalized = string.Equals(finalizedTimetableId, timetable?.Id, StringComparison.Ordinal);
        FinalizeTimetableButton.Content = isSelectedTimetableFinalized
            ? "확정 취소"
            : "확정";
        FinalizeTimetableButton.IsEnabled = timetable is not null
            && (isSelectedTimetableFinalized
                || (!hasErrors && string.IsNullOrWhiteSpace(finalizedTimetableId)));

        if (timetable is null)
        {
            FinalizationStatusText.Text = "확정할 저장 시간표가 없습니다.";
            return;
        }

        FinalizationStatusText.Text = hasErrors
            ? "오류를 해결한 뒤 확정할 수 있습니다."
            : string.Equals(finalizedTimetableId, timetable.Id, StringComparison.Ordinal)
                ? "이 프로젝트의 확정 시간표입니다."
                : !string.IsNullOrWhiteSpace(finalizedTimetableId)
                    ? "이 프로젝트에는 이미 다른 확정 시간표가 있습니다."
                    : "오류가 없어 확정할 수 있습니다.";
    }

    private void FinalizeTimetableButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        try
        {
            var timetable = _context.SelectSavedTimetable(_context.CurrentTimetableId);
            if (timetable is not null
                && string.Equals(_context.Workspace.FinalizedTimetableId, timetable.Id, StringComparison.Ordinal))
            {
                if (_context.UnfinalizeSelectedSavedTimetable())
                {
                    FinalizationStatusText.Text = "시간표 확정을 취소했습니다.";
                    Apply();
                }
                return;
            }

            var rows = SourceRows();
            if (rows.Any(row => row.TimetableId == timetable?.Id && row.BlocksSave))
            {
                FinalizationStatusText.Text = "오류를 해결한 뒤 확정할 수 있습니다.";
                return;
            }

            if (!_context.FinalizeSelectedSavedTimetable())
            {
                FinalizationStatusText.Text = "확정할 저장 시간표가 없습니다.";
                return;
            }

            FinalizationStatusText.Text = "시간표를 확정했습니다.";
            Apply();
        }
        catch (Exception ex)
        {
            FinalizationStatusText.Text = ex.Message;
        }
    }

    private void ReturnToViewerButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
        TimetableScheduler.Services.NavigationService.Instance.Navigate(TimetableScheduler.Navigation.AppRoute.TimetableViewer);
}
