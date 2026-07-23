using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Controls;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;
using TimetableScheduler.ViewModel.Pages;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ManualEditPage : Page
{
    private enum ManualViewMode
    {
        Unified,
        Grade,
        Professor,
        Room,
    }

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isUpdatingControls;
    private ManualViewMode _viewMode = ManualViewMode.Unified;
    private bool _crossMode;
    private bool _swapMode;

    public ManualEditPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);

        ManualEditPreviewGrid.CellTapped += ManualEditPreviewGrid_CellTapped;
        ManualUnifiedViewButton.Click += (_, _) => SetViewMode(ManualViewMode.Unified);
        ManualGradeViewButton.Click += (_, _) => SetViewMode(ManualViewMode.Grade);
        ManualProfessorViewButton.Click += (_, _) => SetViewMode(ManualViewMode.Professor);
        ManualRoomViewButton.Click += (_, _) => SetViewMode(ManualViewMode.Room);
        ManualScopeComboBox.SelectionChanged += ManualScopeComboBox_SelectionChanged;
        ManualUndoButton.Click += (_, _) => ExecuteCommand(_context.Manual.UndoCommand);
        ManualRedoButton.Click += (_, _) => ExecuteCommand(_context.Manual.RedoCommand);
        ManualResetButton.Click += (_, _) => ExecuteCommand(_context.Manual.ResetCommand);
        RunFullValidationButton.Click += (_, _) => ExecuteCommand(_context.Manual.ValidateAllCommand);
        ClearSelectionButton.Click += (_, _) => ExecuteCommand(_context.Manual.ClearSelectionCommand);
        DeleteManualBlockButton.Click += (_, _) => ExecuteCommand(_context.Manual.DeleteSelectedBlockCommand);
        StageSelectedBlockButton.Click += (_, _) => ExecuteCommand(_context.Manual.StageSelectedBlockCommand);
        ApplyRoomChangeButton.Click += (_, _) => ExecuteCommand(_context.Manual.ApplyRoomChangeCommand);
        ApplyProfessorChangeButton.Click += (_, _) => ExecuteCommand(_context.Manual.ApplyPrimaryProfessorChangeCommand);
        AddCoteachProfessorButton.Click += (_, _) => ExecuteCommand(_context.Manual.AddCoteachProfessorCommand);
        CrossModeButton.Click += CrossModeButton_Click;
        SwapModeButton.Click += SwapModeButton_Click;
        SaveManualTimetableButton.Click += SaveManualTimetableButton_Click;
        SaveManualTimetableAsButton.Click += SaveManualTimetableAsButton_Click;
        ExportManualExcelButton.Click += ExportManualExcelButton_Click;
        ManualSaveNameTextBox.TextChanged += ManualSaveNameTextBox_TextChanged;
        ShowAdditionalRoomInfoToggle.Toggled += ShowAdditionalRoomInfoToggle_Toggled;
        RoomReplacementComboBox.SelectionChanged += RoomReplacementComboBox_SelectionChanged;
        ProfessorChangeComboBox.SelectionChanged += ProfessorChangeComboBox_SelectionChanged;
        CoteachProfessorComboBox.SelectionChanged += CoteachProfessorComboBox_SelectionChanged;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.EnsureManualEditLoaded();
        _context.Manual.PropertyChanged -= Manual_PropertyChanged;
        _context.Manual.PropertyChanged += Manual_PropertyChanged;
        _context.Manual.Grid.Rebuilt -= ManualGrid_Rebuilt;
        _context.Manual.Grid.Rebuilt += ManualGrid_Rebuilt;
        ManualEditPreviewGrid.SetGrid(_context.Manual.Grid, "");
        ManualSaveNameTextBox.Text = _context.Manual.SaveName;
        ShowAdditionalRoomInfoToggle.IsOn = _context.Manual.ShowRoomAdditionalInfo;
        SetViewMode(ManualViewMode.Unified);
        UpdatePage();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _context.Manual.PropertyChanged -= Manual_PropertyChanged;
        _context.Manual.Grid.Rebuilt -= ManualGrid_Rebuilt;
    }

    private void ManualGrid_Rebuilt(object? sender, EventArgs e)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            UpdatePage();
            return;
        }

        DispatcherQueue.TryEnqueue(UpdatePage);
    }

    private void Manual_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            UpdatePage();
            return;
        }

        DispatcherQueue.TryEnqueue(UpdatePage);
    }

    private void UpdatePage()
    {
        var manual = _context.Manual;
        AssignmentCountMetric.Value = manual.Grid.Cells.Count.ToString();
        ChangedCountMetric.Value = manual.HasUnsavedChanges ? "있음" : "없음";
        ErrorCountMetric.Value = manual.Conflicts.Count.ToString();
        StagedCountMetric.Value = manual.StagedBlockCount.ToString();

        SelectedCourseText.Text = manual.InspectorAssignment is null
            ? "선택한 수업이 없습니다."
            : $"{manual.InspectorAssignment.CourseName} · {manual.InspectorAssignment.SectionLabel}";
        SelectedLocationText.Text = $"위치: {manual.SelectedLocationText}";
        SelectedProfessorText.Text = $"교수: {manual.SelectedProfessorName} · 팀티칭: {manual.SelectedCoteachText}";
        SelectedRoomText.Text = $"강의실: {manual.SelectedRoomsText} · {manual.SelectedMultiRoomText}";
        SelectedSlotText.Text = $"시간: {manual.SelectedSlotDisplayText} · {manual.SelectedDurationText} · {manual.SelectedFixedText}";
        SelectedConstraintText.Text = manual.HasAnyConstraintReasons
            ? $"차단: {manual.SelectedBlockedReasonText}\n경고: {manual.SelectedWarningReasonText}"
            : $"상태: {manual.SelectedMoveStateText}\nCross: {manual.SelectedCrossGroupText}";
        ManualStatusText.Text = manual.StatusMessage;
        ManualConflictList.Text = manual.Conflicts.Count == 0
            ? "현재 제약조건 위반이 없습니다."
            : string.Join("\n", manual.Conflicts.Take(8).Select(conflict => conflict.Description));
        ManualEditFooterText.Text =
            $"선택: {(manual.HasInspectorSelection ? manual.SelectedSlotDisplayText : "없음")} · " +
            $"보관 블록: {manual.StagedBlockCount}개 · Cross: {manual.WorkingCrossLinks.Count}개";

        UpdateInspectorOptions();
        UpdateScopeOptions();
        UpdateViewButtons();
    }

    private void UpdateInspectorOptions()
    {
        _isUpdatingControls = true;
        try
        {
            var manual = _context.Manual;
            var roomOptions = manual.ReplacementRoomOptions.ToList();
            RoomReplacementComboBox.ItemsSource = roomOptions;
            RoomReplacementComboBox.SelectedItem = roomOptions.FirstOrDefault(option =>
                string.Equals(option.RoomId, manual.SelectedReplacementRoomId, StringComparison.Ordinal))
                ?? roomOptions.FirstOrDefault();

            var professorOptions = manual.ProfessorOptions.ToList();
            ProfessorChangeComboBox.ItemsSource = professorOptions;
            ProfessorChangeComboBox.SelectedItem = professorOptions.FirstOrDefault(option =>
                string.Equals(option.ProfessorId, manual.SelectedPrimaryProfessorId, StringComparison.Ordinal))
                ?? professorOptions.FirstOrDefault();

            var coteachOptions = manual.AddableCoteachProfessorOptions.ToList();
            CoteachProfessorComboBox.ItemsSource = coteachOptions;
            CoteachProfessorComboBox.SelectedItem = coteachOptions.FirstOrDefault(option =>
                string.Equals(option.ProfessorId, manual.SelectedCoteachProfessorId, StringComparison.Ordinal))
                ?? coteachOptions.FirstOrDefault();
        }
        finally
        {
            _isUpdatingControls = false;
        }
    }

    private void UpdateScopeOptions()
    {
        if (_viewMode == ManualViewMode.Unified)
        {
            ManualScopeComboBox.ItemsSource = Array.Empty<NamedGridViewModel>();
            ManualScopeComboBox.SelectedItem = null;
            return;
        }

        ManualScopeComboBox.ItemsSource = _viewMode switch
        {
            ManualViewMode.Grade => _context.Manual.GradeViews.ToList(),
            ManualViewMode.Professor => _context.Manual.ProfessorViews.ToList(),
            ManualViewMode.Room => _context.Manual.RoomViews.ToList(),
            _ => Array.Empty<NamedGridViewModel>(),
        };
        if (ManualScopeComboBox.Items.Count > 0 && ManualScopeComboBox.SelectedIndex < 0)
            ManualScopeComboBox.SelectedIndex = 0;
    }

    private void SetViewMode(ManualViewMode mode)
    {
        _viewMode = mode;
        if (mode == ManualViewMode.Unified)
        {
            ManualEditPreviewGrid.SetGrid(_context.Manual.Grid, "");
            UpdateViewButtons();
            return;
        }

        UpdateScopeOptions();
        SelectScopeIfNeeded();
        RenderSelectedScope();
        UpdateViewButtons();
    }

    private void SelectScopeIfNeeded()
    {
        if (ManualScopeComboBox.Items.Count > 0 && ManualScopeComboBox.SelectedIndex < 0)
            ManualScopeComboBox.SelectedIndex = 0;
    }

    private void RenderSelectedScope()
    {
        if (ManualScopeComboBox.SelectedItem is not NamedGridViewModel scope)
            return;

        ManualEditPreviewGrid.SetGrid(scope.Grid, "");
    }

    private void UpdateViewButtons()
    {
        ManualUnifiedViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Unified);
        ManualGradeViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Grade);
        ManualProfessorViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Professor);
        ManualRoomViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Room);
    }

    private static Style? ViewStyle(bool active)
    {
        var key = active ? "AccentButtonStyle" : "GhostButtonStyle";
        return Application.Current.Resources.TryGetValue(key, out var value) ? value as Style : null;
    }

    private void ManualScopeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingControls)
            RenderSelectedScope();
    }

    private void ManualEditPreviewGrid_CellTapped(object? sender, TimetableGridCellTappedEventArgs args)
    {
        var manual = _context.Manual;
        if (_crossMode && manual.SelectedAssignment is not null && args.Assignment is not null)
        {
            manual.HandleCrossAddRequested(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
            _crossMode = false;
            CrossModeButton.Content = "Cross 모드";
            UpdatePage();
            return;
        }

        if (_swapMode && manual.SelectedAssignment is not null && args.Assignment is not null)
        {
            manual.HandleSwapRequested(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
            _swapMode = false;
            SwapModeButton.Content = "Swap 모드";
            UpdatePage();
            return;
        }

        manual.HandleCellClick(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
        UpdatePage();
    }

    private void CrossModeButton_Click(object sender, RoutedEventArgs e)
    {
        _crossMode = !_crossMode;
        _swapMode = false;
        CrossModeButton.Content = _crossMode ? "Cross 대상 선택 중" : "Cross 모드";
        SwapModeButton.Content = "Swap 모드";
    }

    private void SwapModeButton_Click(object sender, RoutedEventArgs e)
    {
        _swapMode = !_swapMode;
        _crossMode = false;
        SwapModeButton.Content = _swapMode ? "Swap 대상 선택 중" : "Swap 모드";
        CrossModeButton.Content = "Cross 모드";
    }

    private void RoomReplacementComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingControls || RoomReplacementComboBox.SelectedItem is not ManualEditViewModel.RoomOption option)
            return;

        _context.Manual.NewRoomId = option.RoomId;
        _context.Manual.SelectedReplacementRoomId = option.RoomId;
    }

    private void ProfessorChangeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingControls || ProfessorChangeComboBox.SelectedItem is not ManualEditViewModel.ProfessorOption option)
            return;

        _context.Manual.SelectedPrimaryProfessorId = option.ProfessorId;
    }

    private void CoteachProfessorComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingControls || CoteachProfessorComboBox.SelectedItem is not ManualEditViewModel.ProfessorOption option)
            return;

        _context.Manual.SelectedCoteachProfessorId = option.ProfessorId;
    }

    private void ManualSaveNameTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.SaveName = ManualSaveNameTextBox.Text;
    }

    private void ShowAdditionalRoomInfoToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.ShowRoomAdditionalInfo = ShowAdditionalRoomInfoToggle.IsOn;
    }

    private async void SaveManualTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_context.Manual.SaveTimetableCommand.CanExecute(null))
        {
            ManualStatusText.Text = "시간표 이름과 저장할 배정이 필요합니다.";
            return;
        }

        _context.Manual.SaveTimetableCommand.Execute(null);
        _context.RefreshWorkspace(force: true);
        _context.InvalidateReadinessIssues();
        await Task.Yield();
        NavigationService.Instance.Navigate(AppRoute.SavedTimetable);
    }

    private void SaveManualTimetableAsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_context.Manual.SaveCopyCommand.CanExecute(null))
            _context.Manual.SaveCopyCommand.Execute(null);
        UpdatePage();
    }

    private async void ExportManualExcelButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_context.Manual.ExportXlsxCommand.CanExecute(null))
        {
            ManualStatusText.Text = "내보낼 시간표가 없습니다.";
            return;
        }

        var picker = new FileSavePicker();
        picker.FileTypeChoices.Add("Excel 통합 문서", new List<string> { ".xlsx" });
        picker.SuggestedFileName = _context.Manual.ExportFileNameBase;
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
        var file = await picker.PickSaveFileAsync();
        if (file is null)
            return;

        _context.Manual.ExportXlsxCommand.Execute(file.Path);
        ManualStatusText.Text = $"Excel 파일을 저장했습니다: {Path.GetFileName(file.Path)}";
    }

    private static void ExecuteCommand(System.Windows.Input.ICommand command)
    {
        if (command.CanExecute(null))
            command.Execute(null);
    }
}
