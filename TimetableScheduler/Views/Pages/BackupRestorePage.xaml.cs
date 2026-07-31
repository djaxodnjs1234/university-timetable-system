using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Services;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public sealed partial class BackupRestorePage : Page
{
    private readonly SchedulerAppContext _context;

    public BackupRestorePage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();

        CreateBackupNowButton.Click += async (_, _) => await CreateBackupAsync();
        RestoreFromFileButton.Click += async (_, _) => await RestoreFromFileAsync();

        BackupPathTextBlock.Text = "아직 백업 또는 불러오기 작업을 하지 않았습니다.";
        RenderWorkspaceScope();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace();
        RenderWorkspaceScope();
    }

    private async Task CreateBackupAsync()
    {
        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = $"timetable_backup_{DateTime.Now:yyyyMMdd_HHmmss}"
        };
        picker.FileTypeChoices.Add("SQLite database", new List<string> { ".db" });
        InitializePicker(picker);

        var file = await picker.PickSaveFileAsync();
        if (file == null)
            return;

        try
        {
            CachedFileManager.DeferUpdates(file);
            _context.Workspace.ExportDatabase(file.Path);
            await CachedFileManager.CompleteUpdatesAsync(file);
            BackupPathTextBlock.Text = file.Path;
            BackupRestoreInfoBar.Severity = InfoBarSeverity.Success;
            BackupRestoreInfoBar.Message = "백업 파일을 만들었습니다.";
            BackupRestoreInfoBar.IsOpen = true;
            await ShowMessageAsync("백업 완료", $"백업 파일을 만들었습니다.\n{file.Path}");
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("백업 실패", ex.Message);
        }
    }

    private async Task RestoreFromFileAsync()
    {
        var confirmed = await ConfirmAsync(
            "데이터 복원 확인",
            "선택한 백업 DB로 현재 프로젝트 데이터와 저장 시간표가 교체됩니다. 계속할까요?",
            "복원");
        if (!confirmed)
            return;

        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };
        picker.FileTypeFilter.Add(".db");
        picker.FileTypeFilter.Add(".sqlite");
        picker.FileTypeFilter.Add(".sqlite3");
        InitializePicker(picker);

        var file = await picker.PickSingleFileAsync();
        if (file == null)
            return;

        try
        {
            _context.Workspace.ImportDatabase(file.Path);
            _context.RefreshInput();
            _context.RefreshSelection();
            if (_context.Workspace.SavedTimetables.Count > 0)
                _context.StartManualEditFromSavedTimetable(_context.Workspace.SavedTimetables[0]);

            BackupPathTextBlock.Text = file.Path;
            RenderWorkspaceScope();
            BackupRestoreInfoBar.Severity = InfoBarSeverity.Success;
            BackupRestoreInfoBar.Message = "백업 DB를 불러왔습니다.";
            BackupRestoreInfoBar.IsOpen = true;
            await ShowMessageAsync("복원 완료", "백업 DB를 복원하고 작업 데이터를 다시 불러왔습니다.");
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("복원 실패", ex.Message);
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

    private void RenderWorkspaceScope()
    {
        BackupCourseMetric.Value = _context.Workspace.Courses.Count.ToString();
        BackupProfessorMetric.Value = _context.Workspace.Professors.Count.ToString();
        BackupSavedMetric.Value = _context.Workspace.SavedTimetables.Count.ToString();
    }
}
