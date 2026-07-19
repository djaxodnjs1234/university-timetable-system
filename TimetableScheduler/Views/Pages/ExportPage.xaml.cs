using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Pages;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ExportPage : Page
{
    private enum ExportUnsavedChoice
    {
        SaveThenExport,
        ExportWithoutSaving,
        Cancel
    }

    private readonly SchedulerAppContext _context;

    private ManualEditViewModel ViewModel => _context.Manual;

    public ExportPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();

        ExecuteExportButton.Click += async (_, _) => await ExecuteExportAsync();
        PreviewExportButton.Click += (_, _) => NavigationService.Instance.Navigate(AppRoute.ManualEdit);
        CancelExportButton.Click += (_, _) => NavigationService.Instance.GoBack();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        Refresh();
    }

    private void Refresh()
    {
        var loaded = _context.EnsureManualEditLoaded();
        ExportTimetablePreviewGrid.SetGrid(loaded ? ViewModel.Grid : null, loaded ? ViewModel.SaveName : "시간표");
        ExportFileNameTextBox.Text = loaded ? ViewModel.ExportFileNameBase : "시간표";
        ExportStatusText.Text = loaded
            ? "현재 시간표를 Excel 파일로 내보낼 수 있습니다."
            : "내보낼 시간표가 없습니다. 자동 편성 결과나 저장 시간표를 먼저 선택하세요.";
        ExecuteExportButton.IsEnabled = loaded && ViewModel.ExportXlsxCommand.CanExecute(null);
        PreviewExportButton.IsEnabled = loaded;
    }

    private async Task ExecuteExportAsync()
    {
        if (!_context.EnsureManualEditLoaded())
        {
            await ShowMessageAsync("내보내기 불가", "내보낼 시간표가 없습니다.");
            Refresh();
            return;
        }

        if (!await ValidateForExportAsync())
            return;

        if (!await ResolveUnsavedExportChoiceAsync())
            return;

        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = string.IsNullOrWhiteSpace(ExportFileNameTextBox.Text)
                ? ViewModel.ExportFileNameBase
                : ExportFileNameTextBox.Text.Trim()
        };
        picker.FileTypeChoices.Add("Excel 통합 문서", new List<string> { ".xlsx" });
        InitializePicker(picker);

        var file = await picker.PickSaveFileAsync();
        if (file == null)
            return;

        try
        {
            CachedFileManager.DeferUpdates(file);
            ViewModel.ExportXlsxCommand.Execute(file.Path);
            await CachedFileManager.CompleteUpdatesAsync(file);
            ExportStatusText.Text = $"Excel 내보내기 완료: {file.Path}";
            await ShowMessageAsync("내보내기 완료", ExportStatusText.Text);
        }
        catch (Exception ex)
        {
            ExportStatusText.Text = $"Excel 내보내기 실패: {ex.Message}";
            await ShowMessageAsync("내보내기 실패", ex.Message);
        }
    }

    private async Task<bool> ValidateForExportAsync()
    {
        if (!ViewModel.ValidateBeforeExport())
        {
            Refresh();
            await ShowMessageAsync("내보내기 차단", ViewModel.StatusMessage);
            return false;
        }

        var errorCount = ViewModel.Conflicts.Count(item => item.Severity.ToString() == "Error");
        if (errorCount == 0)
            return true;

        var proceed = await ConfirmAsync(
            "제약조건 위반 확인",
            $"제약조건 위반 오류 {errorCount}건이 있습니다. 기존 WPF 정책처럼 사용자가 확인하면 계속 진행할 수 있습니다.",
            "계속");
        if (proceed)
            return true;

        ExportStatusText.Text = "내보내기를 취소했습니다.";
        return false;
    }

    private async Task<bool> ResolveUnsavedExportChoiceAsync()
    {
        if (!ViewModel.HasUnsavedChanges)
            return true;

        var choice = await ShowUnsavedExportDialogAsync();
        if (choice == ExportUnsavedChoice.Cancel)
            return false;

        if (choice == ExportUnsavedChoice.ExportWithoutSaving)
            return true;

        if (ViewModel.SaveCurrentForExport())
        {
            Refresh();
            return true;
        }

        await ShowMessageAsync("저장 실패", ViewModel.StatusMessage);
        return false;
    }

    private async Task<ExportUnsavedChoice> ShowUnsavedExportDialogAsync()
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "저장되지 않은 변경사항",
            Content = "변경사항을 저장한 뒤 내보낼까요?",
            PrimaryButtonText = "저장 후 내보내기",
            SecondaryButtonText = "저장하지 않고 내보내기",
            CloseButtonText = "취소",
            DefaultButton = ContentDialogButton.Primary
        };

        return await dialog.ShowAsync() switch
        {
            ContentDialogResult.Primary => ExportUnsavedChoice.SaveThenExport,
            ContentDialogResult.Secondary => ExportUnsavedChoice.ExportWithoutSaving,
            _ => ExportUnsavedChoice.Cancel
        };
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
