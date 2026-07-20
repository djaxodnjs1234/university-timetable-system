using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;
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
        ExportBackupButton.Click += async (_, _) => await CreateBackupAsync();
        RestoreFromFileButton.Click += async (_, _) => await RestoreFromFileAsync();

        BackupPathTextBox.Text = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        BackupListView.Items.Clear();
        BackupListView.Items.Add(new ListViewItem
        {
            Content = "수동 백업/복원만 활성화되어 있습니다. 자동 백업 목록은 아직 제공하지 않습니다."
        });

        DisableUnsupportedDesignerControls();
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
            BackupPathTextBox.Text = file.Path;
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

            BackupPathTextBox.Text = file.Path;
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

    private void DisableUnsupportedDesignerControls()
    {
        AutoBackupToggle.IsEnabled = false;
        BackupFrequencyComboBox.IsEnabled = false;
        BackupTimePicker.IsEnabled = false;
        BackupRetentionCountNumberBox.IsEnabled = false;
        BackupRetentionDaysNumberBox.IsEnabled = false;
        SelectBackupPathButton.IsEnabled = false;
        AllowNetworkBackupToggle.IsEnabled = false;
        ValidateBeforeBackupCheckBox.IsEnabled = false;
        NotifyBackupCompletionCheckBox.IsEnabled = false;
        IncludeProjectDataCheckBox.IsEnabled = false;
        IncludeCoursesCheckBox.IsEnabled = false;
        IncludeProfessorsCheckBox.IsEnabled = false;
        IncludeRoomsCheckBox.IsEnabled = false;
        IncludeRulesCheckBox.IsEnabled = false;
        IncludeSavedTimetablesCheckBox.IsEnabled = false;
        IncludeChangeHistoryCheckBox.IsEnabled = false;
        IncludeUserSettingsCheckBox.IsEnabled = false;
        RestoreSelectedBackupButton.IsEnabled = false;
        OpenBackupLocationButton.IsEnabled = false;
        DeleteBackupButton.IsEnabled = false;
        VerifyBackupIntegrityButton.IsEnabled = false;
        SaveBackupSettingsButton.IsEnabled = false;
    }
}
