using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Domain;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ExcelImportPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private string? _selectedPath;
    private ExcelImportPreview? _preview;
    private bool _isImporting;
    private bool _returnToSavedTimetableList;

    public ObservableCollection<ExcelPreviewRow> PreviewRows { get; } = new();

    public ExcelImportPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        ExcelDropZone.Click += SelectExcelFileButton_Click;
        SelectExcelFileButton.Click += SelectExcelFileButton_Click;
        ExecuteExcelImportButton.Click += ExecuteExcelImportButton_Click;
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _returnToSavedTimetableList = e.Parameter is ExcelImportRequest;
        if (e.Parameter is ExcelImportRequest request && File.Exists(request.FilePath))
            SetSelectedFile(request.FilePath);
    }

    private async void SelectExcelFileButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".xlsx");
        if (App.MainWindow is not null)
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));

        var file = await picker.PickSingleFileAsync();
        if (file is null)
            return;

        SetSelectedFile(file.Path);
    }

    private async void SaveTemplateButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileSavePicker { SuggestedFileName = "개설강좌_입력양식" };
            picker.FileTypeChoices.Add("Excel 통합 문서", new List<string> { ".xlsx" });
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
            var file = await picker.PickSaveFileAsync();
            if (file is null) return;
            TimetableScheduler.Data.XlsxLoader.SaveTemplate(file.Path);
            ShowStatus(InfoBarSeverity.Success, "입력 양식을 저장했습니다. 작성 안내를 읽고 예시를 실제 수업으로 바꿔 주세요.");
        }
        catch (Exception exception) { ShowStatus(InfoBarSeverity.Error, exception.Message); }
    }

    private void ExcelDropZone_DragOver(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Copy;
        e.DragUIOverride.Caption = "Excel 파일 가져오기";
        e.Handled = true;
    }

    private async void ExcelDropZone_Drop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
            return;

        try
        {
            var items = await e.DataView.GetStorageItemsAsync();
            var file = items.OfType<StorageFile>()
                .FirstOrDefault(item => string.Equals(item.FileType, ".xlsx", StringComparison.OrdinalIgnoreCase));
            if (file is null)
            {
                ShowStatus(InfoBarSeverity.Warning, "지원하는 .xlsx 파일을 놓아 주세요.");
                return;
            }

            SetSelectedFile(file.Path);
            ExecuteExcelImportButton_Click(this, new RoutedEventArgs());
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, $"Excel 파일을 열지 못했습니다: {ex.Message}");
        }
    }

    private void SetSelectedFile(string path)
    {
        _selectedPath = path;
        SelectedExcelFileText.Text = Path.GetFileName(path);
        ExcelDropZone.Visibility = Visibility.Collapsed;
        ExcelPreviewPanel.Visibility = Visibility.Visible;
        _preview = _context.Workspace.PrepareExcelImport(path);
        ExcelPreviewCounts.Visibility = Visibility.Visible;
        ExcelCourseCountText.Text = $"교과목 {_preview.CourseCount}개";
        ExcelProfessorCountText.Text = $"교수 {_preview.ProfessorCount}명";
        ExcelRoomCountText.Text = $"강의실 {_preview.RoomCount}개";
        BuildPreviewRows(_preview);

        ExcelPreviewIssuesText.Text = string.Join(
            Environment.NewLine,
            _preview.Issues.Select(issue => $"{issue.Severity}: {issue.Message}"));
        ExcelPreviewIssuesPanel.Visibility = _preview.Issues.Count == 0
            ? Visibility.Collapsed
            : Visibility.Visible;

        if (_preview.CanApply)
        {
            ShowStatus(
                InfoBarSeverity.Success,
                $"파일 분석이 완료되었습니다. 아래 미리보기에서 데이터를 확인해 주세요. 경고 {_preview.WarningCount}건.");
        }
        else
        {
            ShowStatus(
                InfoBarSeverity.Error,
                $"미리보기 오류 {_preview.ErrorCount}건: {_preview.Issues.First().Message}");
        }

        ExecuteExcelImportButton.IsEnabled = _preview.CanApply;
        ToolTipService.SetToolTip(ExecuteExcelImportButton, "미리보기 내용을 현재 프로젝트에 안전하게 적용합니다.");
    }

    /// <summary>
    /// Shows only what the parser already produced; it reports issues for the file, not per row,
    /// so the preview has no status column. The file course code is not shown either: the
    /// loader remaps it onto a sequential internal id, so the parsed value is not what the
    /// user typed in the sheet.
    /// </summary>
    private void BuildPreviewRows(ExcelImportPreview preview)
    {
        PreviewRows.Clear();
        if (preview.ParsedData is null)
            return;

        var professorNames = preview.ParsedData.Professors
            .GroupBy(professor => professor.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Name, StringComparer.Ordinal);

        foreach (var course in preview.ParsedData.Courses)
            PreviewRows.Add(new ExcelPreviewRow(course, professorNames));

        Bindings.Update();
    }

    private void ShowStatus(InfoBarSeverity severity, string message)
    {
        ExcelImportInfoBar.Severity = severity;
        ExcelImportInfoBar.Message = message;
        ExcelImportInfoBar.IsOpen = true;
    }

    private void ExecuteExcelImportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isImporting || _preview is null || !_preview.CanApply)
            return;
        try
        {
            _isImporting = true;
            ExecuteExcelImportButton.IsEnabled = false;
            _context.Workspace.ApplyExcelImport(_preview);
            _context.RefreshInput();
            _context.InvalidateReadinessIssues();
            ShowStatus(InfoBarSeverity.Success, "미리보기 내용을 현재 프로젝트에 적용했습니다.");
            NavigationService.Instance.NavigateReplacingCurrent(
                _returnToSavedTimetableList ? AppRoute.SavedTimetable : AppRoute.ProjectReadiness);
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, $"가져오기에 실패했습니다: {ex.Message}");
            ExecuteExcelImportButton.IsEnabled = _preview.CanApply;
        }
        finally { _isImporting = false; }
    }
}

public sealed class ExcelPreviewRow
{
    public ExcelPreviewRow(Course course, IReadOnlyDictionary<string, string> professorNames)
    {
        Name = course.Name;
        ProfessorName = professorNames.TryGetValue(course.ProfessorId, out var name) && !string.IsNullOrWhiteSpace(name)
            ? name
            : "미지정";
        Department = string.IsNullOrWhiteSpace(course.Department) ? "-" : course.Department;
        GradeText = course.Grade > 0 ? $"{course.Grade}학년" : "-";
        SectionText = course.SectionLabel;
        HoursText = $"{course.HoursPerWeek}시간";
        CourseType = string.IsNullOrWhiteSpace(course.CourseType) ? "-" : course.CourseType;
    }

    public string Name { get; }
    public string ProfessorName { get; }
    public string Department { get; }
    public string GradeText { get; }
    public string SectionText { get; }
    public string HoursText { get; }
    public string CourseType { get; }
}

public sealed record ExcelImportRequest(string FilePath);
