using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;
using TimetableScheduler.ViewModel;
using Windows.System;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ExportPage : Page
{
    private const double DefaultVisualZoomScale = 0.4;

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private readonly UnifiedTimetableViewModel _previewGrid = new() { ExpandAllGrades = false };
    private SavedTimetableRecord? _record;
    private AppData _snapshot = AppData.Empty();

    public ExportPage()
    {
        InitializeComponent();
        ExportTimetablePreviewGrid.FitToAvailableWidth = true;
        ExportTimetablePreviewGrid.FitRowsToAvailableHeight = true;
        ExportTimetablePreviewGrid.ZoomScale = DefaultVisualZoomScale;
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
            ExportFileNameTextBox.Text = "시간표";
            ExportFileFormatText.Text = "파일 형식: Excel (.xlsx)";
            ExportStatusText.Text = "내보낼 저장 시간표가 없습니다.";
            ExportAssignmentCountText.Text = "수업 -";
            ExportTimetablePreviewGrid.MinimumTimetableColumns = 0;
            ExportTimetablePreviewGrid.SetGrid((UnifiedTimetableViewModel?)null, "");
            ExecuteExportButton.IsEnabled = false;
            PreviewExportButton.IsEnabled = false;
            ShowInfo("저장 시간표를 먼저 생성하거나 선택해 주세요.", InfoBarSeverity.Warning);
            return;
        }

        _snapshot = ResolveSnapshot(_record);
        var assignments = SchedulerDisplayText.SavedAssignments(_record);
        _previewGrid.Render(
            assignments,
            _snapshot.Courses,
            _snapshot.Professors,
            _snapshot.Rooms,
            _snapshot.SchedulePolicy,
            _record.LunchPeriodsByDay);
        ExportTimetablePreviewGrid.MinimumTimetableColumns = _previewGrid.DayGroups
            .Sum(group => Math.Max(1, group.TotalWidth));
        ExportTimetablePreviewGrid.SetGrid(_previewGrid, "");

        ExportFileNameTextBox.Text = SafeFileBaseName(_record.Name);
        ExportFileFormatText.Text = "파일 형식: Excel (.xlsx)";
        ExportAssignmentCountText.Text = $"수업 {_record.Assignments.Count}개";
        var blockingCount = _context.Workspace.ValidateSavedTimetable(
            _record, checkProfessorPreferences: !_context.IsFinalizedTimetableCollectionActive)
            .Count(issue => issue.IsError);
        ExportStatusText.Text = blockingCount > 0
            ? $"시간표 오류 {blockingCount}건이 있습니다. 경고를 확인한 뒤 내보낼 수 있습니다."
            : $"{_record.Name}를 Excel 통합 문서로 내보낼 수 있습니다.";
        ExecuteExportButton.IsEnabled = true;
        PreviewExportButton.IsEnabled = !_context.IsFinalizedTimetableCollectionActive;
        ExportInfoBar.IsOpen = false;
    }

    private AppData ResolveSnapshot(SavedTimetableRecord record)
    {
        var snapshot = SchedulerDisplayText.ResolveSavedSnapshot(record.SnapshotJson);
        return snapshot.Courses.Count == 0
            ? _context.Workspace.SchedulingSnapshot()
            : snapshot;
    }

    private bool HasRecord(out SavedTimetableRecord record)
    {
        record = _record!;
        if (record is not null)
            return true;

        ShowInfo("저장 시간표를 먼저 선택해 주세요.", InfoBarSeverity.Warning);
        return false;
    }

    private async void ExecuteExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ExecuteExportButton.IsEnabled || !HasRecord(out var record))
            return;
        ExecuteExportButton.IsEnabled = false;
        try
        {
            var warning = TimetableExportWarning.BuildMessage(_context.Workspace.ValidateSavedTimetable(
                record, checkProfessorPreferences: !_context.IsFinalizedTimetableCollectionActive), record.StagedBlocks.Count);
            if (warning is not null)
            {
                var result = await new ContentDialog
                {
                    Title = "오류가 있는 시간표를 내보냅니다",
                    Content = new ScrollViewer
                    {
                        MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                        Content = new TextBlock { Text = warning, TextWrapping = TextWrapping.Wrap }
                    },
                    PrimaryButtonText = "계속 내보내기", CloseButtonText = "취소",
                    DefaultButton = ContentDialogButton.Close, XamlRoot = XamlRoot
                }.ShowAsync();
                if (result != ContentDialogResult.Primary)
                {
                    AppDiagnostics.RecordEvent("Excel 내보내기 경고 취소");
                    return;
                }
            }

            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                SuggestedFileName = SafeFileBaseName(ExportFileNameTextBox.Text)
            };
            picker.FileTypeChoices.Add("Excel 통합 문서", new List<string> { ".xlsx" });
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));

            var file = await picker.PickSaveFileAsync();
            if (file is null)
                return;

            FormattedTimetableExporter.Export(
                record.Name,
                record.Assignments,
                _snapshot.Courses,
                _snapshot.Professors,
                file.Path,
                _snapshot.Rooms,
                schedulePolicy: _snapshot.SchedulePolicy,
                lunchPeriodsByDay: record.LunchPeriodsByDay);
            AppDiagnostics.RecordEvent("Excel 내보내기 완료", $"Assignments={record.Assignments.Count}; Warning={warning is not null}");

            var fileName = Path.GetFileName(file.Path);
            ExportStatusText.Text = $"Excel 파일을 저장했습니다: {fileName}";
            _context.RecordActivity(
                "내보내기",
                record.Name,
                $"Excel 파일을 저장했습니다: {fileName}",
                AppRoute.Export,
                record.Id);
            try
            {
                await Launcher.LaunchFileAsync(file);
            }
            catch { }
            NavigationService.Instance.Navigate(
                AppRoute.SavedTimetable,
                _context.IsFinalizedTimetableCollectionActive
                    ? new FinalizedTimetableCollectionRequest()
                    : null);
        }
        catch (Exception ex)
        {
            AppDiagnostics.Record(ex, "Excel 내보내기 실패");
            ExportStatusText.Text = ex.Message;
            ShowInfo($"내보내기 중 오류가 발생했습니다. {ex.Message}", InfoBarSeverity.Error);
        }
        finally { ExecuteExportButton.IsEnabled = true; }
    }

    private void PreviewExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_context.IsFinalizedTimetableCollectionActive || !HasRecord(out var record))
            return;

        _context.StartManualEditFromSavedTimetable(record);
        NavigationService.Instance.Navigate(AppRoute.ManualEdit);
    }

    private void CancelExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_context.IsFinalizedTimetableCollectionActive)
        {
            NavigationService.Instance.Navigate(AppRoute.SavedTimetable, new FinalizedTimetableCollectionRequest());
            return;
        }

        if (!NavigationService.Instance.GoBack())
            NavigationService.Instance.Navigate(AppRoute.TimetableViewer);
    }

    private void ShowInfo(string message, InfoBarSeverity severity)
    {
        ExportInfoBar.Message = message;
        ExportInfoBar.Severity = severity;
        ExportInfoBar.IsOpen = true;
    }

    private static string SafeFileBaseName(string? value)
    {
        var name = string.IsNullOrWhiteSpace(value) ? "시간표" : value.Trim();
        foreach (var invalid in Path.GetInvalidFileNameChars())
            name = name.Replace(invalid, '_');
        return string.IsNullOrWhiteSpace(name) ? "시간표" : name;
    }
}
