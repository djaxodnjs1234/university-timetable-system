using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Controls;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Pages;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ManualEditPage : Page
{
    private enum PendingManualAction
    {
        None,
        Cross,
        Swap
    }

    private enum ExportUnsavedChoice
    {
        SaveThenExport,
        ExportWithoutSaving,
        Cancel
    }

    private readonly SchedulerAppContext _context;
    private PendingManualAction _pendingAction;

    private ManualEditViewModel ViewModel => _context.Manual;

    public ManualEditPage()
    {
        InitializeComponent();
        _context = App.GetRequiredService<SchedulerAppContext>();
        DataContext = ViewModel;

        ManualUndoButton.Click += (_, _) => ExecuteAndRefresh(ViewModel.UndoCommand);
        ManualRedoButton.Click += (_, _) => ExecuteAndRefresh(ViewModel.RedoCommand);
        ManualResetButton.Click += (_, _) => ExecuteAndRefresh(ViewModel.ResetCommand);
        ManualClearSelectionButton.Click += (_, _) => ExecuteAndRefresh(ViewModel.ClearSelectionCommand);
        RunFullValidationButton.Click += (_, _) => ExecuteAndRefresh(ViewModel.ValidateAllCommand);
        ShowAdditionalRoomInfoToggle.Toggled += (_, _) =>
        {
            ViewModel.ShowRoomAdditionalInfo = ShowAdditionalRoomInfoToggle.IsOn;
            Refresh();
        };

        ManualTimetableGrid.CellTapped += ManualTimetableGrid_CellTapped;
        MoveToBlockStorageButton.Click += (_, _) =>
        {
            ExecuteAndRefresh(ViewModel.StageSelectedBlockCommand);
            ViewModel.SelectedStagedBlock ??= ViewModel.StagedBlocks.LastOrDefault();
            Refresh();
        };
        DeleteManualBlockButton.Click += (_, _) => ExecuteAndRefresh(ViewModel.DeleteSelectedBlockCommand);
        RemoveCrossButton.Click += (_, _) => ExecuteAndRefresh(ViewModel.ClearSelectionCommand);
        CreateCrossButton.Click += (_, _) => BeginPendingAction(PendingManualAction.Cross);
        ChangeCrossButton.Click += (_, _) => BeginPendingAction(PendingManualAction.Cross);
        SwapCourseButton.Click += (_, _) => BeginPendingAction(PendingManualAction.Swap);
        AddManualBlockButton.Click += (_, _) => ExecuteAndRefresh(ViewModel.AddManualBlockToStagingCommand);
        SaveManualTimetableButton.Click += async (_, _) => await SaveManualTimetableAsync(saveAsCopy: false);
        SaveManualTimetableAsButton.Click += async (_, _) => await SaveManualTimetableAsync(saveAsCopy: true);
        ExportManualExcelButton.Click += async (_, _) => await ExportManualExcelAsync();
        ViewConflictLocationButton.Click += async (_, _) => await ShowConflictSummaryAsync();
        ViewConflictDetailButton.Click += async (_, _) => await ShowConflictSummaryAsync();

        InitializeStaticControls();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        Refresh();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs args)
    {
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        base.OnNavigatedFrom(args);
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(ManualEditViewModel.StatusMessage)
            or nameof(ManualEditViewModel.HasUnsavedChanges)
            or nameof(ManualEditViewModel.ShowRoomAdditionalInfo)
            or nameof(ManualEditViewModel.SelectedAssignment)
            or nameof(ManualEditViewModel.SelectedStagedBlock)
            or nameof(ManualEditViewModel.StagedBlockCount))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        var loaded = _context.EnsureManualEditLoaded();
        ShowAdditionalRoomInfoToggle.IsOn = ViewModel.ShowRoomAdditionalInfo;

        ManualTimetableGrid.SetGrid(loaded ? ViewModel.Grid : null, ManualTitle());
        ManualStatusText.Text = loaded ? ViewModel.StatusMessage : "수동 편집할 시간표가 없습니다.";
        ManualBlockStorageSummaryText.Text = loaded
            ? $"임시 보관 {ViewModel.StagedBlocks.Count}개"
            : "임시 보관 0개";
        ManualConflictList.Text = BuildConflictSummary(loaded);

        ManualUndoButton.IsEnabled = loaded && ViewModel.UndoCommand.CanExecute(null);
        ManualRedoButton.IsEnabled = loaded && ViewModel.RedoCommand.CanExecute(null);
        ManualResetButton.IsEnabled = loaded;
        ManualClearSelectionButton.IsEnabled = loaded && ViewModel.ClearSelectionCommand.CanExecute(null);
        RunFullValidationButton.IsEnabled = loaded;
        UpdateManualActionButtons(loaded);
    }

    private string ManualTitle()
    {
        if (!string.IsNullOrWhiteSpace(ViewModel.SaveName))
            return ViewModel.SaveName;

        return "수동 편집 시간표";
    }

    private string BuildConflictSummary(bool loaded)
    {
        if (!loaded)
            return "수동 편집할 시간표가 없습니다.";
        if (ViewModel.Conflicts.Count == 0)
            return "표시할 충돌 없음";

        return string.Join(
            Environment.NewLine,
            ViewModel.Conflicts
                .Take(8)
                .Select(item => $"{SeverityLabel(item)} · {item.DisplayTitle}"));
    }

    private static string SeverityLabel(ConflictDisplayItem item) =>
        item.Severity.ToString() == "Error" ? "오류" : "경고";

    private void ManualTimetableGrid_CellTapped(object? sender, TimetableGridCellTappedEventArgs args)
    {
        if (!_context.EnsureManualEditLoaded())
            return;

        if (_pendingAction == PendingManualAction.Cross)
        {
            if (args.Assignment == null)
                ViewModel.StatusMessage = "Cross로 연결할 대상 수업을 클릭하세요.";
            else
                ViewModel.HandleCrossAddRequested(
                    args.Day,
                    args.Period,
                    args.Grade,
                    args.SubColumnIdx,
                    args.Assignment);
            _pendingAction = PendingManualAction.None;
            Refresh();
            return;
        }

        if (_pendingAction == PendingManualAction.Swap)
        {
            if (args.Assignment == null)
                ViewModel.StatusMessage = "교환할 대상 수업을 클릭하세요.";
            else
                ViewModel.HandleSwapRequested(
                    args.Day,
                    args.Period,
                    args.Grade,
                    args.SubColumnIdx,
                    args.Assignment);
            _pendingAction = PendingManualAction.None;
            Refresh();
            return;
        }

        ViewModel.HandleCellClick(
            args.Day,
            args.Period,
            args.Grade,
            args.SubColumnIdx,
            args.Assignment);
        Refresh();
    }

    private void BeginPendingAction(PendingManualAction action)
    {
        if (ViewModel.SelectedAssignment == null)
        {
            ViewModel.StatusMessage = "먼저 기준 수업을 선택하세요.";
            Refresh();
            return;
        }

        _pendingAction = action;
        ViewModel.StatusMessage = action == PendingManualAction.Cross
            ? "Cross로 연결할 대상 수업을 클릭하세요."
            : "교환할 대상 수업을 클릭하세요.";
        Refresh();
    }

    private void ExecuteAndRefresh(ICommand command)
    {
        _pendingAction = PendingManualAction.None;
        if (command.CanExecute(null))
            command.Execute(null);
        Refresh();
    }

    private void UpdateManualActionButtons(bool loaded)
    {
        AddManualBlockButton.IsEnabled = loaded;
        ToggleBlockStorageButton.IsEnabled = loaded && ViewModel.StagedBlocks.Count > 0;
        CreateCrossButton.IsEnabled = loaded && ViewModel.SelectedAssignment != null;
        ChangeCrossButton.IsEnabled = loaded && ViewModel.SelectedAssignment != null;
        RemoveCrossButton.IsEnabled = loaded && ViewModel.SelectedAssignment != null;
        SwapCourseButton.IsEnabled = loaded && ViewModel.SelectedAssignment != null;
        MoveToBlockStorageButton.IsEnabled = loaded && ViewModel.StageSelectedBlockCommand.CanExecute(null);
        DeleteManualBlockButton.IsEnabled = loaded
            && (ViewModel.SelectedAssignment != null || ViewModel.SelectedStagedBlock != null);

        SaveManualTimetableButton.IsEnabled = loaded && ViewModel.SaveTimetableCommand.CanExecute(null);
        SaveManualTimetableAsButton.IsEnabled = loaded && ViewModel.SaveCopyCommand.CanExecute(null);
        ExportManualExcelButton.IsEnabled = loaded && ViewModel.ExportXlsxCommand.CanExecute(null);
        ViewConflictLocationButton.IsEnabled = loaded && ViewModel.Conflicts.Count > 0;
        ViewConflictDetailButton.IsEnabled = loaded && ViewModel.Conflicts.Count > 0;
    }

    private async Task SaveManualTimetableAsync(bool saveAsCopy)
    {
        if (!await ConfirmValidatedSaveOrExportAsync(saveAsCopy ? "다른 이름으로 저장" : "저장"))
            return;

        ExecuteAndRefresh(saveAsCopy ? ViewModel.SaveCopyCommand : ViewModel.SaveTimetableCommand);
        await ShowMessageAsync("저장 완료", ViewModel.StatusMessage);
    }

    private async Task ExportManualExcelAsync()
    {
        if (!await ConfirmValidatedSaveOrExportAsync("Excel 내보내기"))
            return;
        if (!await ResolveUnsavedExportChoiceAsync())
            return;

        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = ViewModel.ExportFileNameBase
        };
        picker.FileTypeChoices.Add("Excel 통합 문서", new List<string> { ".xlsx" });
        InitializePicker(picker);

        var file = await picker.PickSaveFileAsync();
        if (file == null)
        {
            ViewModel.StatusMessage = "Excel 내보내기를 취소했습니다.";
            Refresh();
            return;
        }

        try
        {
            CachedFileManager.DeferUpdates(file);
            ViewModel.ExportXlsxCommand.Execute(file.Path);
            await CachedFileManager.CompleteUpdatesAsync(file);
            ViewModel.StatusMessage = $"Excel 내보내기 완료: {file.Path}";
            Refresh();
            await ShowMessageAsync("내보내기 완료", ViewModel.StatusMessage);
        }
        catch (Exception ex)
        {
            ViewModel.StatusMessage = $"Excel 내보내기 실패: {ex.Message}";
            Refresh();
            await ShowMessageAsync("내보내기 실패", ex.Message);
        }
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
        Refresh();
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

    private async Task<bool> ConfirmValidatedSaveOrExportAsync(string actionName)
    {
        if (!ViewModel.ValidateBeforeExport())
        {
            Refresh();
            await ShowMessageAsync($"{actionName} 차단", ViewModel.StatusMessage);
            return false;
        }

        var errorCount = ViewModel.Conflicts.Count(item => item.Severity.ToString() == "Error");
        if (errorCount == 0)
            return true;

        var proceed = await ConfirmAsync(
            $"{actionName} 확인",
            $"제약조건 위반 오류 {errorCount}건이 있습니다. 기존 WPF 정책처럼 사용자가 확인하면 계속 진행할 수 있습니다.",
            "계속");
        if (proceed)
            return true;

        ViewModel.StatusMessage = $"{actionName}을 취소했습니다.";
        Refresh();
        return false;
    }

    private async Task ShowConflictSummaryAsync()
    {
        if (ViewModel.Conflicts.Count == 0)
        {
            await ShowMessageAsync("충돌 상세", "표시할 충돌이 없습니다.");
            return;
        }

        var message = string.Join(
            Environment.NewLine,
            ViewModel.Conflicts
                .Take(12)
                .Select(item => $"{SeverityLabel(item)} · {item.DisplayTitle}"));
        await ShowMessageAsync("충돌 상세", message);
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

    private void InitializeStaticControls()
    {
        foreach (var button in new[]
        {
            ManualGradeViewButton,
            ManualProfessorViewButton,
            ManualRoomViewButton,
            ChangeManualRoomButton,
            ChangeMultipleRoomsButton,
            ChangeManualProfessorButton,
            EditCourseConstraintButton
        })
        {
            button.IsEnabled = false;
        }
    }
}
