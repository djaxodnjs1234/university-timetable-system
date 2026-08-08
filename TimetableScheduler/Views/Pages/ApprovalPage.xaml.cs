using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ApprovalPage : Page
{
    private const double DefaultVisualZoomScale = 0.7;

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly UnifiedTimetableViewModel _previewGrid = new() { ExpandAllGrades = true };
    private SavedTimetableRecord? _record;
    private AppData _snapshot = AppData.Empty();

    public ApprovalPage()
    {
        InitializeComponent();
        ApprovalDatePicker.Date = DateTimeOffset.Now;
        Render();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        Render();
    }

    private void Render()
    {
        _record = _context.SelectSavedTimetable(
            _context.Selection.SelectedTimetable?.Id
            ?? _context.LastGeneratedTimetable?.Id);

        if (_record is null)
        {
            _snapshot = AppData.Empty();
            ApprovalSummaryText.Text = "승인할 저장 시간표가 없습니다.";
            ApprovalStateText.Text = "";
            ApprovalTimetableGrid.MinimumTimetableColumns = 0;
            ApprovalTimetableGrid.SetGrid((UnifiedTimetableViewModel?)null, "");
            SetApprovalControlsEnabled(false);
            ShowInfo("저장 시간표를 먼저 생성하거나 선택해 주세요.", InfoBarSeverity.Warning);
            return;
        }

        _snapshot = ResolveSnapshot(_record);
        var savedRow = new SavedTimetableDisplayRow(_record, _context.Workspace, () => _snapshot);
        var assignments = SchedulerDisplayText.SavedAssignments(_record);

        _previewGrid.Render(
            assignments,
            _snapshot.Courses,
            _snapshot.Professors,
            _snapshot.Rooms,
            _snapshot.SchedulePolicy,
            _record.LunchPeriodsByDay);
        ApprovalTimetableGrid.MinimumTimetableColumns = _previewGrid.DayGroups
            .Sum(group => Math.Max(1, group.TotalWidth));
        ApprovalTimetableGrid.ZoomScale = DefaultVisualZoomScale;
        ApprovalTimetableGrid.SetGrid(_previewGrid, "");

        ApprovalSummaryText.Text =
            $"{_record.Name} · 만든 날짜 {_record.CreatedAt:yyyy-MM-dd HH:mm} · 수업 {savedRow.AssignmentCount}개 · " +
            $"오류 {savedRow.ErrorCount}건 · 경고 {savedRow.WarningCount}건";

        PopulateApprovers();
        UpdateApprovalStateText();
        SetApprovalControlsEnabled(true);
        ShowInfo("저장 시간표를 불러왔습니다. 검토 후 승인 또는 최종 확정할 수 있습니다.", InfoBarSeverity.Success);
    }

    private AppData ResolveSnapshot(SavedTimetableRecord record)
    {
        var snapshot = SchedulerDisplayText.ResolveSavedSnapshot(record.SnapshotJson);
        return snapshot.Courses.Count == 0
            ? _context.Workspace.SchedulingSnapshot()
            : snapshot;
    }

    private void PopulateApprovers()
    {
        if (ApproverComboBox.Items.Count > 0)
            return;

        ApproverComboBox.Items.Add("담당자");
        ApproverComboBox.Items.Add("학과 관리자");
        ApproverComboBox.Items.Add("학사 담당자");
        ApproverComboBox.SelectedIndex = 0;
    }

    private void UpdateApprovalStateText()
    {
        var state = _context.GetApprovalState(_record?.Id);
        ApprovalStateText.Text = state is null
            ? "현재 상태: 검토 대기"
            : $"현재 상태: {state.Status} · {state.Reviewer} · {state.UpdatedAt:yyyy-MM-dd HH:mm}";
    }

    private void SetApprovalControlsEnabled(bool isEnabled)
    {
        ApprovalReviewCommentTextBox.IsEnabled = isEnabled;
        ReviewCompletedCheckBox.IsEnabled = isEnabled;
        WarningApprovalReasonTextBox.IsEnabled = isEnabled;
        ApproverComboBox.IsEnabled = isEnabled;
        ApprovalDatePicker.IsEnabled = isEnabled;
        ViewApprovalChangesButton.IsEnabled = isEnabled;
        ComparePreviousVersionButton.IsEnabled = isEnabled;
        RequestRevisionButton.IsEnabled = isEnabled;
        RejectTimetableButton.IsEnabled = isEnabled;
        ApproveTimetableButton.IsEnabled = isEnabled;
        ConfirmTimetableButton.IsEnabled = isEnabled;
    }

    private string ReviewerName() =>
        ApproverComboBox.SelectedItem?.ToString()
        ?? "담당자";

    private string ApprovalComment()
    {
        var comment = ApprovalReviewCommentTextBox.Text?.Trim() ?? "";
        var warningReason = WarningApprovalReasonTextBox.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(warningReason))
            return comment;

        return string.IsNullOrWhiteSpace(comment)
            ? $"경고 예외 사유: {warningReason}"
            : $"{comment}\n경고 예외 사유: {warningReason}";
    }

    private bool HasRecord(out SavedTimetableRecord record)
    {
        record = _record!;
        if (record is not null)
            return true;

        ShowInfo("저장 시간표를 먼저 선택해 주세요.", InfoBarSeverity.Warning);
        return false;
    }

    private void ShowInfo(string message, InfoBarSeverity severity)
    {
        ApprovalInfoBar.Message = message;
        ApprovalInfoBar.Severity = severity;
        ApprovalInfoBar.IsOpen = true;
    }

    private void ViewApprovalChangesButton_Click(object sender, RoutedEventArgs e)
    {
        if (HasRecord(out var record))
            _context.SelectSavedTimetable(record.Id);
        NavigationService.Instance.Navigate(AppRoute.ChangeHistory);
    }

    private void ComparePreviousVersionButton_Click(object sender, RoutedEventArgs e)
    {
        if (HasRecord(out var record))
            _context.SelectSavedTimetable(record.Id);
        NavigationService.Instance.Navigate(AppRoute.TimetableViewer);
    }

    private void RequestRevisionButton_Click(object sender, RoutedEventArgs e)
    {
        if (!HasRecord(out var record))
            return;

        _context.RecordActivity(
            "수정 요청",
            record.Name,
            string.IsNullOrWhiteSpace(ApprovalComment())
                ? $"{ReviewerName()} 사용자가 수동 편집을 요청했습니다."
                : $"{ReviewerName()} 사용자가 수동 편집을 요청했습니다. 의견: {ApprovalComment()}",
            AppRoute.ManualEdit,
            record.Id);
        _context.StartManualEditFromSavedTimetable(record);
        NavigationService.Instance.Navigate(AppRoute.ManualEdit);
    }

    private void RejectTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (!HasRecord(out var record))
            return;

        _context.RejectTimetable(record, ReviewerName(), ApprovalComment());
        ReviewCompletedCheckBox.IsChecked = false;
        UpdateApprovalStateText();
        ShowInfo("시간표를 반려했습니다.", InfoBarSeverity.Warning);
    }

    private void ApproveTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (!HasRecord(out var record))
            return;
        if (ReviewCompletedCheckBox.IsChecked != true)
        {
            ShowInfo("승인하려면 검토 완료를 먼저 체크해 주세요.", InfoBarSeverity.Warning);
            return;
        }

        _context.ApproveTimetable(record, ReviewerName(), ApprovalComment());
        UpdateApprovalStateText();
        ShowInfo("시간표를 승인했습니다.", InfoBarSeverity.Success);
    }

    private void ConfirmTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (!HasRecord(out var record))
            return;
        if (ReviewCompletedCheckBox.IsChecked != true)
        {
            ShowInfo("최종 확정하려면 검토 완료를 먼저 체크해 주세요.", InfoBarSeverity.Warning);
            return;
        }

        _context.ConfirmTimetable(record, ReviewerName(), ApprovalComment());
        UpdateApprovalStateText();
        ShowInfo("시간표를 최종 확정했습니다. 내보내기 화면으로 이동합니다.", InfoBarSeverity.Success);
        NavigationService.Instance.Navigate(AppRoute.Export);
    }
}
