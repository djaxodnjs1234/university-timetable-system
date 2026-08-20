using System;
using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ExcelImportPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private string? _selectedPath;
    private bool _isImporting;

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
        ExcelImportStatusText.Text = "파일을 선택했습니다. 가져오기를 누르면 현재 입력 데이터가 파일 내용으로 교체됩니다.";
        ExecuteExcelImportButton.IsEnabled = true;
        ToolTipService.SetToolTip(ExecuteExcelImportButton, "선택한 파일을 현재 프로젝트에 가져옵니다.");
    }

    private void ExecuteExcelImportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isImporting || string.IsNullOrWhiteSpace(_selectedPath))
            return;

        _isImporting = true;
        ExecuteExcelImportButton.IsEnabled = false;
        SelectExcelFileButton.IsEnabled = false;
        ExcelImportStatusText.Text = "가져오는 중입니다…";
        try
        {
            _context.Workspace.ImportFromXlsx(_selectedPath);
            _context.RefreshWorkspace(force: true);
            _context.RefreshInput();
            _context.InvalidateReadinessIssues();
            ExcelImportStatusText.Text = "가져오기가 완료되었습니다. 준비 상태에서 결과를 확인하세요.";
            NavigationService.Instance.Navigate(AppRoute.ProjectReadiness);
        }
        catch (Exception ex)
        {
            ExcelImportStatusText.Text = $"가져오기에 실패했습니다: {ex.Message}";
            ExecuteExcelImportButton.IsEnabled = true;
        }
        finally
        {
            _isImporting = false;
            SelectExcelFileButton.IsEnabled = true;
        }
    }
}

public sealed record ExcelImportRequest(string FilePath);
