using System;
using System.Collections.Generic;
using System.Linq;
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
        var projectName = CurrentProjectName();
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
            BackupRestoreInfoBar.Message = $"'{projectName}' 프로젝트의 백업 파일을 만들었습니다.";
            BackupRestoreInfoBar.IsOpen = true;
            await ShowMessageAsync("백업 완료", $"'{projectName}' 프로젝트를 백업했습니다.\n{file.Path}");
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("백업 실패", ex.Message);
        }
    }

    private async Task RestoreFromFileAsync()
    {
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
            var project = _context.Workspace.InspectProjectBackup(file.Path);
            var replacesExisting = _context.Workspace.LoadProjects().Any(item => item.Id == project.Id);
            var action = replacesExisting
                ? $"'{project.Name}' 프로젝트의 현재 데이터가 백업 내용으로 교체됩니다."
                : $"'{project.Name}' 프로젝트가 백업에서 추가됩니다.";
            var confirmed = await ConfirmAsync(
                "프로젝트 복원 확인",
                $"{action}\n다른 프로젝트와 앱 설정은 유지됩니다. 계속할까요?",
                "복원");
            if (!confirmed)
                return;

            _context.Workspace.RestoreProjectDatabase(file.Path);
            _context.SelectProject(project.Id);
            if (_context.Workspace.SavedTimetables.Count > 0)
                _context.StartManualEditFromSavedTimetable(_context.Workspace.SavedTimetables[0]);

            BackupPathTextBlock.Text = file.Path;
            RenderWorkspaceScope();
            BackupRestoreInfoBar.Severity = InfoBarSeverity.Success;
            BackupRestoreInfoBar.Message = $"'{project.Name}' 프로젝트를 복원했습니다.";
            BackupRestoreInfoBar.IsOpen = true;
            await ShowMessageAsync("복원 완료", $"'{project.Name}' 프로젝트를 복원했습니다. 다른 프로젝트는 유지됩니다.");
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
        BackupScopeTextBlock.Text = $"현재 선택한 '{CurrentProjectName()}' 프로젝트만 백업합니다. 교과목, 교수, 강의실, 편성 규칙과 저장된 시간표가 포함됩니다.";
    }

    private string CurrentProjectName() =>
        _context.Workspace.LoadProjects().FirstOrDefault(project => project.Id == _context.CurrentProjectId)?.Name
        ?? "프로젝트";
}
