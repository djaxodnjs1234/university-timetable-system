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
        ManualEditPreviewGrid.CrossAddRequested += ManualEditPreviewGrid_CrossAddRequested;
        ManualEditPreviewGrid.SwapRequested += ManualEditPreviewGrid_SwapRequested;
        ManualEditPreviewGrid.DropMoveRequested += ManualEditPreviewGrid_DropMoveRequested;
        ManualEditPreviewGrid.CrossDropRequested += ManualEditPreviewGrid_CrossDropRequested;
        ManualEditPreviewGrid.SwapDropRequested += ManualEditPreviewGrid_SwapDropRequested;
        ManualEditPreviewGrid.DragMovePreviewStarted += ManualEditPreviewGrid_DragMovePreviewStarted;
        ManualEditPreviewGrid.DragMovePreviewEnded += ManualEditPreviewGrid_DragMovePreviewEnded;
        ManualEditPreviewGrid.EnableCrossHover = true;
        ManualEditPreviewGrid.EnableSwapHover = true;
        ManualEditPreviewGrid.EnableDragDropMove = true;
        ManualEditPreviewGrid.CrossHoverEvaluator = args =>
            _context.Manual.EvaluateCrossHover(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
        ManualEditPreviewGrid.SwapHoverEvaluator = args =>
            _context.Manual.EvaluateSwapHover(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
        ManualEditPreviewGrid.CrossDropHoverEvaluator = args =>
            _context.Manual.EvaluateCrossDropHover(
                args.Source.Day,
                args.Source.Period,
                args.Source.Grade,
                args.Source.SubColumnIdx,
                args.Source.Assignment,
                args.Target.Day,
                args.Target.Period,
                args.Target.Grade,
                args.Target.SubColumnIdx,
                args.Target.Assignment);
        ManualEditPreviewGrid.SwapDropHoverEvaluator = args =>
            _context.Manual.EvaluateSwapDropHover(
                args.Source.Day,
                args.Source.Period,
                args.Source.Grade,
                args.Source.SubColumnIdx,
                args.Source.Assignment,
                args.Target.Day,
                args.Target.Period,
                args.Target.Grade,
                args.Target.SubColumnIdx,
                args.Target.Assignment);
        ManualEditPreviewGrid.DropMoveEvaluator = args =>
            _context.Manual.SelectedStagedBlock != null
                ? _context.Manual.CanPlaceSelectedStagedBlock(
                    args.Target.Day,
                    args.Target.Period,
                    args.Target.Grade,
                    args.Target.SubColumnIdx)
                : _context.Manual.CanDropMove(
                    args.Source.Day,
                    args.Source.Period,
                    args.Source.Grade,
                    args.Source.SubColumnIdx,
                    args.Source.Assignment,
                    args.Target.Day,
                    args.Target.Period,
                    args.Target.Grade,
                    args.Target.SubColumnIdx);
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
        RemoveAssignedRoomButton.Click += RemoveAssignedRoomButton_Click;
        AddRoomButton.Click += (_, _) => ExecuteCommand(_context.Manual.AddSelectedRoomToAssignmentCommand);
        RemoveCoteachProfessorButton.Click += RemoveCoteachProfessorButton_Click;
        ClearStagedSelectionButton.Click += (_, _) => ExecuteCommand(_context.Manual.ClearStagedBlockSelectionCommand);
        UpdateStagedBlockButton.Click += (_, _) => ExecuteCommand(_context.Manual.UpdateSelectedStagedBlockCommand);
        DeleteStagedBlockButton.Click += (_, _) => ExecuteCommand(_context.Manual.DeleteSelectedStagedBlockCommand);
        AddManualBlockButton.Click += (_, _) => ExecuteCommand(_context.Manual.AddManualBlockToStagingCommand);
        ResetManualBlockButton.Click += (_, _) => ExecuteCommand(_context.Manual.ResetManualBlockEditorCommand);
        CrossModeButton.Click += CrossModeButton_Click;
        SwapModeButton.Click += SwapModeButton_Click;
        SaveManualTimetableButton.Click += SaveManualTimetableButton_Click;
        SaveManualTimetableAsButton.Click += SaveManualTimetableAsButton_Click;
        ExportManualExcelButton.Click += ExportManualExcelButton_Click;
        ManualSaveNameTextBox.TextChanged += ManualSaveNameTextBox_TextChanged;
        ShowAdditionalRoomInfoToggle.Toggled += ShowAdditionalRoomInfoToggle_Toggled;
        RoomReplacementComboBox.SelectionChanged += RoomReplacementComboBox_SelectionChanged;
        AssignedRoomComboBox.SelectionChanged += AssignedRoomComboBox_SelectionChanged;
        AddRoomComboBox.SelectionChanged += AddRoomComboBox_SelectionChanged;
        ProfessorChangeComboBox.SelectionChanged += ProfessorChangeComboBox_SelectionChanged;
        CoteachProfessorComboBox.SelectionChanged += CoteachProfessorComboBox_SelectionChanged;
        SelectedCoteachProfessorComboBox.SelectionChanged += SelectedCoteachProfessorComboBox_SelectionChanged;
        DeleteEntireSelectedCourseCheckBox.Checked += DeleteEntireSelectedCourseCheckBox_Changed;
        DeleteEntireSelectedCourseCheckBox.Unchecked += DeleteEntireSelectedCourseCheckBox_Changed;
        ManualBlockKindComboBox.SelectionChanged += ManualBlockKindComboBox_SelectionChanged;
        NewBlockCourseNameTextBox.TextChanged += NewBlockCourseNameTextBox_TextChanged;
        NewBlockProfessorNameTextBox.TextChanged += NewBlockProfessorNameTextBox_TextChanged;
        NewBlockRoomNameTextBox.TextChanged += NewBlockRoomNameTextBox_TextChanged;
        NewBlockGradeComboBox.SelectionChanged += NewBlockGradeComboBox_SelectionChanged;
        NewBlockRowSpanComboBox.SelectionChanged += NewBlockRowSpanComboBox_SelectionChanged;
        NewBlockStructureEnabledCheckBox.Checked += NewBlockStructureEnabledCheckBox_Changed;
        NewBlockStructureEnabledCheckBox.Unchecked += NewBlockStructureEnabledCheckBox_Changed;
        NewBlockStructureComboBox.SelectionChanged += NewBlockStructureComboBox_SelectionChanged;
        NewBlockSectionCountTextBox.TextChanged += NewBlockSectionCountTextBox_TextChanged;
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
        StagedBlocksListView.ItemsSource = _context.Manual.StagedBlocks;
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
        UpdateStagingOptions();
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

            var assignedRoomOptions = manual.AssignedRoomOptions.ToList();
            AssignedRoomComboBox.ItemsSource = assignedRoomOptions;
            AssignedRoomComboBox.SelectedItem = assignedRoomOptions.FirstOrDefault(option =>
                string.Equals(option.RoomId, manual.SelectedOldRoomId, StringComparison.Ordinal))
                ?? assignedRoomOptions.FirstOrDefault();
            RemoveAssignedRoomButton.IsEnabled = assignedRoomOptions.Count > 0 && manual.HasInspectorSelection;

            var addRoomOptions = manual.AddableRoomOptions.ToList();
            AddRoomComboBox.ItemsSource = addRoomOptions;
            AddRoomComboBox.SelectedItem = addRoomOptions.FirstOrDefault(option =>
                string.Equals(option.RoomId, manual.SelectedRoomToAddId, StringComparison.Ordinal))
                ?? addRoomOptions.FirstOrDefault();
            AddRoomButton.IsEnabled = addRoomOptions.Count > 0 && manual.HasInspectorSelection;

            var selectedCoteachOptions = manual.SelectedCoteachProfessorOptions.ToList();
            SelectedCoteachProfessorComboBox.ItemsSource = selectedCoteachOptions;
            SelectedCoteachProfessorComboBox.SelectedItem = selectedCoteachOptions.FirstOrDefault();
            RemoveCoteachProfessorButton.IsEnabled = selectedCoteachOptions.Count > 0 && manual.HasInspectorSelection;
            DeleteEntireSelectedCourseCheckBox.IsChecked = manual.DeleteEntireSelectedCourse;
            DeleteEntireSelectedCourseCheckBox.IsEnabled = manual.HasInspectorSelection;
        }
        finally
        {
            _isUpdatingControls = false;
        }
    }

    private void UpdateStagingOptions()
    {
        _isUpdatingControls = true;
        try
        {
            var manual = _context.Manual;
            if (!ReferenceEquals(StagedBlocksListView.ItemsSource, manual.StagedBlocks))
                StagedBlocksListView.ItemsSource = manual.StagedBlocks;
            StagedBlocksListView.SelectedItem = manual.SelectedStagedBlock;

            var kindOptions = manual.ManualBlockKindOptions.ToList();
            ManualBlockKindComboBox.ItemsSource = kindOptions;
            ManualBlockKindComboBox.SelectedItem = kindOptions.FirstOrDefault(option => option.Kind == manual.NewBlockKind)
                ?? kindOptions.FirstOrDefault();

            SetTextIfDifferent(NewBlockCourseNameTextBox, manual.NewBlockCourseName);
            SetTextIfDifferent(NewBlockProfessorNameTextBox, manual.NewBlockProfessorName);
            SetTextIfDifferent(NewBlockRoomNameTextBox, manual.NewBlockRoomName);
            SetTextIfDifferent(NewBlockSectionCountTextBox, manual.NewBlockSectionCount.ToString());

            NewBlockGradeComboBox.ItemsSource = manual.ManualBlockGradeOptions.ToList();
            NewBlockGradeComboBox.SelectedItem = manual.NewBlockGrade;
            NewBlockRowSpanComboBox.ItemsSource = manual.ManualBlockWeeklyHourOptions.ToList();
            NewBlockRowSpanComboBox.SelectedItem = manual.NewBlockRowSpan;
            NewBlockStructureEnabledCheckBox.IsChecked = manual.IsNewBlockStructureEnabled;

            var structureOptions = manual.NewBlockStructureOptions.ToList();
            NewBlockStructureComboBox.ItemsSource = structureOptions;
            NewBlockStructureComboBox.SelectedItem = structureOptions.FirstOrDefault(option =>
                string.Equals(option, manual.NewBlockStructureText, StringComparison.Ordinal))
                ?? structureOptions.FirstOrDefault();
            NewBlockStructureComboBox.IsEnabled = manual.IsNewBlockStructureEnabled;
            ManualBlockStatusText.Text = manual.ManualBlockStatusMessage;

            ClearStagedSelectionButton.IsEnabled = manual.ClearStagedBlockSelectionCommand.CanExecute(null);
            UpdateStagedBlockButton.IsEnabled = manual.UpdateSelectedStagedBlockCommand.CanExecute(null);
            DeleteStagedBlockButton.IsEnabled = manual.DeleteSelectedStagedBlockCommand.CanExecute(null);
            AddManualBlockButton.IsEnabled = manual.AddManualBlockToStagingCommand.CanExecute(null);
            ResetManualBlockButton.IsEnabled = manual.ResetManualBlockEditorCommand.CanExecute(null);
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

    private void ManualEditPreviewGrid_CrossAddRequested(object? sender, TimetableGridCellTappedEventArgs args)
    {
        if (args.Assignment == null)
            return;

        _context.Manual.HandleCrossAddRequested(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
        UpdatePage();
    }

    private void ManualEditPreviewGrid_SwapRequested(object? sender, TimetableGridCellTappedEventArgs args)
    {
        if (args.Assignment == null)
            return;

        _context.Manual.HandleSwapRequested(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
        UpdatePage();
    }

    private void ManualEditPreviewGrid_DropMoveRequested(object? sender, TimetableGridCellDropEventArgs args)
    {
        if (_context.Manual.SelectedStagedBlock != null)
        {
            _context.Manual.HandleStagedBlockDrop(
                args.Target.Day,
                args.Target.Period,
                args.Target.Grade,
                args.Target.SubColumnIdx);
        }
        else
        {
            _context.Manual.HandleDropMove(
                args.Source.Day,
                args.Source.Period,
                args.Source.Grade,
                args.Source.SubColumnIdx,
                args.Source.Assignment,
                args.Target.Day,
                args.Target.Period,
                args.Target.Grade,
                args.Target.SubColumnIdx);
        }

        UpdatePage();
    }

    private void ManualEditPreviewGrid_CrossDropRequested(object? sender, TimetableGridCellDropEventArgs args)
    {
        _context.Manual.HandleCrossDrop(
            args.Source.Day,
            args.Source.Period,
            args.Source.Grade,
            args.Source.SubColumnIdx,
            args.Source.Assignment,
            args.Target.Day,
            args.Target.Period,
            args.Target.Grade,
            args.Target.SubColumnIdx,
            args.Target.Assignment);
        UpdatePage();
    }

    private void ManualEditPreviewGrid_SwapDropRequested(object? sender, TimetableGridCellDropEventArgs args)
    {
        _context.Manual.HandleSwapDrop(
            args.Source.Day,
            args.Source.Period,
            args.Source.Grade,
            args.Source.SubColumnIdx,
            args.Source.Assignment,
            args.Target.Day,
            args.Target.Period,
            args.Target.Grade,
            args.Target.SubColumnIdx,
            args.Target.Assignment);
        UpdatePage();
    }

    private void ManualEditPreviewGrid_DragMovePreviewStarted(object? sender, TimetableGridCellTappedEventArgs args)
    {
        _context.Manual.BeginDragMovePreview(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
        UpdatePage();
    }

    private void ManualEditPreviewGrid_DragMovePreviewEnded(object? sender, EventArgs args)
    {
        _context.Manual.EndDragMovePreview();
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

    private void AssignedRoomComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingControls || AssignedRoomComboBox.SelectedItem is not ManualEditViewModel.RoomOption option)
            return;

        _context.Manual.SelectedOldRoomId = option.RoomId;
    }

    private void AddRoomComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingControls || AddRoomComboBox.SelectedItem is not ManualEditViewModel.RoomOption option)
            return;

        _context.Manual.SelectedRoomToAddId = option.RoomId;
    }

    private void RemoveAssignedRoomButton_Click(object sender, RoutedEventArgs e)
    {
        if (AssignedRoomComboBox.SelectedItem is ManualEditViewModel.RoomOption option)
            ExecuteCommand(_context.Manual.RemoveAssignedRoomCommand, option.RoomId);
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

    private void SelectedCoteachProfessorComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
    }

    private void RemoveCoteachProfessorButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedCoteachProfessorComboBox.SelectedItem is ManualEditViewModel.ProfessorOption option)
            ExecuteCommand(_context.Manual.RemoveCoteachProfessorCommand, option.ProfessorId);
    }

    private void DeleteEntireSelectedCourseCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.DeleteEntireSelectedCourse = DeleteEntireSelectedCourseCheckBox.IsChecked == true;
    }

    private void StagedBlocksListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.SelectedStagedBlock =
                StagedBlocksListView.SelectedItem as ManualEditViewModel.StagedBlockItem;
    }

    private void ManualBlockKindComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingControls || ManualBlockKindComboBox.SelectedItem is not ManualEditViewModel.ManualBlockKindOption option)
            return;

        _context.Manual.NewBlockKind = option.Kind;
    }

    private void NewBlockCourseNameTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.NewBlockCourseName = NewBlockCourseNameTextBox.Text;
    }

    private void NewBlockProfessorNameTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.NewBlockProfessorName = NewBlockProfessorNameTextBox.Text;
    }

    private void NewBlockRoomNameTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.NewBlockRoomName = NewBlockRoomNameTextBox.Text;
    }

    private void NewBlockGradeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingControls && NewBlockGradeComboBox.SelectedItem is int grade)
            _context.Manual.NewBlockGrade = grade;
    }

    private void NewBlockRowSpanComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingControls && NewBlockRowSpanComboBox.SelectedItem is int rowSpan)
            _context.Manual.NewBlockRowSpan = rowSpan;
    }

    private void NewBlockStructureEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.IsNewBlockStructureEnabled = NewBlockStructureEnabledCheckBox.IsChecked == true;
    }

    private void NewBlockStructureComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingControls && NewBlockStructureComboBox.SelectedItem is string structure)
            _context.Manual.NewBlockStructureText = structure;
    }

    private void NewBlockSectionCountTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingControls)
            return;

        if (int.TryParse(NewBlockSectionCountTextBox.Text, out var count))
            _context.Manual.NewBlockSectionCount = count;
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

    private static void SetTextIfDifferent(TextBox textBox, string text)
    {
        if (!string.Equals(textBox.Text, text, StringComparison.Ordinal))
            textBox.Text = text;
    }

    private static void ExecuteCommand(System.Windows.Input.ICommand command)
    {
        if (command.CanExecute(null))
            command.Execute(null);
    }

    private static void ExecuteCommand(System.Windows.Input.ICommand command, object? parameter)
    {
        if (command.CanExecute(parameter))
            command.Execute(parameter);
    }
}
