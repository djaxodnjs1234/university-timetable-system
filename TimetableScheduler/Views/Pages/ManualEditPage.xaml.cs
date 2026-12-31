using System;
using System.Collections.Specialized;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Controls;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;
using TimetableScheduler.ViewModel.Pages;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.UI;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ManualEditPage : Page
{
    private const double MinManualToolWidth = 360;
    private const double MaxManualToolWidth = 720;
    private const int MinManualBlockPropertiesColumns = 3;
    private const int MaxManualBlockPropertiesColumns = 5;
    private const double ManualBlockPropertyColumnWidth = 120;
    private const double MinZoomScale = 0.5;
    private const double MaxZoomScale = 2.0;
    private const double ZoomStep = 0.1;
    private const double BaseVisualZoomScale = 1.0;

    private enum ManualViewMode
    {
        Unified,
        Grade,
        Professor,
        Room,
    }

    private enum ManualToolOverlayKind
    {
        BlockEditor,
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
    private bool _isStagedBlockDragActive;
    private bool _isManualToolPanelResizing;
    private bool _manualToolWidthWasAdjusted;
    private bool _isBlockEditorAdvancedVisible;
    private bool _isBlockEditorEditing;
    private bool _isRebuildingConflictGroups;
    private BlockEditorValues? _blockEditorBaseline;
    private string _inspectedBlockKey = "";
    private string _manualBlockPropertiesVisibilitySignature = "";
    private string _stagedCardsSignature = "";
    private readonly HashSet<string> _expandedConflictGroupKeys = new(StringComparer.Ordinal);
    private bool _hadStagedBlocks;
    private TimetableGridCellTappedEventArgs? _lastTappedAssignment;
    private DateTimeOffset _lastAssignmentTapAt;
    private int _manualBlockPropertiesColumnCount;
    private double _manualToolResizeStartX;
    private double _manualToolResizeStartWidth;
    private Storyboard? _manualToolOverlayStoryboard;

    private sealed record BlockEditorValues(
        ManualEditViewModel.ManualBlockKind Kind,
        string CourseName,
        string ProfessorName,
        string CoteachProfessorNames,
        string RoomName,
        string SharedRoomNames,
        int Grade,
        int RowSpan,
        string Structure,
        int SectionCount);

    public ManualEditPage()
    {
        InitializeComponent();
        ManualToolOverlay.SizeChanged += (_, _) =>
            DispatcherQueue.TryEnqueue(UpdateManualBlockPropertiesLayout);
        SizeChanged += (_, args) =>
        {
            var maximumWidth = GetMaximumManualToolWidth(args.NewSize.Width);
            ManualToolOverlay.Width = _manualToolWidthWasAdjusted
                ? Math.Clamp(ManualToolOverlay.Width, MinManualToolWidth, maximumWidth)
                : MinManualToolWidth;
            UpdateManualBlockPropertiesLayout();
        };
        ManualEditPreviewGrid.SizeChanged += (_, _) =>
        {
            if (ManualEditPreviewGrid.HasMeasuredStagedCardLayout)
                RebuildStagedBlockCards();
            else
                ResizeStagedBlockCards();
        };
        UpdateManualBlockPropertiesLayout();
        NavigationIntent.Attach(this);
        // The staged-block cards and conflict cards are built in code, so repaint on a theme switch.
        ActualThemeChanged += (_, _) =>
        {
            _stagedCardsSignature = "";
            RebuildStagedBlockCards();
            RebuildConflictGroups();
        };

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
        OpenBlockEditorButton.Click += (_, _) => OpenBlockEditor(focusEditor: false);
        OpenValidationStatusButton.Click += (_, _) => ShowManualToolOverlay(ManualToolOverlayKind.Validation);
        CloseManualToolOverlayButton.Click += (_, _) => HideManualToolOverlay();
        StageSelectedBlockButton.Click += (_, _) =>
            ExecuteStorageCommand(_context.Manual.StageSelectedBlockCommand, focusEditor: true);
        DeleteStagedBlockButton.Click += (_, _) =>
            ExecuteStorageCommand(_context.Manual.DeleteSelectedStagedBlockCommand, focusEditor: true);
        DeleteSelectedBlockButton.Click += async (_, _) => await ConfirmDeleteSelectedCourseAsync();
        UnlockSelectedFixedTimeButton.Click += (_, _) =>
            ExecuteStorageCommand(_context.Manual.UnlockSelectedFixedTimeCommand, focusEditor: true);
        EditSelectedBlockButton.Click += (_, _) => BeginBlockEditorEdit(isNewBlock: false);
        CreateNewBlockButton.Click += (_, _) => BeginBlockEditorEdit(isNewBlock: true);
        ApplyBlockEditorToSelectionButton.Click += async (_, _) => await SaveBlockEditorChangesAsync();
        AddManualBlockButton.Click += (_, _) => AddManualBlockToStaging();
        ResetManualBlockButton.Click += (_, _) => CancelBlockEditorEdit();
        ToggleBlockEditorAdvancedButton.Click += (_, _) =>
        {
            _isBlockEditorAdvancedVisible = !_isBlockEditorAdvancedVisible;
            UpdateBlockEditorAdvancedVisibility();
        };
        ManualZoomOutButton.Click += (_, _) => ApplyManualZoomScale(_zoomScale - ZoomStep);
        ManualZoomInButton.Click += (_, _) => ApplyManualZoomScale(_zoomScale + ZoomStep);
        ManualZoomResetButton.Click += (_, _) => ApplyManualZoomScale(1.0);
        SaveManualTimetableButton.Click += SaveManualTimetableButton_Click;
        SaveManualTimetableAsButton.Click += SaveManualTimetableAsButton_Click;
        ExportManualExcelButton.Click += ExportManualExcelButton_Click;
        ShowAdditionalRoomInfoToggle.Toggled += ShowAdditionalRoomInfoToggle_Toggled;
        ManualBlockKindComboBox.SelectionChanged += ManualBlockKindComboBox_SelectionChanged;
        NewBlockCourseNameTextBox.TextChanged += NewBlockCourseNameTextBox_TextChanged;
        NewBlockProfessorNameComboBox.SelectionChanged += NewBlockProfessorNameComboBox_SelectionChanged;
        NewBlockProfessorNameComboBox.TextSubmitted += NewBlockProfessorNameComboBox_TextSubmitted;
        NewBlockProfessorNameComboBox.LostFocus += NewBlockProfessorNameComboBox_LostFocus;
        NewBlockProfessorNameComboBox.RegisterPropertyChangedCallback(ComboBox.TextProperty, (_, _) =>
        {
            if (!_isUpdatingControls)
                _context.Manual.NewBlockProfessorName = NewBlockProfessorNameComboBox.Text;
        });
        AddBlockCoteachProfessorButton.Click += (_, _) => AddManualBlockListItem(
            NewBlockCoteachProfessorAddComboBox,
            _context.Manual.NewBlockCoteachProfessorNames,
            value => _context.Manual.NewBlockCoteachProfessorNames = value,
            NewBlockCoteachProfessorList);
        AddBlockSharedRoomButton.Click += (_, _) => AddManualBlockListItem(
            NewBlockSharedRoomAddComboBox,
            _context.Manual.NewBlockSharedRoomNames,
            value => _context.Manual.NewBlockSharedRoomNames = value,
            NewBlockSharedRoomList);
        NewBlockRoomNameComboBox.SelectionChanged += NewBlockRoomNameComboBox_SelectionChanged;
        NewBlockRoomNameComboBox.TextSubmitted += NewBlockRoomNameComboBox_TextSubmitted;
        NewBlockRoomNameComboBox.LostFocus += NewBlockRoomNameComboBox_LostFocus;
        NewBlockRoomNameComboBox.RegisterPropertyChangedCallback(ComboBox.TextProperty, (_, _) =>
        {
            if (!_isUpdatingControls)
                _context.Manual.NewBlockRoomName = NewBlockRoomNameComboBox.Text;
        });
        NewBlockGradeComboBox.SelectionChanged += NewBlockGradeComboBox_SelectionChanged;
        NewBlockRowSpanComboBox.SelectionChanged += NewBlockRowSpanComboBox_SelectionChanged;
        NewBlockStructureComboBox.SelectionChanged += NewBlockStructureComboBox_SelectionChanged;
        NewBlockSectionCountComboBox.SelectionChanged += NewBlockSectionCountComboBox_SelectionChanged;
        UpdateBlockEditorAdvancedVisibility();
        ApplyManualZoomScale(_zoomScale);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        try
        {
            if (!_context.EnsureManualEditLoaded())
            {
                ManualStatusText.Text = "편집할 저장 시간표를 찾을 수 없습니다. 전체 시간표에서 다시 선택해 주세요.";
                return;
            }
            _context.Manual.PropertyChanged -= Manual_PropertyChanged;
            _context.Manual.PropertyChanged += Manual_PropertyChanged;
            _context.Manual.SavedRequested -= Manual_SavedRequested;
            _context.Manual.SavedRequested += Manual_SavedRequested;
            _context.Manual.Grid.Rebuilt -= ManualGrid_Rebuilt;
            _context.Manual.Grid.Rebuilt += ManualGrid_Rebuilt;
            _context.Manual.StagedBlocks.CollectionChanged -= StagedBlocks_CollectionChanged;
            _context.Manual.StagedBlocks.CollectionChanged += StagedBlocks_CollectionChanged;
            _context.Manual.ShowRoomAdditionalInfo = true;
            ShowAdditionalRoomInfoToggle.IsOn = true;
            ManualEditPreviewGrid.FitRowsToAvailableHeight = false;
            ManualEditPreviewGrid.ShowAssignmentDetails = ShowAdditionalRoomInfoToggle.IsOn;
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
        _context.Selection.SelectedTimetable = record;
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
        if (e.PropertyName is nameof(ManualEditViewModel.SelectedAssignment)
            or nameof(ManualEditViewModel.SelectedStagedBlock)
            or nameof(ManualEditViewModel.InspectorAssignment))
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (_context.Manual.InspectorAssignment == null)
                    CloseExpandedConflictAccordions();
            });
        }

        if (DispatcherQueue.HasThreadAccess)
        {
            QueueUpdatePage();
            return;
        }

        DispatcherQueue.TryEnqueue(QueueUpdatePage);
    }

    private void CloseExpandedConflictAccordions()
    {
        foreach (var expander in ManualConflictGroupsHost.Children
                     .OfType<Expander>()
                     .Where(expander => expander.IsExpanded)
                     .ToList())
            expander.IsExpanded = false;

        _expandedConflictGroupKeys.Clear();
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
        UpdateViolationStatusText();
        RebuildConflictGroups();
        UpdateStagingOptions();
        if (_viewMode != ManualViewMode.Unified)
            UpdateScopeOptions();
        UpdateViewButtons();
        UpdateUndoRedoButtons();
        UpdateValidationStatusButton();
    }

    private void UpdateUndoRedoButtons()
    {
        ManualUndoButton.IsEnabled = _context.Manual.UndoCommand.CanExecute(null);
        ManualRedoButton.IsEnabled = _context.Manual.RedoCommand.CanExecute(null);
    }

    private void UpdateStagingOptions()
    {
        _isUpdatingControls = true;
        try
        {
            var manual = _context.Manual;
            if (manual.HasStagedBlocks != _hadStagedBlocks)
            {
                BlockStorageExpander.IsExpanded = manual.HasStagedBlocks;
                _hadStagedBlocks = manual.HasStagedBlocks;
            }
            var inspectedBlockKey = manual.SelectedStagedBlock is { } stagedKey
                ? $"staged:{stagedKey.Id}"
                : manual.SelectedAssignment is { } assignmentKey
                    ? $"grid:{assignmentKey.AssignmentId}:{manual.SelectedDay}:{manual.SelectedPeriod}"
                    : "";
            if (!string.Equals(_inspectedBlockKey, inspectedBlockKey, StringComparison.Ordinal))
            {
                _inspectedBlockKey = inspectedBlockKey;
                _isBlockEditorEditing = false;
                _blockEditorBaseline = null;
            }
            if (!_isStagedBlockDragActive)
                RebuildStagedBlockCards();
            StagedBlocksHintText.Visibility = manual.StagedBlocks.Count > 0
                ? Visibility.Visible
                : Visibility.Collapsed;

            var kindOptions = manual.ManualBlockKindOptions.ToList();
            SetComboBoxItemsIfChanged(ManualBlockKindComboBox, kindOptions);
            ManualBlockKindComboBox.SelectedItem = kindOptions.FirstOrDefault(option => option.Kind == manual.NewBlockKind)
                ?? kindOptions.FirstOrDefault();

            SetTextIfDifferent(NewBlockCourseNameTextBox, manual.NewBlockCourseName);
            SetComboBoxItemsIfChanged(NewBlockProfessorNameComboBox, manual.ProfessorOptions.ToList());
            SetComboBoxTextIfDifferent(NewBlockProfessorNameComboBox, manual.NewBlockProfessorName);
            SetComboBoxItemsIfChanged(
                NewBlockCoteachProfessorAddComboBox,
                FilterManualBlockAddOptions(
                    manual.ProfessorOptions,
                    manual.NewBlockProfessorName,
                    manual.NewBlockCoteachProfessorNames,
                    option => option.DisplayName));
            var roomOptions = manual.ManualBlockRoomOptions.ToList();
            SetComboBoxItemsIfChanged(NewBlockRoomNameComboBox, roomOptions);
            NewBlockRoomNameComboBox.SelectedItem = roomOptions.FirstOrDefault(option =>
                string.Equals(option.DisplayName, manual.NewBlockRoomName, StringComparison.Ordinal));
            SetComboBoxTextIfDifferent(NewBlockRoomNameComboBox, manual.NewBlockRoomName);
            SetComboBoxItemsIfChanged(
                NewBlockSharedRoomAddComboBox,
                FilterManualBlockAddOptions(
                    roomOptions,
                    manual.NewBlockRoomName,
                    manual.NewBlockSharedRoomNames,
                    option => option.DisplayName));
            UpdateManualBlockItemList(
                NewBlockCoteachProfessorList,
                manual.NewBlockCoteachProfessorNames,
                name => RemoveManualBlockListItem(name, manual.NewBlockCoteachProfessorNames, value => manual.NewBlockCoteachProfessorNames = value, NewBlockCoteachProfessorList));
            UpdateManualBlockItemList(
                NewBlockSharedRoomList,
                manual.NewBlockSharedRoomNames,
                name => RemoveManualBlockListItem(name, manual.NewBlockSharedRoomNames, value => manual.NewBlockSharedRoomNames = value, NewBlockSharedRoomList));

            SetComboBoxItemsIfChanged(NewBlockGradeComboBox, manual.ManualBlockGradeOptions);
            NewBlockGradeComboBox.SelectedItem = manual.NewBlockGrade;
            NewBlockGradeComboBox.Text = manual.NewBlockGrade.ToString();
            SetComboBoxItemsIfChanged(NewBlockRowSpanComboBox, manual.ManualBlockWeeklyHourOptions);
            NewBlockRowSpanComboBox.SelectedItem = manual.NewBlockRowSpan;
            NewBlockRowSpanComboBox.Text = manual.NewBlockRowSpan.ToString();
            SetComboBoxItemsIfChanged(NewBlockSectionCountComboBox, Enumerable.Range(1, 9).ToList());
            NewBlockSectionCountComboBox.SelectedItem = manual.NewBlockSectionCount;
            NewBlockSectionCountComboBox.Text = manual.NewBlockSectionCount.ToString();
            var structureOptions = manual.NewBlockStructureOptions.ToList();
            SetComboBoxItemsIfChanged(NewBlockStructureComboBox, structureOptions);
            NewBlockStructureComboBox.SelectedItem = structureOptions.FirstOrDefault(option =>
                string.Equals(option, manual.NewBlockStructureText, StringComparison.Ordinal));
            NewBlockStructureComboBox.Text = manual.NewBlockStructureText;
            UpdateManualBlockEditorFieldVisibility(manual);
            UpdateManualBlockPropertiesLayout();
            var hasSelection = manual.InspectorAssignment != null;
            BlockInspectorFields.IsEnabled = _isBlockEditorEditing;
            BlockInspectorFields.Opacity = _isBlockEditorEditing ? 1 : 0.72;
            ManualBlockStatusText.Text = manual.ManualBlockStatusMessage;
            StageSelectedBlockButton.IsEnabled = manual.StageSelectedBlockCommand.CanExecute(null);
            DeleteStagedBlockButton.IsEnabled = manual.SelectedStagedBlock != null
                && manual.DeleteSelectedStagedBlockCommand.CanExecute(null);
            DeleteSelectedBlockButton.Visibility = hasSelection && !_isBlockEditorEditing
                ? Visibility.Visible
                : Visibility.Collapsed;
            DeleteSelectedBlockButton.IsEnabled = hasSelection && manual.DeleteSelectedBlockCommand.CanExecute(null);
            UnlockSelectedFixedTimeButton.Visibility = manual.UnlockSelectedFixedTimeCommand.CanExecute(null)
                && !_isBlockEditorEditing ? Visibility.Visible : Visibility.Collapsed;
            var canEditSelectedBlock = manual.SelectedStagedBlock is { Assignment.IsSchoolFixed: false }
                || manual.SelectedStagedBlock == null && manual.SelectedAssignment is { IsSchoolFixed: false }
                    && !manual.UnlockSelectedFixedTimeCommand.CanExecute(null);
            EditSelectedBlockButton.Visibility = hasSelection && canEditSelectedBlock && !_isBlockEditorEditing
                ? Visibility.Visible
                : Visibility.Collapsed;
            EditSelectedBlockButton.IsEnabled = hasSelection && canEditSelectedBlock && !_isBlockEditorEditing;
            CreateNewBlockButton.IsEnabled = !hasSelection && !_isBlockEditorEditing;
            ApplyBlockEditorToSelectionButton.Visibility = hasSelection && canEditSelectedBlock && _isBlockEditorEditing
                ? Visibility.Visible
                : Visibility.Collapsed;
            ApplyBlockEditorToSelectionButton.IsEnabled = hasSelection
                && canEditSelectedBlock
                && _isBlockEditorEditing
                && CanSaveBlockEditorChanges(manual);
            AddManualBlockButton.IsEnabled = !hasSelection
                && _isBlockEditorEditing
                && HasRequiredManualBlockFields(manual);
            CreateNewBlockButton.Visibility = !hasSelection && !_isBlockEditorEditing
                ? Visibility.Visible
                : Visibility.Collapsed;
            AddManualBlockButton.Visibility = !hasSelection && _isBlockEditorEditing
                ? Visibility.Visible
                : Visibility.Collapsed;
            ResetManualBlockButton.Visibility = _isBlockEditorEditing ? Visibility.Visible : Visibility.Collapsed;
            ResetManualBlockButton.IsEnabled = _isBlockEditorEditing;
        }
        finally
        {
            _isUpdatingControls = false;
        }
    }

    private void ManualBlockPropertiesGrid_SizeChanged(object sender, SizeChangedEventArgs e) =>
        UpdateManualBlockPropertiesLayout();

    private void UpdateManualBlockPropertiesLayout()
    {
        var panelWidth = double.IsNaN(ManualToolOverlay.Width)
            ? ManualToolOverlay.ActualWidth
            : ManualToolOverlay.Width;
        var propertyWidth = Math.Max(
            0,
            panelWidth - ManualToolOverlay.Padding.Left - ManualToolOverlay.Padding.Right);
        var columnCount = Math.Clamp(
            (int)Math.Floor(propertyWidth / ManualBlockPropertyColumnWidth),
            MinManualBlockPropertiesColumns,
            MaxManualBlockPropertiesColumns);
        var visibilitySignature = string.Join(",", new FrameworkElement[]
        {
            ManualBlockKindComboBox,
            NewBlockCourseNameTextBox,
            NewBlockProfessorNameComboBox,
            NewBlockGradeComboBox,
            NewBlockRowSpanComboBox,
            NewBlockRoomNameComboBox,
            ToggleBlockEditorAdvancedButton,
            BlockEditorAdvancedFields,
            NewBlockStructureComboBox,
            NewBlockSectionCountComboBox,
        }.Select(control => control.Visibility == Visibility.Visible ? "1" : "0"));
        if (_manualBlockPropertiesColumnCount == columnCount
            && _manualBlockPropertiesVisibilitySignature == visibilitySignature
            && ManualBlockPropertiesGrid.RowDefinitions.Count > 0)
        {
            return;
        }

        _manualBlockPropertiesColumnCount = columnCount;
        _manualBlockPropertiesVisibilitySignature = visibilitySignature;
        ManualBlockPropertiesGrid.ColumnDefinitions.Clear();
        ManualBlockPropertiesGrid.RowDefinitions.Clear();
        for (var columnIndex = 0; columnIndex < columnCount; columnIndex++)
            ManualBlockPropertiesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var row = 0;
        var column = 0;
        PlacePropertyCell(ManualBlockKindComboBox, ref row, ref column, columnCount, 2);
        PlacePropertyCell(NewBlockSectionCountComboBox, ref row, ref column, columnCount, 1);
        PlacePropertyFullWidth(NewBlockCourseNameTextBox, ref row, ref column, columnCount);
        PlacePropertyCell(NewBlockProfessorNameComboBox, ref row, ref column, columnCount, 1);
        PlacePropertyCell(NewBlockGradeComboBox, ref row, ref column, columnCount, 1);
        PlacePropertyCell(NewBlockRowSpanComboBox, ref row, ref column, columnCount, 1);
        PlacePropertyCell(NewBlockRoomNameComboBox, ref row, ref column, columnCount, 1);
        PlacePropertyCell(NewBlockStructureComboBox, ref row, ref column, columnCount, 1);
        PlacePropertyFullWidth(ToggleBlockEditorAdvancedButton, ref row, ref column, columnCount);
        PlacePropertyFullWidth(BlockEditorAdvancedFields, ref row, ref column, columnCount);
    }

    private void PlacePropertyCell(FrameworkElement control, ref int row, ref int column, int columnCount, int span)
    {
        if (control.Visibility != Visibility.Visible)
            return;
        if (column + span > columnCount)
        {
            row++;
            column = 0;
        }
        EnsurePropertyRow(row);
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        Grid.SetColumnSpan(control, span);
        column += span;
        if (column >= columnCount)
        {
            row++;
            column = 0;
        }
    }

    private void PlacePropertyFullWidth(FrameworkElement control, ref int row, ref int column, int columnCount)
    {
        if (control.Visibility != Visibility.Visible)
            return;
        if (column > 0)
        {
            row++;
            column = 0;
        }
        EnsurePropertyRow(row);
        Grid.SetRow(control, row);
        Grid.SetColumn(control, 0);
        Grid.SetColumnSpan(control, columnCount);
        row++;
    }

    private void EnsurePropertyRow(int row)
    {
        while (ManualBlockPropertiesGrid.RowDefinitions.Count <= row)
            ManualBlockPropertiesGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
    }

    private void UpdateManualBlockEditorFieldVisibility(ManualEditViewModel manual)
    {
        var isCourseMode = manual.NewBlockKind == ManualEditViewModel.ManualBlockKind.Course;
        var isGradeFixedMode = manual.NewBlockKind == ManualEditViewModel.ManualBlockKind.GradeFixed;
        var isCreating = manual.SelectedStagedBlock == null && manual.SelectedAssignment == null;
        var isEditingTimetableBlock = manual.SelectedStagedBlock == null && manual.SelectedAssignment != null;
        var selectedBlockIsFixed = manual.SelectedStagedBlock?.Assignment.IsSchoolFixed == true
            || manual.SelectedAssignment?.IsSchoolFixed == true;
        var hasSelection = manual.InspectorAssignment != null;
        var canEditCourseProperties = isCourseMode && !selectedBlockIsFixed;
        ManualBlockKindComboBox.Visibility = isCreating || hasSelection ? Visibility.Visible : Visibility.Collapsed;
        NewBlockCourseNameTextBox.Visibility = canEditCourseProperties ? Visibility.Visible : Visibility.Collapsed;
        NewBlockProfessorNameComboBox.Visibility = canEditCourseProperties ? Visibility.Visible : Visibility.Collapsed;
        NewBlockGradeComboBox.Visibility = hasSelection || (isCreating && (isCourseMode || isGradeFixedMode))
            ? Visibility.Visible
            : Visibility.Collapsed;
        NewBlockRowSpanComboBox.Visibility = hasSelection || (isCreating && !selectedBlockIsFixed)
            ? Visibility.Visible
            : Visibility.Collapsed;
        NewBlockRoomNameComboBox.Visibility = canEditCourseProperties ? Visibility.Visible : Visibility.Collapsed;
        NewBlockCourseNameTextBox.IsReadOnly = hasSelection;
        NewBlockCourseNameTextBox.IsEnabled = !hasSelection;
        NewBlockCourseNameTextBox.Foreground = ThemeBrushes.Get(
            this,
            hasSelection ? "InkMutedBrush" : "InkBrush");
        ToggleBlockEditorAdvancedButton.Visibility = canEditCourseProperties ? Visibility.Visible : Visibility.Collapsed;
        BlockEditorAdvancedFields.Visibility = canEditCourseProperties && (_isBlockEditorAdvancedVisible || hasSelection)
            ? Visibility.Visible
            : Visibility.Collapsed;
        NewBlockStructureComboBox.Visibility = canEditCourseProperties
            ? Visibility.Visible
            : Visibility.Collapsed;
        NewBlockSectionCountComboBox.Visibility = canEditCourseProperties && (isCreating || hasSelection)
            ? Visibility.Visible
            : Visibility.Collapsed;
        ManualBlockKindComboBox.IsEnabled = _isBlockEditorEditing;
        NewBlockGradeComboBox.IsEnabled = _isBlockEditorEditing;
        NewBlockRowSpanComboBox.IsEnabled = _isBlockEditorEditing;
        NewBlockStructureComboBox.IsEnabled = _isBlockEditorEditing;
        NewBlockSectionCountComboBox.IsEnabled = isCourseMode && _isBlockEditorEditing;
        UpdateBlockEditorAdvancedVisibility();
    }

    private double GetMaximumManualToolWidth(double availableWidth) =>
        Math.Min(MaxManualToolWidth, Math.Max(MinManualToolWidth, availableWidth - 400));

    private void ManualToolResizeGrip_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _isManualToolPanelResizing = true;
        _manualToolResizeStartX = e.GetCurrentPoint(ManualEditRoot).Position.X;
        _manualToolResizeStartWidth = ManualToolOverlay.ActualWidth;
        ManualToolResizeGrip.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void ManualToolResizeGrip_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isManualToolPanelResizing)
            return;

        var pointerX = e.GetCurrentPoint(ManualEditRoot).Position.X;
        var maximumWidth = GetMaximumManualToolWidth(ManualEditRoot.ActualWidth);
        ManualToolOverlay.Width = Math.Clamp(
            _manualToolResizeStartWidth + _manualToolResizeStartX - pointerX,
            MinManualToolWidth,
            maximumWidth);
        _manualToolWidthWasAdjusted = true;
        UpdateManualBlockPropertiesLayout();
        e.Handled = true;
    }

    private void ManualToolResizeGrip_PointerReleased(object sender, PointerRoutedEventArgs e) =>
        EndManualToolPanelResize(e);

    private void ManualToolResizeGrip_PointerCanceled(object sender, PointerRoutedEventArgs e) =>
        EndManualToolPanelResize(e);

    private void EndManualToolPanelResize(PointerRoutedEventArgs e)
    {
        if (!_isManualToolPanelResizing)
            return;
        _isManualToolPanelResizing = false;
        ManualToolResizeGrip.ReleasePointerCapture(e.Pointer);
        e.Handled = true;
    }

    private void UpdateBlockEditorAdvancedVisibility()
    {
        var isCourseMode = _context.Manual.NewBlockKind == ManualEditViewModel.ManualBlockKind.Course;
        BlockEditorAdvancedFields.Visibility = isCourseMode && _isBlockEditorAdvancedVisible
            ? Visibility.Visible
            : Visibility.Collapsed;
        ToggleBlockEditorAdvancedButton.Visibility = isCourseMode ? Visibility.Visible : Visibility.Collapsed;
        ToggleBlockEditorAdvancedButton.Content = "고급 기능";
        ToggleBlockEditorAdvancedButton.Background = _isBlockEditorAdvancedVisible
            ? ThemeBrushes.Get(this, "AccentLimeSoftBrush")
            : new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
        UpdateManualBlockPropertiesLayout();
    }

    private void BeginBlockEditorEdit(bool isNewBlock)
    {
        if (isNewBlock)
            ExecuteCommand(_context.Manual.ResetManualBlockEditorCommand);

        _isBlockEditorEditing = true;
        _blockEditorBaseline = isNewBlock
            ? null
            : CaptureBlockEditorValues(_context.Manual);
        _isBlockEditorAdvancedVisible = false;
        UpdateBlockEditorAdvancedVisibility();
        BlockInspectorExpander.IsExpanded = true;
        QueueUpdatePage();
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_context.Manual.InspectorAssignment == null)
                NewBlockCourseNameTextBox.Focus(FocusState.Programmatic);
            else
                NewBlockProfessorNameComboBox.Focus(FocusState.Programmatic);
        });
    }

    private void CancelBlockEditorEdit()
    {
        _context.Manual.ReloadBlockEditorFromInspectorSelection();
        _isBlockEditorEditing = false;
        _blockEditorBaseline = null;
        _isBlockEditorAdvancedVisible = false;
        UpdateBlockEditorAdvancedVisibility();
        QueueUpdatePage();
    }

    private async Task SaveBlockEditorChangesAsync()
    {
        var manual = _context.Manual;
        if (manual.InspectorAssignment == null || !CanSaveBlockEditorChanges(manual))
            return;

        var closeButton = CreateDialogCloseButton();
        var blockOnlyButton = new Button
        {
            Content = "해당 블럭만 변경",
            Style = (Style)Application.Current.Resources["AccentButtonStyle"],
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var wholeCourseButton = new Button
        {
            Content = "교과목 전체 변경",
            Style = (Style)Application.Current.Resources["OutlineButtonStyle"],
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        ToolTipService.SetToolTip(closeButton, "닫기");
        var selectedScope = ContentDialogResult.None;

        var content = CreateChangeRangeDialogContent(closeButton, blockOnlyButton, wholeCourseButton);
        if (XamlRoot is not null)
            content.Width = Math.Min(720, Math.Max(0, XamlRoot.Size.Width - 112));

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Content = content,
        };
        dialog.Resources["ContentDialogMinWidth"] = 0d;
        dialog.Resources["ContentDialogMaxWidth"] = 816d;
        closeButton.Click += (_, _) => dialog.Hide();
        blockOnlyButton.Click += (_, _) =>
        {
            selectedScope = ContentDialogResult.Primary;
            dialog.Hide();
        };
        wholeCourseButton.Click += (_, _) =>
        {
            selectedScope = ContentDialogResult.Secondary;
            dialog.Hide();
        };
        await dialog.ShowAsync();
        if (selectedScope == ContentDialogResult.None)
            return;

        if (selectedScope == ContentDialogResult.Primary)
            ExecuteStorageCommand(manual.ApplyBlockEditorToSelectionCommand);
        else
            manual.ApplyBlockEditorToWholeCourse();

        _isBlockEditorEditing = false;
        _blockEditorBaseline = null;
        _isBlockEditorAdvancedVisible = false;
        UpdateBlockEditorAdvancedVisibility();
        QueueUpdatePage();
    }

    private async Task ConfirmDeleteSelectedCourseAsync()
    {
        var manual = _context.Manual;
        var assignment = manual.InspectorAssignment;
        if (assignment == null)
            return;

        var deletesCourse = !assignment.IsSchoolFixed;
        var closeButton = CreateDialogCloseButton();
        ToolTipService.SetToolTip(closeButton, "닫기");
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = CreateDialogTitle(
                deletesCourse ? "교과목 전체 삭제" : "고정 블럭 삭제",
                closeButton),
            Content = deletesCourse
                ? $"'{assignment.CourseName}' 교과목과 시간표 및 보관함의 모든 블럭을 삭제할까요?"
                : "선택한 고정 블럭을 삭제할까요?",
            PrimaryButtonText = deletesCourse ? "교과목 삭제" : "블럭 삭제",
            SecondaryButtonText = "취소",
            DefaultButton = ContentDialogButton.Secondary,
        };
        closeButton.Click += (_, _) => dialog.Hide();

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary)
        {
            manual.DeleteEntireSelectedCourse = false;
            return;
        }

        manual.DeleteEntireSelectedCourse = deletesCourse;
        ExecuteStorageCommand(manual.DeleteSelectedBlockCommand, focusEditor: true);
        manual.DeleteEntireSelectedCourse = false;
    }

    private Button CreateDialogCloseButton() => new()
    {
        Style = (Style)Application.Current.Resources["IconButtonStyle"],
        Content = new TextBlock
        {
            Text = "×",
            FontSize = UiScale.Font(24),
            Foreground = ThemeBrushes.Get(this, "InkBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        },
        Width = 28,
        Height = 28,
        MinWidth = 28,
        MinHeight = 28,
        Padding = new Thickness(0),
        BorderThickness = new Thickness(0),
        BorderBrush = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
        Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Top,
    };

    private Grid CreateChangeRangeDialogContent(Button closeButton, Button blockOnlyButton, Button wholeCourseButton)
    {
        var content = new Grid
        {
            MaxWidth = 720,
            MinWidth = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            RowSpacing = 12,
        };
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(new TextBlock
        {
            Text = "변경 범위 선택",
            Style = (Style)Application.Current.Resources["SectionTitleTextStyle"],
            VerticalAlignment = VerticalAlignment.Center,
        });
        closeButton.Width = 36;
        closeButton.Height = 36;
        closeButton.MinWidth = 36;
        closeButton.MinHeight = 36;
        closeButton.HorizontalAlignment = HorizontalAlignment.Right;
        closeButton.VerticalAlignment = VerticalAlignment.Top;
        AutomationProperties.SetName(closeButton, "닫기");
        Grid.SetColumn(closeButton, 1);
        header.Children.Add(closeButton);
        content.Children.Add(header);

        var description = new TextBlock
        {
            Text = "선택한 블럭만 바꾸거나, 같은 교과목의 모든 블럭에 적용할 수 있습니다.",
            Style = (Style)Application.Current.Resources["BodyTextStyle"],
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 12),
        };
        Grid.SetRow(description, 1);
        content.Children.Add(description);

        var actions = new Grid
        {
            ColumnSpacing = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        blockOnlyButton.VerticalAlignment = VerticalAlignment.Stretch;
        wholeCourseButton.VerticalAlignment = VerticalAlignment.Stretch;
        actions.Children.Add(blockOnlyButton);
        Grid.SetColumn(wholeCourseButton, 1);
        actions.Children.Add(wholeCourseButton);
        Grid.SetRow(actions, 2);
        content.Children.Add(actions);
        return content;
    }

    private static Grid CreateDialogTitle(string title, Button closeButton)
    {
        var dialogTitle = new Grid
        {
            Width = 720,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        dialogTitle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dialogTitle.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        dialogTitle.Children.Add(new TextBlock
        {
            Text = title,
            Style = (Style)Application.Current.Resources["SectionTitleTextStyle"],
            VerticalAlignment = VerticalAlignment.Center,
        });
        Grid.SetColumn(closeButton, 1);
        dialogTitle.Children.Add(closeButton);
        return dialogTitle;
    }

    private void RebuildStagedBlockCards()
    {
        if (_isStagedBlockDragActive)
            return;

        try
        {
            var manual = _context.Manual;
            if (manual.StagedBlocks.Count > 0 && !ManualEditPreviewGrid.HasMeasuredStagedCardLayout)
                return;

            var signature = string.Join("|", manual.StagedBlocks.Select(item =>
                $"{item.Id}:{item.Title}:{item.Subtitle}:{item.Detail}:{item.Grade}:{item.RowSpan}:{item.Assignment.CourseId}:{item.Assignment.ProfessorId}:{string.Join(",", item.Assignment.Rooms)}:{string.Join(",", item.Assignments.Select(row => $"{row.Day}-{row.Period}-{row.RoomId}"))}"))
                + $";selected:{manual.SelectedStagedBlock?.Id}";
            if (string.Equals(_stagedCardsSignature, signature, StringComparison.Ordinal)
                && StagedBlocksHost.Children.Count > 0)
            {
                ResizeStagedBlockCards();
                return;
            }

            StagedBlocksHost.Children.Clear();
            _stagedCardsSignature = signature;
            if (manual.StagedBlocks.Count == 0)
            {
                AddInlineStatusText(StagedBlocksHost, "보관된 블럭이 없습니다.");
                return;
            }

            foreach (var item in manual.StagedBlocks.ToList())
            {
                var card = ManualEditPreviewGrid.CreateStagedAssignmentCard(item.Assignment, item.RowSpan, item.Grade);
                card.Tag = item;
                card.Height = Math.Max(36.0, ManualEditPreviewGrid.GetStagedCardHeight(item.RowSpan));
                card.Width = ManualEditPreviewGrid.GetStagedCardWidth();
                card.Margin = new Thickness(0, 0, 6, 6);
                card.HorizontalAlignment = HorizontalAlignment.Left;
                card.CanDrag = true;
                var isSelected = string.Equals(manual.SelectedStagedBlock?.Id, item.Id, StringComparison.Ordinal);
                card.BorderBrush = isSelected
                    ? ThemeBrushes.Get(this, "AccentLimeBrush")
                    : new SolidColorBrush(Color.FromArgb(0, 255, 255, 255));
                card.BorderThickness = isSelected
                    ? new Thickness(2)
                    : new Thickness(0);
                card.PointerPressed += StagedCard_PointerPressed;
                card.DragStarting += StagedCard_DragStarting;
                card.DropCompleted += StagedCard_DropCompleted;
                card.Tapped += StagedCard_Tapped;
                StagedBlocksHost.Children.Add(card);
            }
        }
        catch (Exception ex)
        {
            _stagedCardsSignature = "";
            StagedBlocksHost.Children.Clear();
            AddInlineStatusText(StagedBlocksHost, "보관함 블럭을 표시하지 못했습니다.");
            App.ReportUnhandledException(ex, "수동편집 보관함 표시 오류");
        }
    }

    private void ResizeStagedBlockCards()
    {
        foreach (var card in StagedBlocksHost.Children.OfType<Border>())
        {
            if (card.Tag is not ManualEditViewModel.StagedBlockItem item)
                continue;

            card.Height = Math.Max(36.0, ManualEditPreviewGrid.GetStagedCardHeight(item.RowSpan));
            card.Width = ManualEditPreviewGrid.GetStagedCardWidth();
        }
    }

    private void RebuildConflictGroups()
    {
        _isRebuildingConflictGroups = true;
        try
        {
            ManualConflictGroupsHost.Children.Clear();
            var groups = _context.Manual.ConflictGroups.ToList();
            var stagedBlocks = _context.Manual.StagedBlocks.ToList();
            _expandedConflictGroupKeys.IntersectWith(groups.Select(ConflictGroupKey));
            UpdateValidationTitleCount();
            foreach (var stagedBlock in stagedBlocks)
                ManualConflictGroupsHost.Children.Add(CreateStagedBlockViolation(stagedBlock.Title));
            if (groups.Count == 0)
            {
                return;
            }

            foreach (var group in groups)
                ManualConflictGroupsHost.Children.Add(CreateConflictGroupExpander(group));
        }
        catch (Exception ex)
        {
            ManualConflictGroupsHost.Children.Clear();
            UpdateValidationTitleCount();
            AddInlineStatusText(ManualConflictGroupsHost, "검증 상태를 표시하지 못했습니다.");
            App.ReportUnhandledException(ex, "수동편집 검증 상태 표시 오류");
        }
        finally
        {
            _isRebuildingConflictGroups = false;
        }
    }

    private UIElement CreateStagedBlockViolation(string title) => new Border
    {
        Background = ThemeBrushes.Get(this, "ErrorSurfaceBrush"),
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(12, 8, 12, 8),
        Margin = new Thickness(0, 0, 0, 6),
        Child = new TextBlock
        {
            Text = $"보관함 블록 배치 · {title}\n임시 저장할 수 있으며, 최종 확정 전에 다시 배치해야 합니다.",
            Foreground = ThemeBrushes.Get(this, "ErrorBrush"),
            TextWrapping = TextWrapping.Wrap,
        },
    };

    private void AddInlineStatusText(Panel host, string text)
    {
        host.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = UiScale.Font(12),
            Foreground = ThemeBrushes.Get(this, "InkMutedBrush"),
            TextWrapping = TextWrapping.Wrap,
        });
    }

    private void UpdateValidationStatusButton()
    {
        var manual = _context.Manual;
        var violationCount = ViolationCount;
        var hasViolations = violationCount > 0;
        OpenValidationStatusIcon.Glyph = hasViolations ? "\uE814" : "\uE73E";
        OpenValidationCountText.Text = violationCount > 999
            ? "999+"
            : violationCount.ToString(CultureInfo.CurrentCulture);
        OpenValidationCountBadge.Visibility = hasViolations ? Visibility.Visible : Visibility.Collapsed;
        ToolTipService.SetToolTip(
            OpenValidationStatusButton,
            hasViolations
                ? $"위반사항 {violationCount}건이 있습니다. 클릭하여 확인하세요."
                : "위반사항이 없습니다.");
    }

    private void UpdateViolationStatusText()
    {
        var statusMessage = _context.Manual.StatusMessage;
        if (!string.IsNullOrWhiteSpace(statusMessage))
        {
            ManualStatusText.Text = statusMessage;
            return;
        }

        var violationCount = ViolationCount;
        ManualStatusText.Text = violationCount == 0
            ? "위반사항이 없습니다."
            : $"위반사항 {violationCount}건을 확인하세요.";
    }

    private void UpdateValidationTitleCount() =>
        ManualToolOverlayCount.Text = $"{ViolationCount}건";

    private int ViolationCount => _context.Manual.ConflictGroups.Count + _context.Manual.StagedBlocks.Count;

    private UIElement CreateConflictGroupExpander(ConflictDisplayItem group)
    {
        var groupKey = ConflictGroupKey(group);
        var header = new TextBlock
        {
            Text = group.DisplayTitle,
            FontFamily = (FontFamily)Application.Current.Resources["AppFontRegular"],
            FontSize = UiScale.Font(14),
            FontWeight = FontWeights.Normal,
            Foreground = ThemeBrushes.Get(this, "InkBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 2),
        };

        var body = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var line in group.Lines)
            body.Children.Add(CreateConflictLine(line));

        body.Tapped += (_, _) => ExecuteCommand(_context.Manual.FocusConflictCommand, group);
        var expander = new Expander
        {
            Header = header,
            Content = body,
            IsExpanded = _expandedConflictGroupKeys.Contains(groupKey),
            Margin = new Thickness(0, 0, 0, 6),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
            BorderBrush = ThemeBrushes.Get(this, "BorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
        };
        expander.RegisterPropertyChangedCallback(Expander.IsExpandedProperty, (sender, _) =>
        {
            if (_isRebuildingConflictGroups || sender is not Expander changedExpander)
                return;
            if (changedExpander.IsExpanded)
            {
                foreach (var otherExpander in ManualConflictGroupsHost.Children
                             .OfType<Expander>()
                             .Where(expander => !ReferenceEquals(expander, changedExpander) && expander.IsExpanded)
                             .ToList())
                    otherExpander.IsExpanded = false;
                _expandedConflictGroupKeys.Clear();
                _expandedConflictGroupKeys.Add(groupKey);
                ExecuteCommand(_context.Manual.FocusConflictCommand, group);
            }
            else
            {
                _expandedConflictGroupKeys.Remove(groupKey);
                _context.Manual.ClearConflictSelection(group);
            }
        });
        return expander;
    }

    private static string ConflictGroupKey(ConflictDisplayItem group) => string.Join(
        "|",
        group.Type,
        group.Day,
        group.Period,
        group.DisplayTitle,
        group.SelectedAssignment?.CourseId,
        group.SelectedAssignment?.AssignmentId,
        string.Join(",", group.RelatedAssignments
            .OrderBy(assignment => assignment.CourseId, StringComparer.Ordinal)
            .ThenBy(assignment => assignment.AssignmentId, StringComparer.Ordinal)
            .Select(assignment => $"{assignment.CourseId}:{assignment.AssignmentId}")));

    private UIElement CreateConflictLine(ConflictDisplayLine line)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var inkBrush = ThemeBrushes.Get(this, "InkBrush");
        var valueBrush = line.IsCourse && line.Grade is int grade
            ? AcademicLevelBrush(grade)
            : inkBrush;

        row.Children.Add(new TextBlock
        {
            Text = line.Label,
            FontFamily = (FontFamily)Application.Current.Resources["AppFontRegular"],
            FontSize = UiScale.Font(12),
            FontWeight = FontWeights.Normal,
            Foreground = inkBrush,
            Margin = new Thickness(0, 1, 6, 0),
            VerticalAlignment = VerticalAlignment.Top,
        });

        var value = new TextBlock
        {
            Text = line.Text,
            FontFamily = (FontFamily)Application.Current.Resources["AppFontRegular"],
            FontSize = UiScale.Font(12),
            FontWeight = FontWeights.Normal,
            Foreground = valueBrush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 1, 0, 0),
        };
        Grid.SetColumn(value, 1);
        row.Children.Add(value);
        return row;
    }

    private Brush AcademicLevelBrush(int grade)
    {
        var colorHex = AcademicLevels.NormalizeColor(_context.Manual.AcademicLevelColorHex(grade));
        var configured = Color.FromArgb(
            255,
            byte.Parse(colorHex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(colorHex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(colorHex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        var textColor = ActualTheme == ElementTheme.Dark
            ? Color.FromArgb(255, ClampColor(configured.R * 0.72), ClampColor(configured.G * 0.72), ClampColor(configured.B * 0.72))
            : BlendColor(Color.FromArgb(255, 28, 32, 26), configured, 0.45);
        return new SolidColorBrush(textColor);
    }

    private static byte ClampColor(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);

    private static Color BlendColor(Color source, Color target, double ratio) => Color.FromArgb(
        source.A,
        ClampColor(source.R + (target.R - source.R) * ratio),
        ClampColor(source.G + (target.G - source.G) * ratio),
        ClampColor(source.B + (target.B - source.B) * ratio));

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
            ManualEditPreviewGrid.MinimumTimetableColumns = 0;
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
        RebuildStagedBlockCards();
        DispatcherQueue.TryEnqueue(RebuildStagedBlockCards);
    }

    private void UpdateViewButtons()
    {
        ManualUnifiedViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Unified);
        ManualGradeViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Grade);
        ManualProfessorViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Professor);
        ManualRoomViewButton.Style = ViewStyle(_viewMode == ManualViewMode.Room);
        ManualScopeComboBox.Visibility = _viewMode == ManualViewMode.Unified
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void OpenBlockEditor(bool focusEditor)
    {
        if (ManualToolOverlay.Visibility == Visibility.Visible
            && BlockEditorOverlayContent.Visibility == Visibility.Visible)
        {
            HideManualToolOverlay();
            return;
        }

        ShowManualToolOverlay(ManualToolOverlayKind.BlockEditor, focusEditor);
        if (_context.Manual.InspectorAssignment != null)
            BlockStorageExpander.IsExpanded = true;
    }

    private void ShowManualToolOverlay(ManualToolOverlayKind kind, bool focusEditor = false)
    {
        var wasHidden = ManualToolOverlay.Visibility != Visibility.Visible;
        if (wasHidden && !_manualToolWidthWasAdjusted)
            ManualToolOverlay.Width = MinManualToolWidth;
        ManualToolOverlay.Visibility = Visibility.Visible;
        ManualToolResizeGrip.Visibility = Visibility.Visible;
        BlockStorageContent.AllowDrop = kind == ManualToolOverlayKind.BlockEditor;
        BlockEditorOverlayContent.Visibility = kind == ManualToolOverlayKind.BlockEditor
            ? Visibility.Visible
            : Visibility.Collapsed;
        ValidationOverlayContent.Visibility = kind == ManualToolOverlayKind.Validation
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (kind == ManualToolOverlayKind.Validation)
        {
            UpdateViolationStatusText();
            UpdateValidationTitleCount();
        }
        ManualToolOverlayCount.Visibility = kind == ManualToolOverlayKind.Validation
            ? Visibility.Visible
            : Visibility.Collapsed;
        ManualToolOverlayTitle.Text = kind == ManualToolOverlayKind.BlockEditor
            ? "블럭 편집기"
            : "위반사항";

        if (wasHidden)
        {
            AnimateManualToolOverlay(show: true);
        }

        if (kind != ManualToolOverlayKind.BlockEditor || !focusEditor)
            return;

        DispatcherQueue.TryEnqueue(() =>
        {
            if (_context.Manual.InspectorAssignment == null)
            {
                NewBlockCourseNameTextBox.Focus(FocusState.Programmatic);
                NewBlockCourseNameTextBox.SelectAll();
            }
            else
            {
                NewBlockProfessorNameComboBox.Focus(FocusState.Programmatic);
            }
        });
    }

    private void HideManualToolOverlay()
    {
        AnimateManualToolOverlay(show: false);
    }

    private void AnimateManualToolOverlay(bool show)
    {
        _manualToolOverlayStoryboard?.Stop();
        var closedOffset = Math.Max(ManualToolOverlay.Width, ManualToolOverlay.ActualWidth);
        if (show)
            ManualToolOverlayTransform.X = closedOffset;

        var animation = new DoubleAnimation
        {
            From = show ? closedOffset : 0,
            To = show ? 0 : closedOffset,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new CubicEase
            {
                EasingMode = show ? EasingMode.EaseOut : EasingMode.EaseIn,
            },
        };
        Storyboard.SetTarget(animation, ManualToolOverlayTransform);
        Storyboard.SetTargetProperty(animation, "X");
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        if (!show)
            storyboard.Completed += (_, _) =>
            {
                ManualToolOverlay.Visibility = Visibility.Collapsed;
                ManualToolResizeGrip.Visibility = Visibility.Collapsed;
            };
        _manualToolOverlayStoryboard = storyboard;
        storyboard.Begin();
    }

    private void ExecuteStorageCommand(
        System.Windows.Input.ICommand command,
        bool focusEditor = false)
    {
        try
        {
            if (command.CanExecute(null))
                command.Execute(null);
            if (focusEditor)
                OpenBlockEditor(focusEditor: true);
            QueueUpdatePage();
        }
        catch (Exception ex)
        {
            if (focusEditor)
                OpenBlockEditor(focusEditor: true);
            ManualBlockStatusText.Text = "블럭 편집 작업을 실행하지 못했습니다.";
            App.ReportUnhandledException(ex, "블럭 편집 작업 오류");
        }
    }

    private void AddManualBlockToStaging()
    {
        var manual = _context.Manual;
        if (!HasRequiredManualBlockFields(manual))
        {
            manual.ManualBlockStatusMessage = "고급 기능을 제외한 필수 항목을 모두 입력하세요.";
            QueueUpdatePage();
            return;
        }

        var stagedCount = manual.StagedBlockCount;
        var knownProfessorNames = manual.ProfessorOptions
            .Select(option => option.DisplayName)
            .ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var courseName = manual.NewBlockCourseName.Trim();
        var requestedProfessorNames = new[]
            {
                manual.NewBlockProfessorName,
                manual.NewBlockCoteachProfessorNames,
            }
            .SelectMany(value => value.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            .Select(value => value.Trim())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        ExecuteStorageCommand(manual.AddManualBlockToStagingCommand);
        if (manual.StagedBlockCount <= stagedCount)
            return;

        RecordManualEditActivity(
            string.IsNullOrWhiteSpace(courseName)
                ? "블럭 편집기에서 새 블럭을 보관했습니다."
                : $"블럭 편집기에서 '{courseName}' 블럭을 보관했습니다.");
        foreach (var professorName in requestedProfessorNames.Where(name => !knownProfessorNames.Contains(name)))
        {
            RecordManualEditActivity($"블럭 편집기에서 '{professorName}' 교수를 추가했습니다.");
        }
    }

    private bool HasRequiredManualBlockFields(ManualEditViewModel manual)
    {
        if (ManualBlockKindComboBox.SelectedItem is not ManualEditViewModel.ManualBlockKindOption)
            return false;
        if (NewBlockGradeComboBox.Visibility == Visibility.Visible
            && NewBlockGradeComboBox.SelectedItem is not int)
        {
            return false;
        }
        if (NewBlockRowSpanComboBox.Visibility == Visibility.Visible
            && NewBlockRowSpanComboBox.SelectedItem is not int)
        {
            return false;
        }
        if (NewBlockCourseNameTextBox.Visibility == Visibility.Visible
            && string.IsNullOrWhiteSpace(NewBlockCourseNameTextBox.Text))
        {
            return false;
        }
        if (NewBlockProfessorNameComboBox.Visibility == Visibility.Visible
            && string.IsNullOrWhiteSpace(NewBlockProfessorNameComboBox.Text))
        {
            return false;
        }
        if (NewBlockRoomNameComboBox.Visibility == Visibility.Visible
            && string.IsNullOrWhiteSpace(NewBlockRoomNameComboBox.Text))
        {
            return false;
        }
        if (NewBlockStructureComboBox.Visibility == Visibility.Visible
            && NewBlockStructureComboBox.SelectedItem is not string)
        {
            return false;
        }
        if (NewBlockSectionCountComboBox.Visibility == Visibility.Visible
            && NewBlockSectionCountComboBox.SelectedItem is not int)
        {
            return false;
        }

        return manual.AddManualBlockToStagingCommand.CanExecute(null);
    }

    private bool CanSaveBlockEditorChanges(ManualEditViewModel manual) =>
        _blockEditorBaseline is not null
        && HasRequiredBlockEditorNames(manual)
        && HasRequiredManualBlockFields(manual)
        && !Equals(_blockEditorBaseline, CaptureBlockEditorValues(manual));

    private static bool HasRequiredBlockEditorNames(ManualEditViewModel manual) =>
        !string.IsNullOrWhiteSpace(manual.NewBlockCourseName)
        && !string.IsNullOrWhiteSpace(manual.NewBlockProfessorName)
        && !string.IsNullOrWhiteSpace(manual.NewBlockRoomName);

    private static BlockEditorValues CaptureBlockEditorValues(ManualEditViewModel manual) => new(
        manual.NewBlockKind,
        NormalizeBlockEditorValue(manual.NewBlockCourseName),
        NormalizeBlockEditorValue(manual.NewBlockProfessorName),
        NormalizeBlockEditorValue(manual.NewBlockCoteachProfessorNames),
        NormalizeBlockEditorValue(manual.NewBlockRoomName),
        NormalizeBlockEditorValue(manual.NewBlockSharedRoomNames),
        manual.NewBlockGrade,
        manual.NewBlockRowSpan,
        NormalizeBlockEditorValue(manual.NewBlockStructureText),
        manual.NewBlockSectionCount);

    private static string NormalizeBlockEditorValue(string value) => value.Trim();

    private void RecordManualEditActivity(string description) =>
        _context.RecordActivityForSelectedTimetable("수동 편집", description, AppRoute.ManualEdit);

    private static string FormatTimetableSlot(int day, int period) =>
        $"{day + 1}일차 {period}교시";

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
        var key = active ? "SegmentedButtonSelectedStyle" : "SegmentedButtonStyle";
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
        var now = DateTimeOffset.UtcNow;
        if (args.Assignment != null
            && _lastTappedAssignment is { Assignment: not null } previous
            && now - _lastAssignmentTapAt <= TimeSpan.FromMilliseconds(500)
            && args.Day == previous.Day
            && args.Period == previous.Period
            && args.Grade == previous.Grade
            && args.SubColumnIdx == previous.SubColumnIdx
            && args.Assignment.CourseId == previous.Assignment.CourseId
            && args.Assignment.AssignmentId == previous.Assignment.AssignmentId)
        {
            _lastTappedAssignment = null;
            if (_context.Manual.SelectedAssignment is not { } selected
                || selected.CourseId != args.Assignment.CourseId
                || selected.AssignmentId != args.Assignment.AssignmentId)
                RunManualEditAction(
                    () => _context.Manual.HandleCellClick(args.Day, args.Period, args.Grade, args.SubColumnIdx, args.Assignment),
                    "블록 선택 중 오류가 발생했습니다.");
            ShowManualToolOverlay(ManualToolOverlayKind.BlockEditor);
            return;
        }

        _lastTappedAssignment = args.Assignment == null ? null : args;
        _lastAssignmentTapAt = now;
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
            "교차 과목 처리 중 오류가 발생했습니다.");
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
        var manual = _context.Manual;
        if (manual.SelectedStagedBlock is { } staged)
        {
            var placed = false;
            RunManualEditAction(
                () => placed = manual.HandleStagedBlockDrop(
                    args.Target.Day,
                    args.Target.Period,
                    args.Target.Grade,
                    args.Target.SubColumnIdx),
                "블럭 배치 중 오류가 발생했습니다.");
            if (placed)
            {
                RecordManualEditActivity(
                    $"'{staged.Title}' 블럭을 {FormatTimetableSlot(args.Target.Day, args.Target.Period)}에 배치했습니다.");
            }
            return;
        }

        if (args.Source.Day == args.Target.Day
            && args.Source.Period == args.Target.Period
            && args.Source.Grade == args.Target.Grade
            && args.Source.SubColumnIdx == args.Target.SubColumnIdx)
        {
            manual.DismissSelection();
            return;
        }

        var moved = false;
        RunManualEditAction(
            () => moved = manual.HandleDropMove(
                args.Source.Day,
                args.Source.Period,
                args.Source.Grade,
                args.Source.SubColumnIdx,
                args.Source.Assignment,
                args.Target.Day,
                args.Target.Period,
                args.Target.Grade,
                args.Target.SubColumnIdx),
            "수업 이동 중 오류가 발생했습니다.");
        if (moved && args.Source.Assignment is { } assignment)
        {
            RecordManualEditActivity(
                $"'{assignment.TitleLabel}' 수업을 {FormatTimetableSlot(args.Source.Day, args.Source.Period)}에서 " +
                $"{FormatTimetableSlot(args.Target.Day, args.Target.Period)}로 옮겼습니다.");
        }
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
            "교차 과목 드롭 중 오류가 발생했습니다.");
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
            _isStagedBlockDragActive = true;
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
            _isStagedBlockDragActive = false;
            ReportManualEditFailure(ex, "보관함 블럭 드래그를 시작하지 못했습니다.");
        }
    }

    private void StagedCard_DropCompleted(UIElement sender, DropCompletedEventArgs args)
    {
        try
        {
            sender.Opacity = 1.0;
            ManualEditPreviewGrid.EndExternalDrag();
            _isStagedBlockDragActive = false;
            DispatcherQueue.TryEnqueue(() => _suppressNextStagedTap = false);
            QueueUpdatePage();
        }
        catch (Exception ex)
        {
            _isStagedBlockDragActive = false;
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

    private void BlockStorageExpander_DragOver(object sender, DragEventArgs e)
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

    private void BlockStorageExpander_Drop(object sender, DragEventArgs e)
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
                ExecuteStorageCommand(_context.Manual.StageSelectedBlockCommand, focusEditor: true);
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

    private void NewBlockProfessorNameComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingControls && NewBlockProfessorNameComboBox.SelectedItem is ManualEditViewModel.ProfessorOption option)
            _context.Manual.NewBlockProfessorName = option.DisplayName;
    }

    private void NewBlockProfessorNameComboBox_TextSubmitted(ComboBox sender, ComboBoxTextSubmittedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.NewBlockProfessorName = e.Text;
    }

    private void NewBlockProfessorNameComboBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.NewBlockProfessorName = NewBlockProfessorNameComboBox.Text;
    }

    private void NewBlockRoomNameComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingControls && NewBlockRoomNameComboBox.SelectedItem is ManualEditViewModel.RoomOption option)
            _context.Manual.NewBlockRoomName = option.DisplayName;
    }

    private void NewBlockRoomNameComboBox_TextSubmitted(ComboBox sender, ComboBoxTextSubmittedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.NewBlockRoomName = e.Text;
    }

    private void NewBlockRoomNameComboBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!_isUpdatingControls)
            _context.Manual.NewBlockRoomName = NewBlockRoomNameComboBox.Text;
    }

    private void AddManualBlockListItem(
        ComboBox input,
        string existingValues,
        Action<string> updateValues,
        StackPanel listHost)
    {
        var value = input.SelectedItem switch
        {
            ManualEditViewModel.ProfessorOption professor => professor.DisplayName,
            ManualEditViewModel.RoomOption room => room.DisplayName,
            _ => "",
        };
        if (string.IsNullOrWhiteSpace(value))
            return;

        var isCoteacher = ReferenceEquals(input, NewBlockCoteachProfessorAddComboBox);
        var primaryName = isCoteacher
            ? _context.Manual.NewBlockProfessorName
            : _context.Manual.NewBlockRoomName;
        if (string.Equals(value, primaryName.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            _context.Manual.ManualBlockStatusMessage = isCoteacher
                ? "담당 교수는 팀티칭 교수로 중복 추가할 수 없습니다."
                : "기본 강의실은 공동 강의실로 중복 추가할 수 없습니다.";
            return;
        }

        var values = ParseManualBlockItemList(existingValues).ToList();
        if (values.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            _context.Manual.ManualBlockStatusMessage = "이미 추가된 항목입니다.";
            return;
        }

        values.Add(value);
        updateValues(string.Join(", ", values));
        _context.Manual.ManualBlockStatusMessage = isCoteacher
            ? "팀티칭 교수를 입력 목록에 추가했습니다."
            : "공동 강의실을 입력 목록에 추가했습니다.";
        input.SelectedItem = null;
        input.Text = "";
        UpdateManualBlockItemList(listHost, string.Join(", ", values), item =>
            RemoveManualBlockListItem(item, string.Join(", ", values), updateValues, listHost));
    }

    private void RemoveManualBlockListItem(
        string itemToRemove,
        string existingValues,
        Action<string> updateValues,
        StackPanel listHost)
    {
        var values = ParseManualBlockItemList(existingValues)
            .Where(value => !string.Equals(value, itemToRemove, StringComparison.OrdinalIgnoreCase))
            .ToList();
        updateValues(string.Join(", ", values));
        UpdateManualBlockItemList(listHost, string.Join(", ", values), item =>
            RemoveManualBlockListItem(item, string.Join(", ", values), updateValues, listHost));
    }

    private static IReadOnlyList<string> ParseManualBlockItemList(string value) =>
        value.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(item => item.Trim())
            .Where(item => item.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static IReadOnlyList<T> FilterManualBlockAddOptions<T>(
        IEnumerable<T> options,
        string primaryValue,
        string addedValues,
        Func<T, string> displayName)
    {
        var unavailableNames = ParseManualBlockItemList(addedValues)
            .Append(primaryValue.Trim())
            .Where(value => value.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return options
            .Where(option => !unavailableNames.Contains(displayName(option).Trim()))
            .ToList();
    }

    private void UpdateManualBlockItemList(
        StackPanel host,
        string values,
        Action<string> remove)
    {
        host.Children.Clear();
        foreach (var item in ParseManualBlockItemList(values))
        {
            var row = new Grid { ColumnSpacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock
            {
                Text = item,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            var removeButton = new Button
            {
                Content = "−",
                MinWidth = 32,
                Style = (Style)Resources["ManualCompactDangerButtonStyle"],
            };
            AutomationProperties.SetName(removeButton, $"{item} 삭제");
            removeButton.Click += (_, _) => remove(item);
            Grid.SetColumn(removeButton, 1);
            row.Children.Add(removeButton);
            host.Children.Add(row);
        }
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

    private void NewBlockStructureComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingControls && NewBlockStructureComboBox.SelectedItem is string structure)
            _context.Manual.NewBlockStructureText = structure;
    }

    private void NewBlockSectionCountComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isUpdatingControls && NewBlockSectionCountComboBox.SelectedItem is int count)
            _context.Manual.NewBlockSectionCount = count;
    }

    private void ShowAdditionalRoomInfoToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_isUpdatingControls)
        {
            _context.Manual.ShowRoomAdditionalInfo = ShowAdditionalRoomInfoToggle.IsOn;
            ManualEditPreviewGrid.ShowAssignmentDetails = ShowAdditionalRoomInfoToggle.IsOn;
        }
    }

    private async void SaveManualTimetableButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_context.Manual.SaveTimetableCommand.CanExecute(null))
        {
            await ShowManualSaveFailureAsync("시간표 이름과 저장할 배정이 필요합니다.");
            return;
        }

        if (!_context.Manual.TrySaveTimetable())
        {
            QueueUpdatePage();
            await ShowManualSaveFailureAsync(_context.Manual.StatusMessage);
            return;
        }
        _context.RefreshWorkspace(force: true);
        _context.InvalidateReadinessIssues();
        _context.EndTimetableCreationWorkflow();
        SuccessToastService.Show("시간표가 저장되었습니다.");
        await Task.Yield();
        NavigationService.Instance.Navigate(AppRoute.SavedTimetable);
    }

    private async void SaveManualTimetableAsButton_Click(object sender, RoutedEventArgs e)
    {
        var nameTextBox = new TextBox
        {
            Text = _context.Manual.SaveName,
            PlaceholderText = "새 시간표 이름",
        };
        nameTextBox.BeforeTextChanging += (_, args) =>
        {
            if (TimetableScheduler.ViewModel.TimetableNameValidator.ContainsEmoji(args.NewText))
                args.Cancel = true;
        };
        var dialog = new ContentDialog
        {
            Title = "다른 이름으로 저장",
            Content = nameTextBox,
            PrimaryButtonText = "저장",
            CloseButtonText = "취소",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return;

        var requestedName = nameTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(requestedName))
        {
            ManualStatusText.Text = "시간표 이름을 입력하세요.";
            return;
        }

        _context.Manual.SaveName = requestedName;
        if (!_context.Manual.SaveCopyCommand.CanExecute(null))
        {
            await ShowManualSaveFailureAsync("시간표 이름과 저장할 배정이 필요합니다.");
            return;
        }

        _savingCopyRequested = true;
        var saved = false;
        try
        {
            saved = _context.Manual.TrySaveCopy();
        }
        finally
        {
            _savingCopyRequested = false;
        }
        if (saved)
        {
            _context.RefreshWorkspace(force: true);
            _context.EndTimetableCreationWorkflow();
            SuccessToastService.Show("시간표가 저장되었습니다.");
            await Task.Yield();
            NavigationService.Instance.Navigate(AppRoute.SavedTimetable);
            return;
        }

        QueueUpdatePage();
        await ShowManualSaveFailureAsync(_context.Manual.StatusMessage);
    }

    private async Task ShowManualSaveFailureAsync(string message)
    {
        await new ContentDialog
        {
            Title = "시간표를 저장하지 못했습니다",
            Content = message,
            CloseButtonText = "확인",
            XamlRoot = XamlRoot,
        }.ShowAsync();
    }


    private void ExportManualExcelButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_context.Manual.SaveTimetableCommand.CanExecute(null))
        {
            ManualStatusText.Text = "시간표 이름을 입력한 뒤 저장하고 내보낼 수 있습니다.";
            return;
        }

        if (!_context.Manual.SaveCurrentForExport())
            return;

        var record = _context.SelectSavedTimetable(_context.Manual.EditingSavedTimetableId);
        if (record is null)
        {
            ManualStatusText.Text = "내보낼 저장 시간표를 찾을 수 없습니다.";
            return;
        }

        NavigationService.Instance.Navigate(AppRoute.Export);
    }

    private static void SetTextIfDifferent(TextBox textBox, string text)
    {
        if (!string.Equals(textBox.Text, text, StringComparison.Ordinal))
            textBox.Text = text;
    }

    private static void SetComboBoxItemsIfChanged<T>(ComboBox comboBox, IReadOnlyList<T> items)
    {
        if (comboBox.Items.Count == items.Count
            && Enumerable.Range(0, items.Count).All(index => Equals(comboBox.Items[index], items[index])))
        {
            return;
        }

        comboBox.ItemsSource = items;
    }

    private static void SetComboBoxTextIfDifferent(ComboBox comboBox, string text)
    {
        if (!string.Equals(comboBox.Text, text, StringComparison.Ordinal))
            comboBox.Text = text;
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
