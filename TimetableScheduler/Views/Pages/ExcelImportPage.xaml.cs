using System;
using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel;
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

    public ExcelImportPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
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

    private void SetSelectedFile(string path)
    {
        _selectedPath = path;
        SelectedExcelFileText.Text = Path.GetFileName(path);
        ExcelDropZone.Visibility = Visibility.Collapsed;
        _preview = _context.Workspace.PrepareExcelImport(path);
        ExcelPreviewCountsText.Text = $"교과목 {_preview.CourseCount}개 · 교수 {_preview.ProfessorCount}명 · 강의실 {_preview.RoomCount}개";
        ExcelPreviewIssuesText.Text = _preview.Issues.Count == 0
            ? "오류 0건 · 경고 0건 · 적용할 수 있습니다."
            : string.Join(Environment.NewLine, _preview.Issues.Select(issue => $"{issue.Severity}: {issue.Message}"));
        ExcelImportStatusText.Text = _preview.CanApply
            ? $"미리보기: 교과목 {_preview.CourseCount} · 교수 {_preview.ProfessorCount} · 강의실 {_preview.RoomCount} · 오류 0 · 경고 {_preview.WarningCount}. 적용은 다음 단계에서 수행됩니다."
            : $"미리보기 오류 {_preview.ErrorCount}건: {_preview.Issues.First().Message}";
        ExecuteExcelImportButton.IsEnabled = _preview.CanApply;
        ToolTipService.SetToolTip(ExecuteExcelImportButton, "미리보기 내용을 현재 프로젝트에 안전하게 적용합니다.");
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
            ExcelImportStatusText.Text = "미리보기 내용을 현재 프로젝트에 적용했습니다.";
            NavigationService.Instance.NavigateReplacingCurrent(
                _returnToSavedTimetableList ? AppRoute.SavedTimetable : AppRoute.ProjectReadiness);
        }
        catch (Exception ex)
        {
            ExcelImportStatusText.Text = $"가져오기에 실패했습니다: {ex.Message}";
            ExecuteExcelImportButton.IsEnabled = _preview.CanApply;
        }
        finally { _isImporting = false; }
    }
}

public sealed record ExcelImportRequest(string FilePath);
