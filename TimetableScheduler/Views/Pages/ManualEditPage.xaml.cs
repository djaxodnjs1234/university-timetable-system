using System;
using System.Collections.Specialized;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Controls;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;
using TimetableScheduler.ViewModel.Pages;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Storage.Pickers;
using Windows.UI;
using WinRT.Interop;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ManualEditPage : Page
{
    private const double MinZoomScale = 0.7;
    private const double MaxZoomScale = 2.8;
    private const double ZoomStep = 0.1;
    private const double BaseVisualZoomScale = 0.7;
    private const int StagedBlocksPerRow = 2;
    private const double StagedBlockPeriodHeight = 42.0;

    private enum ManualViewMode
    {
        Unified,
        Grade,
        Professor,
        Room,
    }

    private enum ManualToolOverlayKind
    {
        Inspector,
        BlockStorage,
        Validation,
    }

    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();
    private bool _isUpdatingControls;
    private bool _updatePageQueued;
    private bool _savingCopyRequested;
    private ManualViewMode _viewMode = ManualViewMode.Unified;
    private double _zoomScale = 1.0;
    private double _stagedDragClickY;
    private bool _suppressNextStagedTap;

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
        ManualEditPreviewGrid.OperationFailed += ManualEditPreviewGrid_OperationFailed;
        ManualEditPreviewGrid.EnableCrossHover = true;
        ManualEditPreviewGrid.EnableSwapHover = true;
        ManualEditPreviewGrid.EnableDragDropMove = true;
        ManualEditPreviewGrid.CrossHoverEvaluator = args =>
            _context.Manual.SelectedStagedBlock != null
                ? _context.Manual.EvaluateStagedCrossDropHover(
                    args.Day,
                    args.Period,
                    args.Grade,
                    args.SubColumnIdx,
                    args.Assignment)
                : _context.Manual.EvaluateCrossHover(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
        ManualEditPreviewGrid.SwapHoverEvaluator = args =>
            _context.Manual.SelectedStagedBlock != null
                ? _context.Manual.EvaluateStagedSwapDropHover(
                    args.Day,
                    args.Period,
                    args.Grade,
                    args.SubColumnIdx,
                    args.Assignment)
                : _context.Manual.EvaluateSwapHover(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
        ManualEditPreviewGrid.CrossDropHoverEvaluator = args =>
            _context.Manual.SelectedStagedBlock != null
                ? _context.Manual.EvaluateStagedCrossDropHover(
                    args.Target.Day,
                    args.Target.Period,
                    args.Target.Grade,
                    args.Target.SubColumnIdx,
                    args.Target.Assignment)
                : _context.Manual.EvaluateCrossDropHover(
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
            _context.Manual.SelectedStagedBlock != null
                ? _context.Manual.EvaluateStagedSwapDropHover(
                    args.Target.Day,
                    args.Target.Period,
                    args.Target.Grade,
                    args.Target.SubColumnIdx,
                    args.Target.Assignment)
                : _context.Manual.EvaluateSwapDropHover(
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
        OpenInspectorButton.Click += (_, _) => ShowManualToolOverlay(ManualToolOverlayKind.Inspector);
        OpenBlockStorageButton.Click += (_, _) => OpenBlockStorage(focusEditor: true);
        OpenValidationStatusButton.Click += (_, _) => ShowManualToolOverlay(ManualToolOverlayKind.Validation);
        CloseManualToolOverlayButton.Click += (_, _) => HideManualToolOverlay();
        StageSelectedBlockButton.Click += (_, _) =>
            ExecuteStorageCommand(_context.Manual.StageSelectedBlockCommand, openStorage: true);
        ApplyRoomChangeButton.Click += (_, _) => ExecuteCommand(_context.Manual.ApplyRoomChangeCommand);
        ApplyProfessorChangeButton.Click += (_, _) => ExecuteCommand(_context.Manual.ApplyPrimaryProfessorChangeCommand);
        AddCoteachProfessorButton.Click += (_, _) => ExecuteCommand(_context.Manual.AddCoteachProfessorCommand);
        RemoveAssignedRoomButton.Click += RemoveAssignedRoomButton_Click;
        AddRoomButton.Click += (_, _) => ExecuteCommand(_context.Manual.AddSelectedRoomToAssignmentCommand);
        RemoveCoteachProfessorButton.Click += RemoveCoteachProfessorButton_Click;
        ClearStagedSelectionButton.Click += (_, _) =>
            ExecuteStorageCommand(_context.Manual.ClearStagedBlockSelectionCommand, openStorage: true);
        UpdateStagedBlockButton.Click += (_, _) =>
            ExecuteStorageCommand(_context.Manual.UpdateSelectedStagedBlockCommand, openStorage: true);
        DeleteStagedBlockButton.Click += (_, _) =>
            ExecuteStorageCommand(_context.Manual.DeleteSelectedStagedBlockCommand, openStorage: true);
        AddManualBlockButton.Click += (_, _) =>
            ExecuteStorageCommand(_context.Manual.AddManualBlockToStagingCommand, openStorage: true);
        ResetManualBlockButton.Click += (_, _) =>
            ExecuteStorageCommand(_context.Manual.ResetManualBlockEditorCommand, openStorage: true, focusEditor: true);
        ManualZoomOutButton.Click += (_, _) => ApplyManualZoomScale(_zoomScale - ZoomStep);
        ManualZoomInButton.Click += (_, _) => ApplyManualZoomScale(_zoomScale + ZoomStep);
        ManualZoomResetButton.Click += (_, _) => ApplyManualZoomScale(1.0);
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
        ApplyManualZoomScale(_zoomScale);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        try
        {
            _context.EnsureManualEditLoaded();
            _context.Manual.PropertyChanged -= Manual_PropertyChanged;
            _context.Manual.PropertyChanged += Manual_PropertyChanged;
            _context.Manual.SavedRequested -= Manual_SavedRequested;
            _context.Manual.SavedRequested += Manual_SavedRequested;
            _context.Manual.Grid.Rebuilt -= ManualGrid_Rebuilt;
            _context.Manual.Grid.Rebuilt += ManualGrid_Rebuilt;
            _context.Manual.StagedBlocks.CollectionChanged -= StagedBlocks_CollectionChanged;
            _context.Manual.StagedBlocks.CollectionChanged += StagedBlocks_CollectionChanged;
            ManualSaveNameTextBox.Text = _context.Manual.SaveName;
            ShowAdditionalRoomInfoToggle.IsOn = _context.Manual.ShowRoomAdditionalInfo;
            _viewMode = ManualViewMode.Unified;
            ManualScopeComboBox.ItemsSource = Array.Empty<NamedGridViewModel>();
            ManualScopeComboBox.SelectedItem = null;
            TryRenderManualGrid(_context.Manual.Grid);
            UpdateViewButtons();
            QueueUpdatePage();
        }
        catch (Exception ex)
        {
            ManualStatusText.Text = "수동편집 화면을 여는 중 오류가 발생했습니다.";
            App.ReportUnhandledException(ex, "수동편집 화면 진입 오류");
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        _context.Manual.PropertyChanged -= Manual_PropertyChanged;
        _context.Manual.SavedRequested -= Manual_SavedRequested;
        _context.Manual.Grid.Rebuilt -= ManualGrid_Rebuilt;
        _context.Manual.StagedBlocks.CollectionChanged -= StagedBlocks_CollectionChanged;
    }

    private void Manual_SavedRequested(object? sender, SavedTimetableRecord record)
    {
        _context.RecordActivity(
            "시간표 저장",
            record.Name,
            _savingCopyRequested
                ? "수동 편집에서 시간표 복사본을 저장했습니다."
                : "수동 편집에서 시간표를 저장했습니다.",
            AppRoute.SavedTimetable,
            record.Id);
    }

    private void ManualGrid_Rebuilt(object? sender, EventArgs e)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            QueueUpdatePage();
            return;
        }

        DispatcherQueue.TryEnqueue(QueueUpdatePage);
    }

    private void Manual_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            QueueUpdatePage();
            return;
        }

        DispatcherQueue.TryEnqueue(QueueUpdatePage);
    }

    private void StagedBlocks_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            QueueUpdatePage();
            return;
        }

        DispatcherQueue.TryEnqueue(QueueUpdatePage);
    }

    private void QueueUpdatePage()
    {
        if (_updatePageQueued)
            return;

        _updatePageQueued = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            try
            {
                _updatePageQueued = false;
                UpdatePage();
            }
            catch (Exception ex)
            {
                _updatePageQueued = false;
                ManualStatusText.Text = "수동편집 화면 상태를 갱신하지 못했습니다.";
                App.ReportUnhandledException(ex, "수동편집 화면 갱신 오류");
            }
        });
    }

    private void UpdatePage()
    {
        var manual = _context.Manual;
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
        RebuildConflictGroups();
        ManualEditFooterText.Text =
            $"선택: {(manual.HasInspectorSelection ? manual.SelectedSlotDisplayText : "없음")} · " +
            $"보관 블록: {manual.StagedBlockCount}개 · Cross: {manual.WorkingCrossLinks.Count}개";

        UpdateInspectorOptions();
        UpdateStagingOptions();
        if (_viewMode != ManualViewMode.Unified)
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
            RebuildStagedBlockCards();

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

    private void RebuildStagedBlockCards()
    {
        try
        {
            StagedBlocksHost.Children.Clear();
            var manual = _context.Manual;
            if (manual.StagedBlocks.Count == 0)
            {
                AddInlineStatusText(StagedBlocksHost, "보관된 블럭이 없습니다.");
                return;
            }

            Grid? currentRow = null;
            var currentColumn = 0;
            foreach (var item in manual.StagedBlocks.ToList())
            {
                if (currentRow == null || currentColumn >= StagedBlocksPerRow)
                {
                    currentRow = CreateStagedBlockRow();
                    StagedBlocksHost.Children.Add(currentRow);
                    currentColumn = 0;
                }

                var card = ManualEditPreviewGrid.CreateStagedAssignmentCard(item.Assignment, item.RowSpan, item.Grade);
                card.Tag = item;
                card.Height = Math.Max(36.0, StagedBlockPeriodHeight * Math.Max(1, item.RowSpan));
                card.Margin = new Thickness(0, 0, 6, 6);
                card.HorizontalAlignment = HorizontalAlignment.Stretch;
                card.CanDrag = true;
                var isSelected = string.Equals(manual.SelectedStagedBlock?.Id, item.Id, StringComparison.Ordinal);
                card.BorderBrush = isSelected
                    ? new SolidColorBrush(Color.FromArgb(255, 0x00, 0x5F, 0xB8))
                    : new SolidColorBrush(Color.FromArgb(0, 255, 255, 255));
                card.BorderThickness = isSelected
                    ? new Thickness(2)
                    : new Thickness(0);
                card.PointerPressed += StagedCard_PointerPressed;
                card.DragStarting += StagedCard_DragStarting;
                card.DropCompleted += StagedCard_DropCompleted;
                card.Tapped += StagedCard_Tapped;
                Grid.SetColumn(card, currentColumn);
                currentRow.Children.Add(card);
                currentColumn++;
            }
        }
        catch (Exception ex)
        {
            StagedBlocksHost.Children.Clear();
            AddInlineStatusText(StagedBlocksHost, "보관함 블럭을 표시하지 못했습니다.");
            App.ReportUnhandledException(ex, "수동편집 보관함 표시 오류");
        }
    }

    private static Grid CreateStagedBlockRow()
    {
        var row = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 0, 0, 2),
        };
        for (var i = 0; i < StagedBlocksPerRow; i++)
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        return row;
    }

    private void RebuildConflictGroups()
    {
        try
        {
            ManualConflictGroupsHost.Children.Clear();
            var groups = _context.Manual.ConflictGroups.ToList();
            if (groups.Count == 0)
            {
                AddInlineStatusText(ManualConflictGroupsHost, "현재 제약조건 위반이 없습니다.");
                return;
            }

            foreach (var group in groups)
                ManualConflictGroupsHost.Children.Add(CreateConflictGroupExpander(group));
        }
        catch (Exception ex)
        {
            ManualConflictGroupsHost.Children.Clear();
            AddInlineStatusText(ManualConflictGroupsHost, "검증 상태를 표시하지 못했습니다.");
            App.ReportUnhandledException(ex, "수동편집 검증 상태 표시 오류");
        }
    }

    private static void AddInlineStatusText(Panel host, string text)
    {
        host.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromArgb(255, 102, 102, 102)),
            TextWrapping = TextWrapping.Wrap,
        });
    }

    private UIElement CreateConflictGroupExpander(ConflictDisplayItem group)
    {
        var header = new TextBlock
        {
            Text = group.DisplayTitle,
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromArgb(255, 0xBA, 0x1A, 0x1A)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 2),
        };

        var body = new StackPanel();
        foreach (var line in group.Lines)
            body.Children.Add(CreateConflictLine(line));

        var content = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(255, 0xFF, 0xF8, 0xF8)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(255, 0xBA, 0x1A, 0x1A)),
            BorderThickness = new Thickness(4, 1, 1, 1),
            CornerRadius = new CornerRadius(2),
            Padding = new Thickness(12, 8, 12, 8),
            Child = body,
        };
        content.Tapped += (_, _) => ExecuteCommand(_context.Manual.FocusConflictCommand, group);

        return new Expander
        {
            Header = header,
            Content = content,
            IsExpanded = false,
            Margin = new Thickness(0, 0, 0, 6),
        };
    }

    private static UIElement CreateConflictLine(ConflictDisplayLine line)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var accentBrush = new SolidColorBrush(Color.FromArgb(255, 0xBA, 0x1A, 0x1A));
        var valueBrush = line.IsCourse
            ? new SolidColorBrush(Color.FromArgb(255, 0x11, 0x18, 0x27))
            : accentBrush;

        row.Children.Add(new TextBlock
        {
            Text = line.Label,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = accentBrush,
            Margin = new Thickness(0, 1, 6, 0),
            VerticalAlignment = VerticalAlignment.Top,
        });

        var value = new TextBlock
        {
            Text = line.Text,
            FontSize = 11,
            FontWeight = line.IsCourse ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = valueBrush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 1, 0, 0),
        };
        Grid.SetColumn(value, 1);
        row.Children.Add(value);
        return row;
    }

    private void UpdateScopeOptions()
    {
        if (_viewMode == ManualViewMode.Unified)
        {
            ManualScopeComboBox.ItemsSource = Array.Empty<NamedGridViewModel>();
            ManualScopeComboBox.SelectedItem = null;
            return;
        }

        _context.Manual.EnsureBreakdownViewsRendered();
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
            TryRenderManualGrid(_context.Manual.Grid);
            ApplyManualZoomScale(_zoomScale);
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

        TryRenderManualGrid(scope.Grid);
        ApplyManualZoomScale(_zoomScale);
    }

    private void TryRenderManualGrid(UnifiedTimetableViewModel? grid)
    {
        try
        {
            ManualEditPreviewGrid.MinimumTimetableColumns = grid?.DayGroups
                .Sum(group => Math.Max(1, group.TotalWidth)) ?? 0;
            ManualEditPreviewGrid.SetGrid(grid, "");
        }
        catch (Exception ex)
        {
            ManualStatusText.Text = "시간표 편집기를 표시하지 못했습니다.";
            App.ReportUnhandledException(ex, "수동편집 시간표 표시 오류");
        }
    }

    private void TryRenderManualGrid(TimetableGridViewModel? grid)
    {
        try
        {
            ManualEditPreviewGrid.SetGrid(grid, "");
        }
        catch (Exception ex)
        {
            ManualStatusText.Text = "시간표 편집기를 표시하지 못했습니다.";
            App.ReportUnhandledException(ex, "수동편집 시간표 표시 오류");
        }
    }

    private void ApplyManualZoomScale(double scale)
    {
        _zoomScale = Math.Clamp(Math.Round(scale * 10) / 10, MinZoomScale, MaxZoomScale);
        ManualEditPreviewGrid.ZoomScale = _zoomScale * BaseVisualZoomScale;
        ManualZoomPercentText.Text = $"{Math.Round(_zoomScale * 100):0}%";
    }

    private void UpdateViewButtons()
    {
        ManualUnifiedViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Unified);
        ManualGradeViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Grade);
        ManualProfessorViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Professor);
        ManualRoomViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Room);
    }

    private void OpenBlockStorage(bool focusEditor)
    {
        ShowManualToolOverlay(ManualToolOverlayKind.BlockStorage, focusEditor);
    }

    private void ShowManualToolOverlay(ManualToolOverlayKind kind, bool focusEditor = false)
    {
        ManualToolOverlay.Visibility = Visibility.Visible;
        InspectorOverlayContent.Visibility = kind == ManualToolOverlayKind.Inspector
            ? Visibility.Visible
            : Visibility.Collapsed;
        StagingDropHost.Visibility = kind == ManualToolOverlayKind.BlockStorage
            ? Visibility.Visible
            : Visibility.Collapsed;
        ValidationOverlayContent.Visibility = kind == ManualToolOverlayKind.Validation
            ? Visibility.Visible
            : Visibility.Collapsed;
        ManualToolOverlayTitle.Text = kind switch
        {
            ManualToolOverlayKind.BlockStorage => "블럭 보관함",
            ManualToolOverlayKind.Validation => "검증 상태",
            _ => "선택 정보",
        };

        if (kind != ManualToolOverlayKind.BlockStorage || !focusEditor)
            return;

        DispatcherQueue.TryEnqueue(() =>
        {
            NewBlockCourseNameTextBox.Focus(FocusState.Programmatic);
            NewBlockCourseNameTextBox.SelectAll();
        });
    }

    private void HideManualToolOverlay()
    {
        ManualToolOverlay.Visibility = Visibility.Collapsed;
    }

    private void ExecuteStorageCommand(
        System.Windows.Input.ICommand command,
        bool openStorage,
        bool focusEditor = false)
    {
        try
        {
            if (command.CanExecute(null))
                command.Execute(null);
            if (openStorage)
                OpenBlockStorage(focusEditor);
            QueueUpdatePage();
        }
        catch (Exception ex)
        {
            if (openStorage)
                OpenBlockStorage(focusEditor);
            ManualBlockStatusText.Text = "블럭 보관함 기능을 실행하지 못했습니다.";
            App.ReportUnhandledException(ex, "블럭 보관함 기능 오류");
        }
    }

    private void RunManualEditAction(Action action, string errorMessage)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            ReportManualEditFailure(ex, errorMessage);
        }
        finally
        {
            QueueUpdatePage();
        }
    }

    private void ReportManualEditFailure(Exception ex, string message)
    {
        _context.Manual.StatusMessage = message;
        ManualStatusText.Text = message;
        App.ReportUnhandledException(ex, message);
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

    private void ManualEditPreviewGrid_OperationFailed(object? sender, string message)
    {
        ManualStatusText.Text = message;
        _context.Manual.StatusMessage = message;
    }

    private void ManualEditPreviewGrid_CellTapped(object? sender, TimetableGridCellTappedEventArgs args)
    {
        RunManualEditAction(
            () => _context.Manual.HandleCellClick(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment),
            "셀 선택 중 오류가 발생했습니다.");
    }

    private void ManualEditPreviewGrid_CrossAddRequested(object? sender, TimetableGridCellTappedEventArgs args)
    {
        if (args.Assignment == null)
            return;

        RunManualEditAction(
            () =>
            {
                if (_context.Manual.SelectedStagedBlock != null)
                {
                    _context.Manual.HandleStagedCrossDrop(
                        args.Day,
                        args.Period,
                        args.Grade,
                        args.SubColumnIdx,
                        args.Assignment);
                }
                else
                {
                    _context.Manual.HandleCrossAddRequested(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
                }
            },
            "Cross 처리 중 오류가 발생했습니다.");
    }

    private void ManualEditPreviewGrid_SwapRequested(object? sender, TimetableGridCellTappedEventArgs args)
    {
        if (args.Assignment == null)
            return;

        RunManualEditAction(
            () =>
            {
                if (_context.Manual.SelectedStagedBlock != null)
                {
                    _context.Manual.HandleStagedSwapDrop(
                        args.Day,
                        args.Period,
                        args.Grade,
                        args.SubColumnIdx,
                        args.Assignment);
                }
                else
                {
                    _context.Manual.HandleSwapRequested(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment);
                }
            },
            "Swap 처리 중 오류가 발생했습니다.");
    }

    private void ManualEditPreviewGrid_DropMoveRequested(object? sender, TimetableGridCellDropEventArgs args)
    {
        RunManualEditAction(
            () =>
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
            },
            "드래그 이동 중 오류가 발생했습니다.");
    }

    private void ManualEditPreviewGrid_CrossDropRequested(object? sender, TimetableGridCellDropEventArgs args)
    {
        RunManualEditAction(
            () =>
            {
                if (_context.Manual.SelectedStagedBlock != null)
                {
                    _context.Manual.HandleStagedCrossDrop(
                        args.Target.Day,
                        args.Target.Period,
                        args.Target.Grade,
                        args.Target.SubColumnIdx,
                        args.Target.Assignment);
                }
                else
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
                }
            },
            "Cross 드롭 중 오류가 발생했습니다.");
    }

    private void ManualEditPreviewGrid_SwapDropRequested(object? sender, TimetableGridCellDropEventArgs args)
    {
        RunManualEditAction(
            () =>
            {
                if (_context.Manual.SelectedStagedBlock != null)
                {
                    _context.Manual.HandleStagedSwapDrop(
                        args.Target.Day,
                        args.Target.Period,
                        args.Target.Grade,
                        args.Target.SubColumnIdx,
                        args.Target.Assignment);
                }
                else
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
                }
            },
            "Swap 드롭 중 오류가 발생했습니다.");
    }

    private void ManualEditPreviewGrid_DragMovePreviewStarted(object? sender, TimetableGridCellTappedEventArgs args)
    {
        RunManualEditAction(
            () => _context.Manual.BeginDragMovePreview(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment),
            "드래그 미리보기 시작 중 오류가 발생했습니다.");
    }

    private void ManualEditPreviewGrid_DragMovePreviewEnded(object? sender, EventArgs args)
    {
        RunManualEditAction(
            _context.Manual.EndDragMovePreview,
            "드래그 미리보기 종료 중 오류가 발생했습니다.");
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

    private void StagedCard_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement element)
                _stagedDragClickY = e.GetCurrentPoint(element).Position.Y;
        }
        catch (Exception ex)
        {
            ReportManualEditFailure(ex, "보관함 블럭 드래그 위치를 확인하지 못했습니다.");
        }
    }

    private void StagedCard_DragStarting(UIElement sender, DragStartingEventArgs args)
    {
        try
        {
            if (sender is not FrameworkElement { Tag: ManualEditViewModel.StagedBlockItem item } element)
            {
                args.Cancel = true;
                return;
            }

            _context.Manual.SelectedStagedBlock = item;
            var rowSpan = Math.Max(1, item.RowSpan);
            var periodHeight = element.ActualHeight / rowSpan;
            var grabbedPeriodOffset = periodHeight > 0
                ? Math.Clamp((int)(_stagedDragClickY / periodHeight), 0, rowSpan - 1)
                : 0;
            var source = new TimetableGridCellTappedEventArgs(
                item.SourceDay,
                item.SourcePeriod,
                item.Grade,
                0,
                item.Assignment);

            ManualEditPreviewGrid.BeginExternalDrag(source, grabbedPeriodOffset);
            args.Data.RequestedOperation = DataPackageOperation.Move;
            args.Data.SetText("TimetableScheduler.UnifiedCellDrag");
            element.Opacity = 0.45;
            _suppressNextStagedTap = true;
        }
        catch (Exception ex)
        {
            args.Cancel = true;
            ReportManualEditFailure(ex, "보관함 블럭 드래그를 시작하지 못했습니다.");
        }
    }

    private void StagedCard_DropCompleted(UIElement sender, DropCompletedEventArgs args)
    {
        try
        {
            sender.Opacity = 1.0;
            ManualEditPreviewGrid.EndExternalDrag();
            DispatcherQueue.TryEnqueue(() => _suppressNextStagedTap = false);
            QueueUpdatePage();
        }
        catch (Exception ex)
        {
            ReportManualEditFailure(ex, "보관함 블럭 드래그를 정리하지 못했습니다.");
            DispatcherQueue.TryEnqueue(() => _suppressNextStagedTap = false);
        }
    }

    private void StagedCard_Tapped(object sender, TappedRoutedEventArgs e)
    {
        try
        {
            if (_suppressNextStagedTap)
            {
                e.Handled = true;
                return;
            }

            if (sender is not FrameworkElement { Tag: ManualEditViewModel.StagedBlockItem item })
                return;

            if (string.Equals(_context.Manual.SelectedStagedBlock?.Id, item.Id, StringComparison.Ordinal))
                ExecuteCommand(_context.Manual.ClearStagedBlockSelectionCommand);
            else
                _context.Manual.SelectedStagedBlock = item;

            QueueUpdatePage();
            e.Handled = true;
        }
        catch (Exception ex)
        {
            e.Handled = true;
            ReportManualEditFailure(ex, "보관함 블럭 선택 중 오류가 발생했습니다.");
            QueueUpdatePage();
        }
    }

    private void StagingDropHost_DragOver(object sender, DragEventArgs e)
    {
        try
        {
            e.AcceptedOperation = ManualEditPreviewGrid.ActiveInternalDragSource?.Assignment != null
                ? DataPackageOperation.Move
                : DataPackageOperation.None;
            e.Handled = true;
        }
        catch (Exception ex)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            e.Handled = true;
            ReportManualEditFailure(ex, "보관함 드롭 위치를 확인하지 못했습니다.");
        }
    }

    private void StagingDropHost_Drop(object sender, DragEventArgs e)
    {
        RunManualEditAction(
            () =>
            {
                var source = ManualEditPreviewGrid.ActiveInternalDragSource;
                if (source?.Assignment == null)
                    return;

                _context.Manual.SelectCell(
                    source.Day,
                    source.Period,
                    source.Grade,
                    source.SubColumnIdx,
                    source.Assignment);
                ExecuteStorageCommand(_context.Manual.StageSelectedBlockCommand, openStorage: true);
                e.Handled = true;
            },
            "시간표 블럭을 보관함으로 옮기지 못했습니다.");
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
        {
            _savingCopyRequested = true;
            try
            {
                _context.Manual.SaveCopyCommand.Execute(null);
            }
            finally
            {
                _savingCopyRequested = false;
            }
        }
        QueueUpdatePage();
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
        _context.RecordActivity(
            "내보내기",
            _context.Manual.SaveName,
            $"Excel 파일을 저장했습니다: {Path.GetFileName(file.Path)}",
            AppRoute.Export,
            _context.Manual.EditingSavedTimetableId);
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
