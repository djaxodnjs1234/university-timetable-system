using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ExcelImportPage : Page
{
    private readonly SchedulerAppContext _context;
    private string? _selectedPath;

    public ExcelImportPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();

        SelectExcelFileButton.Click += async (_, _) => await SelectExcelFileAsync();
        ExecuteExcelImportButton.Click += async (_, _) => await ExecuteImportAsync();
        CancelExcelImportButton.Click += (_, _) => NavigationService.Instance.GoBack();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        RefreshSummary();
    }

    private void RefreshSummary()
    {
        CurrentWorkspaceSummaryText.Text =
            $"교과목 {_context.Workspace.Courses.Count}개\n" +
            $"교수 {_context.Workspace.Professors.Count}명\n" +
            $"강의실 {_context.Workspace.Rooms.Count}개\n" +
            $"저장 시간표 {_context.Workspace.SavedTimetables.Count}개";
        ExecuteExcelImportButton.IsEnabled = !string.IsNullOrWhiteSpace(_selectedPath);
    }

    private async Task SelectExcelFileAsync()
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };
        picker.FileTypeFilter.Add(".xlsx");
        picker.FileTypeFilter.Add(".xls");
        InitializePicker(picker);

        var file = await picker.PickSingleFileAsync();
        if (file == null)
            return;

        _selectedPath = file.Path;
        SelectedExcelFileText.Text = file.Path;
        ImportStatusText.Text = "가져오기를 실행하면 현재 작업 데이터가 선택한 Excel 내용으로 교체됩니다.";
        RefreshSummary();
    }

    private async Task ExecuteImportAsync()
    {
        if (string.IsNullOrWhiteSpace(_selectedPath))
            return;

        var confirmed = await ConfirmAsync(
            "Excel 가져오기 확인",
            "현재 교과목, 교수, 강의실, 편성 조건이 선택한 Excel 내용으로 교체됩니다. 계속할까요?",
            "가져오기");
        if (!confirmed)
            return;

        try
        {
            _context.Workspace.ImportFromXlsx(_selectedPath);
            _context.RefreshInput();
            _context.RefreshSelection();
            ImportStatusText.Text = "Excel 가져오기를 완료했습니다.";
            RefreshSummary();
            await ShowMessageAsync("가져오기 완료", "Excel 데이터를 작업 공간에 반영했습니다.");
        }
        catch (Exception ex)
        {
            ImportStatusText.Text = $"Excel 가져오기 실패: {ex.Message}";
            await ShowMessageAsync("가져오기 실패", ex.Message);
        }
    }

    private async Task<bool> ConfirmAsync(string title, string message, string primaryButtonText)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = message,
            PrimaryButtonText = primaryButtonText,
            CloseButtonText = "취소",
            DefaultButton = ContentDialogButton.Primary
        };

        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary;
    }

    private async Task ShowMessageAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = message,
            CloseButtonText = "확인",
            DefaultButton = ContentDialogButton.Close
        };
        await dialog.ShowAsync();
    }

    private static void InitializePicker(object picker)
    {
        if (App.MainWindow == null)
            return;

        var hwnd = WindowNative.GetWindowHandle(App.MainWindow);
        InitializeWithWindow.Initialize(picker, hwnd);
    }
}
