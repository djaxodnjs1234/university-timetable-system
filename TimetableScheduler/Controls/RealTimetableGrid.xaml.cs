using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using TimetableScheduler.Domain;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel.Grid;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.UI;

namespace TimetableScheduler.Controls;

public sealed partial class RealTimetableGrid : UserControl
{
    private const double MinZoomScale = 0.4;
    private const double MaxZoomScale = 2.0;
    private const double PeriodColumnWidth = 40;
    private const double TimeColumnWidth = 82;
    private const double DayColumnWidth = 80;
    private const double HeaderRowHeight = 24;
    private const double GradeHeaderRowHeight = 4;
    private const double PeriodRowHeight = 80;
    private const double NightSeparatorThickness = 3;
    private const int MaxCardTitleLinesPerBlock = 2;
    private const int MaxCardProfessorLinesPerBlock = 2;
    private const int MaxCardRoomLinesPerBlock = 1;
    private const double CardTitleLineHeight = 13;
    private const double CardMetaLineHeight = 10;

    private static readonly string[] DayNames = { "월", "화", "수", "목", "금" };
    // Palette comes from Styles/Colors.xaml and Styles/Timetable.xaml; ApplyThemeBrushes
    // re-resolves them whenever the theme changes.
    private Brush _headerBrush = new SolidColorBrush();
    private Brush _lineBrush = new SolidColorBrush();
    private Brush _boundaryBrush = new SolidColorBrush();
    private Brush _mutedBrush = new SolidColorBrush();
    private Brush _textBrush = new SolidColorBrush();
    private Brush _emptyBrush = new SolidColorBrush();
    private Brush _selectedBrush = new SolidColorBrush();
    private Brush _movableBrush = new SolidColorBrush();
    private Brush _warningBrush = new SolidColorBrush();
    private Brush _blockedBrush = new SolidColorBrush();
    private Brush _movableOverlayBorderBrush = new SolidColorBrush();
    private Brush _blockedOverlayBorderBrush = new SolidColorBrush();
    private Brush _violationTextBrush = new SolidColorBrush();
    private Brush _courseBlockBorderBrush = new SolidColorBrush();
    private readonly SolidColorBrush _transparentBrush = new(Color.FromArgb(0, 255, 255, 255));

    private TimetableGridViewModel? _model;
    private UnifiedTimetableViewModel? _unifiedModel;
    private double _zoomScale = 1.0;
    private double _fitWidthScale = 1.0;
    private int _minimumTimetableColumns;
    private bool _fitRowsToAvailableHeight;
    private bool _fitToAvailableWidth;
    private bool _showAssignmentDetails = true;
    private Canvas? _conflictConnectorCanvas;
    private IReadOnlyList<ConflictConnector> _conflictConnectorModels = Array.Empty<ConflictConnector>();
    private IReadOnlyDictionary<UnifiedCellKey, Border> _conflictConnectorBlockBorders =
        new Dictionary<UnifiedCellKey, Border>();
    private string _conflictConnectorGeometrySignature = "";
    private bool _conflictConnectorRedrawQueued;
    private bool _renderQueued;
    private bool _renderAfterDrag;
    private bool _scrollOffsetClampQueued;
    private TimetableGridCellTappedEventArgs? _dragSource;
    private int _dragGrabbedPeriodOffset;
    private bool _dragIsExternal;
    private bool _dragOperationErrorReported;
    private bool _dragPreviewStarted;
    private bool _suppressNextTap;
    private Border? _lastHoverEvaluatedBorder;
    private Border? _dragHoverBorder;
    private Border? _dragHoverOverlay;
    private string _dragHoverSignature = "";
    private readonly Dictionary<UnifiedCellKey, (int Row, int Column)> _unifiedCellLocations = new();
    private readonly List<Border> _dragCandidateOverlays = new();

    public event EventHandler<TimetableGridCellTappedEventArgs>? CellTapped;
    public event EventHandler<TimetableGridCellTappedEventArgs>? CrossAddRequested;
    public event EventHandler<TimetableGridCellTappedEventArgs>? SwapRequested;
    public event EventHandler<TimetableGridCellDropEventArgs>? DropMoveRequested;
    public event EventHandler<TimetableGridCellDropEventArgs>? CrossDropRequested;
    public event EventHandler<TimetableGridCellDropEventArgs>? SwapDropRequested;
    public event EventHandler<TimetableGridCellTappedEventArgs>? DragMovePreviewStarted;
    public event EventHandler? DragMovePreviewEnded;
    public event EventHandler<string>? OperationFailed;

    public bool EnableCrossHover { get; set; }
    public bool EnableSwapHover { get; set; }
    public bool EnableDragDropMove { get; set; }
    public Func<TimetableGridCellTappedEventArgs, CrossHoverState>? CrossHoverEvaluator { get; set; }
    public Func<TimetableGridCellTappedEventArgs, SwapHoverState>? SwapHoverEvaluator { get; set; }
    public Func<TimetableGridCellDropEventArgs, CrossHoverState>? CrossDropHoverEvaluator { get; set; }
    public Func<TimetableGridCellDropEventArgs, SwapHoverState>? SwapDropHoverEvaluator { get; set; }
    public Func<TimetableGridCellDropEventArgs, bool>? DropMoveEvaluator { get; set; }

    public RealTimetableGrid()
    {
        InitializeComponent();
        ApplyThemeBrushes();
        ActualThemeChanged += (_, _) =>
        {
            ApplyThemeBrushes();
            QueueRender();
        };
        TimetableScrollViewer.SizeChanged += (_, _) =>
        {
            if (_fitRowsToAvailableHeight || _fitToAvailableWidth)
                QueueRender();
        };
    }

    public double ZoomScale
    {
        get => _zoomScale;
        set
        {
            var clamped = Math.Clamp(value, MinZoomScale, MaxZoomScale);
            if (Math.Abs(_zoomScale - clamped) < 0.001)
                return;

            _zoomScale = clamped;
            Render();
        }
    }

    public int MinimumTimetableColumns
    {
        get => _minimumTimetableColumns;
        set
        {
            var normalized = Math.Max(0, value);
            if (_minimumTimetableColumns == normalized)
                return;

            _minimumTimetableColumns = normalized;
            Render();
        }
    }

    public bool FitRowsToAvailableHeight
    {
        get => _fitRowsToAvailableHeight;
        set
        {
            if (_fitRowsToAvailableHeight == value)
                return;

            _fitRowsToAvailableHeight = value;
            TimetableScrollViewer.VerticalScrollBarVisibility = value
                ? ScrollBarVisibility.Disabled
                : ScrollBarVisibility.Auto;
            TimetableScrollViewer.VerticalScrollMode = value
                ? ScrollMode.Disabled
                : ScrollMode.Enabled;
            Render();
        }
    }

    public bool FitToAvailableWidth
    {
        get => _fitToAvailableWidth;
        set
        {
            if (_fitToAvailableWidth == value)
                return;

            _fitToAvailableWidth = value;
            Render();
        }
    }

    public bool ShowAssignmentDetails
    {
        get => _showAssignmentDetails;
        set
        {
            if (_showAssignmentDetails == value)
                return;

            _showAssignmentDetails = value;
            Render();
        }
    }

    public TimetableGridCellTappedEventArgs? ActiveInternalDragSource =>
        _dragIsExternal ? null : _dragSource;

    public void BeginExternalDrag(TimetableGridCellTappedEventArgs source, int grabbedPeriodOffset)
    {
        ClearAllHoverBadges();
        _dragSource = source;
        _dragGrabbedPeriodOffset = Math.Max(0, grabbedPeriodOffset);
        _dragIsExternal = true;
        _dragOperationErrorReported = false;
    }

    public void EndExternalDrag() => ClearDragState();

    public Border CreateStagedAssignmentCard(CellAssignment item, int rowSpan, int? grade)
        => CreateAssignmentCard(item, rowSpan, grade, compact: true);

    public double GetStagedCardHeight(int rowSpan)
    {
        var periodHeight = TimetableRootGrid.RowDefinitions
            .Skip(2)
            .Select(row => row.ActualHeight)
            .FirstOrDefault(height => height > 0);
        if (periodHeight <= 0)
            periodHeight = ScaleValue(PeriodRowHeight);
        return periodHeight * Math.Max(1, rowSpan);
    }

    public bool HasMeasuredStagedCardLayout =>
        TimetableRootGrid.RowDefinitions.Skip(2).Any(row => row.ActualHeight > 0)
        && TimetableRootGrid.ColumnDefinitions.Skip(2).Any(column => column.ActualWidth > 0);

    public double GetStagedCardWidth()
    {
        var dayColumnWidth = TimetableRootGrid.ColumnDefinitions
            .Skip(2)
            .Select(column => column.ActualWidth)
            .FirstOrDefault(width => width > 0);
        return dayColumnWidth > 0 ? dayColumnWidth : ScaleValue(DayColumnWidth);
    }

    public void SetGrid(TimetableGridViewModel? model, string title = "시간표")
    {
        SetGrid(model?.VisualGrid, title);
    }

    public void SetGrid(UnifiedTimetableViewModel? model, string title = "시간표")
    {
        if (ReferenceEquals(_unifiedModel, model)
            && _model is null
            && string.Equals(TitleText.Text, title, StringComparison.Ordinal))
        {
            return;
        }

        UnsubscribeModels();
        _unifiedModel = model;
        if (_unifiedModel is not null)
            _unifiedModel.Rebuilt += Model_Rebuilt;

        SetTitle(title);
        Render();
    }

    private void SetTitle(string title)
    {
        TitleText.Text = title;
        TitleText.Visibility = string.IsNullOrWhiteSpace(title)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void UnsubscribeModels()
    {
        if (_model is not null)
            _model.Rebuilt -= Model_Rebuilt;
        if (_unifiedModel is not null)
            _unifiedModel.Rebuilt -= Model_Rebuilt;

        _model = null;
        _unifiedModel = null;
    }

    private void Model_Rebuilt(object? sender, EventArgs args)
    {
        if (_dragSource != null)
        {
            _renderAfterDrag = true;
            return;
        }

        QueueRender();
    }

    private void QueueRender()
    {
        if (_renderQueued)
            return;

        _renderQueued = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            _renderQueued = false;
            Render();
        });
    }

    private void Render()
    {
        try
        {
            if (_unifiedModel is not null)
            {
                RenderUnified();
            }
            else
            {
                RenderSimple();
            }

            RenderGradeLegend();

            QueueScrollOffsetClamp();
        }
        catch (Exception ex)
        {
            ShowRenderError("시간표를 표시하지 못했습니다.");
            App.ReportUnhandledException(ex, "시간표 렌더링 오류");
        }
    }

    private void ShowRenderError(string message)
    {
        try
        {
            ResetGrid();
            TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            TimetableRootGrid.Children.Add(new Border
            {
                Padding = new Thickness(16),
                Background = ThemeBrushes.Get(this, "ErrorSurfaceBrush"),
                BorderBrush = _violationTextBrush,
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = message,
                    Foreground = _violationTextBrush,
                    TextWrapping = TextWrapping.Wrap,
                },
            });
        }
        catch
        {
            // Rendering fallback must never become another navigation failure.
        }
    }

    private void ResetGrid()
    {
        _lastHoverEvaluatedBorder = null;
        ResetConflictConnectorOverlayState();
        ClearDragState();
        _unifiedCellLocations.Clear();
        TimetableRootGrid.Width = double.NaN;
        TimetableRootGrid.MinWidth = 0;
        TimetableRootGrid.Children.Clear();
        TimetableRootGrid.ColumnDefinitions.Clear();
        TimetableRootGrid.RowDefinitions.Clear();
    }

    private void QueueScrollOffsetClamp()
    {
        if (_scrollOffsetClampQueued)
            return;

        _scrollOffsetClampQueued = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            _scrollOffsetClampQueued = false;
            ClampScrollOffsets();
        });
    }

    private void ClampScrollOffsets()
    {
        TimetableScrollViewer.UpdateLayout();
        var maxHorizontalOffset = Math.Max(0, TimetableScrollViewer.ExtentWidth - TimetableScrollViewer.ViewportWidth);
        var maxVerticalOffset = Math.Max(0, TimetableScrollViewer.ExtentHeight - TimetableScrollViewer.ViewportHeight);
        var nextHorizontalOffset = Math.Min(TimetableScrollViewer.HorizontalOffset, maxHorizontalOffset);
        var nextVerticalOffset = Math.Min(TimetableScrollViewer.VerticalOffset, maxVerticalOffset);

        if (double.IsNaN(nextHorizontalOffset) || double.IsInfinity(nextHorizontalOffset))
            nextHorizontalOffset = 0;
        if (double.IsNaN(nextVerticalOffset) || double.IsInfinity(nextVerticalOffset))
            nextVerticalOffset = 0;

        if (Math.Abs(nextHorizontalOffset - TimetableScrollViewer.HorizontalOffset) > 0.1
            || Math.Abs(nextVerticalOffset - TimetableScrollViewer.VerticalOffset) > 0.1)
        {
            TimetableScrollViewer.ChangeView(
                nextHorizontalOffset,
                nextVerticalOffset,
                null,
                disableAnimation: true);
        }
    }

    private void TimetableScrollViewer_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(TimetableScrollViewer).Properties.MouseWheelDelta;
        if (delta == 0)
            return;

        var maximum = Math.Max(0, TimetableScrollViewer.ExtentHeight - TimetableScrollViewer.ViewportHeight);
        if (maximum <= 0)
            return;

        TimetableScrollViewer.ChangeView(
            null,
            Math.Clamp(TimetableScrollViewer.VerticalOffset - delta, 0, maximum),
            null,
            disableAnimation: true);
        e.Handled = true;
    }

    private void RenderSimple()
    {
        ResetGrid();

        var days = _model?.Days.ToList() ?? Enumerable.Range(0, DayNames.Length).ToList();
        var periods = _model?.Periods.ToList() ?? SchedulePeriods.All.ToList();
        var hasAssignment = _model?.Cells.Any(cell => cell.Items.Count > 0) == true;

        var widthColumns = Math.Max(days.Count, MinimumTimetableColumns);
        AddTimetableColumns(days.Count, widthColumns);

        AddRows(periods.Count);

        AddHeaderCell("교시", 0, 0, rowSpan: 2);
        AddHeaderCell("시간", 0, 1, rowSpan: 2);
        for (var dayIndex = 0; dayIndex < days.Count; dayIndex++)
            AddHeaderCell(DayLabel(days[dayIndex]), 0, dayIndex + 2, rowSpan: 2, fontSize: 12);

        for (var periodIndex = 0; periodIndex < periods.Count; periodIndex++)
        {
            var period = periods[periodIndex];
            var row = periodIndex + 2;
            AddPeriodCell(period, row);
            AddTimeCell(period, row);

            for (var dayIndex = 0; dayIndex < days.Count; dayIndex++)
            {
                var day = days[dayIndex];
                var column = dayIndex + 2;
                var cell = _model?.CellAt(day, period);
                AddSlotBackground(cell?.IsLunch == true ? "점심" : "", row, column, cell?.IsLunch == true);

                if (cell is null || cell.IsLunch || cell.Items.Count == 0)
                    continue;

                AddAssignmentCell(cell, row, column, periods.Count - periodIndex);
            }
        }

        AddNightSeparatorLineIfNeeded(periods, days.Count + 2);
        AddDayBoundaryLines(Enumerable.Range(0, days.Count).Select(index => index + 2), periods.Count + 2);

        if (!hasAssignment)
            AddEmptyOverlay(days.Count + 2, periods.Count + 2);
    }

    private void RenderUnified()
    {
        ResetGrid();

        var model = _unifiedModel!;
        var dayGroups = model.DayGroups.Count == 0
            ? Enumerable.Range(0, DayNames.Length)
                .Select(day => new DayGroup(day, new[] { new GradeColumn(null, 1) }))
                .ToList()
            : model.DayGroups.ToList();
        var periods = model.Periods.ToList();
        var hasAssignment = model.Cells.Count > 0;
        var totalTimetableColumns = dayGroups.Sum(day => Math.Max(1, day.TotalWidth));
        var blockBorders = new Dictionary<UnifiedCellKey, Border>();

        var widthColumns = Math.Max(totalTimetableColumns, MinimumTimetableColumns);
        AddTimetableColumns(totalTimetableColumns, widthColumns);

        AddRows(periods.Count);

        AddHeaderCell("교시", 0, 0, rowSpan: 2);
        AddHeaderCell("시간", 0, 1, rowSpan: 2);

        var column = 2;
        var dayStartColumns = new List<int>();
        var columnLookup = new Dictionary<UnifiedCellKey, int>();
        var columnSlots = new Dictionary<int, (int Day, int? Grade, int SubColumnIdx)>();
        foreach (var dayGroup in dayGroups)
        {
            var dayWidth = Math.Max(1, dayGroup.TotalWidth);
            dayStartColumns.Add(column);
            AddHeaderCell(DayLabel(dayGroup.Day), 0, column, dayWidth, fontSize: 12);

            foreach (var gradeColumn in dayGroup.Grades)
            {
                var width = Math.Max(1, gradeColumn.Width);
                for (var subColumn = 0; subColumn < width; subColumn++)
                {
                    AddGradeStrip(gradeColumn.Grade, 1, column);
                    columnSlots[column] = (dayGroup.Day, gradeColumn.Grade, subColumn);
                    if (gradeColumn.Grade is int grade)
                    {
                        foreach (var period in periods)
                            columnLookup[new UnifiedCellKey(dayGroup.Day, period, grade, subColumn)] = column;
                    }
                    column++;
                }
            }
        }

        for (var periodIndex = 0; periodIndex < periods.Count; periodIndex++)
        {
            var period = periods[periodIndex];
            var row = periodIndex + 2;
            AddPeriodCell(period, row);
            AddTimeCell(period, row);

            for (var gridColumn = 2; gridColumn < totalTimetableColumns + 2; gridColumn++)
            {
                var slot = columnSlots[gridColumn];
                var isLunch = model.IsLunch(slot.Day, period);
                if (slot.Grade is int grade)
                    _unifiedCellLocations[new UnifiedCellKey(slot.Day, period, grade, slot.SubColumnIdx)] = (row, gridColumn);
                AddUnifiedSlotBackground(
                    isLunch ? "점심" : "",
                    row,
                    gridColumn,
                    isLunch,
                    slot.Day,
                    period,
                    slot.Grade,
                    slot.SubColumnIdx);
            }
        }

        foreach (var cell in model.Cells)
        {
            var periodIndex = periods.IndexOf(cell.Period);
            if (periodIndex < 0)
                continue;

            var key = new UnifiedCellKey(cell.Day, cell.Period, cell.Grade, cell.SubColumnIdx);
            if (!columnLookup.TryGetValue(key, out var targetColumn))
                continue;

            var border = AddUnifiedAssignmentCell(cell, periodIndex + 2, targetColumn, periods.Count - periodIndex);
            if (border != null)
                blockBorders[new UnifiedCellKey(cell.Day, cell.Period, cell.Grade, cell.SubColumnIdx)] = border;
        }

        AddNightSeparatorLineIfNeeded(periods, totalTimetableColumns + 2);
        AddDayBoundaryLines(dayStartColumns, periods.Count + 2);
        AddConflictConnectorOverlay(model, blockBorders);

        if (!hasAssignment)
            AddEmptyOverlay(totalTimetableColumns + 2, periods.Count + 2);
    }

    private void AddLabelColumns()
    {
        TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ScaleValue(PeriodColumnWidth)) });
        TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ScaleValue(TimeColumnWidth)) });
    }

    private void AddTimetableColumns(int visibleTimetableColumns, int widthTimetableColumns)
    {
        var visibleColumns = Math.Max(1, visibleTimetableColumns);
        var widthColumns = Math.Max(visibleColumns, widthTimetableColumns);
        var naturalWidthAtZoom = _zoomScale * (PeriodColumnWidth + TimeColumnWidth + widthColumns * DayColumnWidth);
        _fitWidthScale = _fitToAvailableWidth && TimetableScrollViewer.ActualWidth > 0
            ? Math.Min(1.0, TimetableScrollViewer.ActualWidth / Math.Max(1, naturalWidthAtZoom))
            : 1.0;

        AddLabelColumns();

        var naturalWidth = ScaleValue(PeriodColumnWidth + TimeColumnWidth + widthColumns * DayColumnWidth);
        var targetWidth = _fitToAvailableWidth && TimetableScrollViewer.ActualWidth > 0
            ? Math.Max(naturalWidth, TimetableScrollViewer.ActualWidth)
            : naturalWidth;
        var useFillColumns = targetWidth > naturalWidth;

        TimetableRootGrid.Width = targetWidth;
        TimetableRootGrid.MinWidth = targetWidth;
        foreach (var _ in Enumerable.Range(0, visibleColumns))
        {
            TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = useFillColumns
                    ? new GridLength(1, GridUnitType.Star)
                    : new GridLength(ScaleValue(DayColumnWidth)),
                MinWidth = ScaleValue(DayColumnWidth),
            });
        }
    }

    private void AddRows(int periodCount)
    {
        TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ScaleValue(HeaderRowHeight)) });
        TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ScaleValue(GradeHeaderRowHeight)) });
        var periodRowHeight = ResolvePeriodRowHeight(periodCount);
        foreach (var _ in Enumerable.Range(0, periodCount))
            TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(periodRowHeight) });
    }

    private double ResolvePeriodRowHeight(int periodCount)
    {
        var defaultHeight = ScaleValue(PeriodRowHeight);
        if (!_fitRowsToAvailableHeight || periodCount <= 0 || TimetableScrollViewer.ActualHeight <= 0)
            return defaultHeight;

        var headerHeight = ScaleValue(HeaderRowHeight + GradeHeaderRowHeight);
        var available = Math.Max(ScaleValue(24), TimetableScrollViewer.ActualHeight - headerHeight);
        return available / periodCount;
    }

    private void AddHeaderCell(
        string text,
        int row,
        int column,
        int columnSpan = 1,
        int rowSpan = 1,
        double fontSize = 11)
    {
        var border = new Border
        {
            Background = _headerBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(ScaleValue(0.5)),
            Child = new TextBlock
            {
                Text = text,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                FontSize = ScaleFont(fontSize),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = _textBrush,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.WrapWholeWords,
            }
        };

        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        if (columnSpan > 1)
            Grid.SetColumnSpan(border, columnSpan);
        if (rowSpan > 1)
            Grid.SetRowSpan(border, rowSpan);
        TimetableRootGrid.Children.Add(border);
    }

    private void AddGradeStrip(int? grade, int row, int column)
    {
        var border = new Border
        {
            Background = GradeBaseBrush(grade),
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(ScaleValue(0.5)),
        };

        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        TimetableRootGrid.Children.Add(border);
    }

    private void AddPeriodCell(int period, int row)
    {
        var border = CreateLabelCell($"{period}");
        Grid.SetRow(border, row);
        Grid.SetColumn(border, 0);
        TimetableRootGrid.Children.Add(border);
    }

    private void AddTimeCell(int period, int row)
    {
        var border = CreateLabelCell(WpfTimeRange(period), fontSize: 9, fitSingleLine: true);
        Grid.SetRow(border, row);
        Grid.SetColumn(border, 1);
        TimetableRootGrid.Children.Add(border);
    }

    private Border CreateLabelCell(string text, double fontSize = 11, bool fitSingleLine = false)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = ScaleFont(fontSize),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            Foreground = _mutedBrush,
            TextWrapping = fitSingleLine ? TextWrapping.NoWrap : TextWrapping.Wrap,
        };

        return new Border
        {
            Background = _headerBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(ScaleValue(0.5)),
            // A time range must stay on one line; when the column is narrower than the text
            // (small preview zoom, minimum font size), shrink it to fit instead of wrapping.
            Child = fitSingleLine
                ? new Viewbox
                {
                    Child = label,
                    Stretch = Stretch.Uniform,
                    StretchDirection = StretchDirection.DownOnly,
                    Margin = new Thickness(ScaleValue(2), 0, ScaleValue(2), 0),
                }
                : label,
        };
    }

    private void AddSlotBackground(string text, int row, int column, bool isLunch)
    {
        var border = CreateSlotBackground(text, isLunch);
        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        TimetableRootGrid.Children.Add(border);
    }

    private void AddUnifiedSlotBackground(
        string text,
        int row,
        int column,
        bool isLunch,
        int day,
        int period,
        int? grade,
        int subColumnIdx)
    {
        var border = CreateSlotBackground(text, isLunch);
        if (grade is int targetGrade)
        {
            var key = new UnifiedCellKey(day, period, targetGrade, subColumnIdx);
            if (_unifiedModel is { } model
                && !IsDisplayOnlyEmptySubColumn(model, day, period, targetGrade, subColumnIdx)
                && model.EditStates.TryGetValue(key, out var state))
            {
                border.Background = ResolveMoveStateBrush(state.State);
                border.BorderBrush = _lineBrush;
                border.BorderThickness = new Thickness(ScaleValue(0.5));
                if (!string.IsNullOrWhiteSpace(state.Reason))
                    ToolTipService.SetToolTip(border, state.Reason);
            }

            border.Tapped += (_, _) =>
                CellTapped?.Invoke(
                    this,
                    new TimetableGridCellTappedEventArgs(day, period, targetGrade, subColumnIdx, null));
            AttachUnifiedDropTarget(border, new TimetableGridCellTappedEventArgs(day, period, targetGrade, subColumnIdx, null));
        }

        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        TimetableRootGrid.Children.Add(border);
    }

    private Border CreateSlotBackground(string text, bool isLunch)
    {
        var border = new Border
        {
            Background = _emptyBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(ScaleValue(0.5)),
        };

        if (!string.IsNullOrWhiteSpace(text))
        {
            border.Child = new TextBlock
            {
                Text = text,
                FontSize = ScaleFont(11),
                Foreground = _mutedBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        return border;
    }

    private void AddAssignmentCell(SlotCellViewModel cell, int row, int column, int remainingRows)
    {
        var rowSpan = Math.Max(1, Math.Min(remainingRows, cell.Items.Max(item => item.RowSpan)));
        var panel = new StackPanel { Spacing = ScaleValue(2) };
        foreach (var item in cell.Items)
            panel.Children.Add(CreateAssignmentCard(item, rowSpan, item.Grade));

        var border = new Border
        {
            Margin = new Thickness(ScaleValue(2)),
            Background = _transparentBrush,
            BorderBrush = _transparentBrush,
            Child = panel,
        };
        if (cell.Items.FirstOrDefault() is { } tappedItem)
        {
            border.Tapped += (_, _) =>
                CellTapped?.Invoke(
                    this,
                    new TimetableGridCellTappedEventArgs(
                        cell.Day,
                        cell.Period,
                        tappedItem.Grade,
                        0,
                        tappedItem));
        }

        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        Grid.SetRowSpan(border, rowSpan);
        TimetableRootGrid.Children.Add(border);
    }

    private Border? AddUnifiedAssignmentCell(UnifiedCell cell, int row, int column, int remainingRows)
    {
        var item = cell.Assignment;
        var key = new UnifiedCellKey(cell.Day, cell.Period, cell.Grade, cell.SubColumnIdx);
        var rowSpan = Math.Max(1, Math.Min(remainingRows, item.RowSpan));
        var content = new Grid();
        content.Children.Add(CreateAssignmentCard(item, rowSpan, cell.Grade));

        if (_unifiedModel?.SelectedCell != key
            && _unifiedModel?.EditStates.TryGetValue(key, out var editState) == true
            && editState.State is ManualMoveCellState.Movable or ManualMoveCellState.Warning or ManualMoveCellState.Blocked)
        {
            content.Children.Add(CreateMoveStateOverlay(editState));
        }

        if (_unifiedModel?.ViolationLabels.TryGetValue(key, out var violation) == true
            && !string.IsNullOrWhiteSpace(violation))
        {
            content.Children.Add(CreateViolationBadge(violation));
        }

        var hasOutline = _unifiedModel?.SelectedCell == key;
        var border = new Border
        {
            Margin = new Thickness(0),
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(ScaleValue(6)),
            Background = _transparentBrush,
            BorderBrush = ResolveUnifiedBorderBrush(key),
            BorderThickness = new Thickness(hasOutline ? ScaleValue(2) : 0),
            Child = content,
        };
        var args = new TimetableGridCellTappedEventArgs(
            cell.Day,
            cell.Period,
            cell.Grade,
            cell.SubColumnIdx,
            item);
        border.Tag = args;
        border.Tapped += (_, _) =>
        {
            if (_suppressNextTap)
            {
                _suppressNextTap = false;
                return;
            }

            CellTapped?.Invoke(this, args);
        };
        AttachUnifiedDragSourceAndDropTarget(border, args);
        if (EnableCrossHover || EnableSwapHover)
        {
            border.PointerEntered += (_, _) => ShowCrossSwapBadges(border, args);
            // A rerender can replace the hovered border without a new entry event.
            border.PointerMoved += (_, _) =>
            {
                if (!ReferenceEquals(_lastHoverEvaluatedBorder, border))
                    ShowCrossSwapBadges(border, args);
            };
            border.PointerExited += (_, _) =>
            {
                ClearHoverBadges(border);
                if (ReferenceEquals(_lastHoverEvaluatedBorder, border))
                    _lastHoverEvaluatedBorder = null;
            };
        }
        if (_unifiedModel?.EditStates.TryGetValue(key, out var stateWithReason) == true
            && !string.IsNullOrWhiteSpace(stateWithReason.Reason))
        {
            ToolTipService.SetToolTip(border, stateWithReason.Reason);
        }

        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        Grid.SetRowSpan(border, rowSpan);
        TimetableRootGrid.Children.Add(border);
        return border;
    }

    private void AttachUnifiedDragSourceAndDropTarget(Border border, TimetableGridCellTappedEventArgs args)
    {
        if (!EnableDragDropMove)
            return;

        border.CanDrag = args.Assignment != null;
        border.AllowDrop = true;
        border.PointerPressed += OnUnifiedCellPointerPressed;
        border.DragStarting += OnUnifiedCellDragStarting;
        border.DropCompleted += OnUnifiedCellDropCompleted;
        border.DragOver += OnUnifiedCellDragOver;
        border.DragLeave += OnUnifiedCellDragLeave;
        border.Drop += OnUnifiedCellDrop;
    }

    private void OnUnifiedCellPointerPressed(object sender, PointerRoutedEventArgs args)
    {
        if (sender is not FrameworkElement { Tag: TimetableGridCellTappedEventArgs source } element
            || source.Assignment == null)
        {
            _dragGrabbedPeriodOffset = 0;
            return;
        }

        var rowSpan = Math.Max(1, source.Assignment.RowSpan);
        var point = args.GetCurrentPoint(element).Position;
        var periodHeight = element.ActualHeight / rowSpan;
        _dragGrabbedPeriodOffset = periodHeight > 0
            ? Math.Clamp((int)(point.Y / periodHeight), 0, rowSpan - 1)
            : 0;
    }

    private void AttachUnifiedDropTarget(Border border, TimetableGridCellTappedEventArgs args)
    {
        if (!EnableDragDropMove)
            return;

        border.Tag = args;
        border.AllowDrop = true;
        border.DragOver += OnUnifiedCellDragOver;
        border.DragLeave += OnUnifiedCellDragLeave;
        border.Drop += OnUnifiedCellDrop;
    }

    private void OnUnifiedCellDragStarting(UIElement sender, DragStartingEventArgs args)
    {
        try
        {
            if (sender is not FrameworkElement { Tag: TimetableGridCellTappedEventArgs source }
                || source.Assignment == null)
            {
                args.Cancel = true;
                return;
            }

            ClearAllHoverBadges();
            _dragSource = source;
            _dragIsExternal = false;
            _dragOperationErrorReported = false;
            args.Data.RequestedOperation = DataPackageOperation.Move;
            args.Data.SetText("TimetableScheduler.UnifiedCellDrag");
            QueueDragMovePreviewStarted(source);
        }
        catch (Exception ex)
        {
            args.Cancel = true;
            ClearDragState();
            ReportOperationFailure(ex, "드래그를 시작하지 못했습니다.");
        }
    }

    private void OnUnifiedCellDropCompleted(UIElement sender, DropCompletedEventArgs args) =>
        ClearDragState();

    private void OnUnifiedCellDragOver(object sender, DragEventArgs args)
    {
        try
        {
            args.AcceptedOperation = DataPackageOperation.None;
            if (!EnableDragDropMove
                || _dragSource == null
                || sender is not FrameworkElement { Tag: TimetableGridCellTappedEventArgs rawTarget })
            {
                args.Handled = true;
                return;
            }

            var moveTarget = AdjustMoveTarget(rawTarget, _dragGrabbedPeriodOffset);
            var moveArgs = new TimetableGridCellDropEventArgs(_dragSource, moveTarget);
            var rawDropArgs = new TimetableGridCellDropEventArgs(_dragSource, rawTarget);
            var isSameInternalTarget = !_dragIsExternal && IsSameCellArgs(_dragSource, rawTarget);
            var canMove = rawTarget.Assignment == null
                && IsValidMoveTarget(moveTarget, _dragSource.Assignment)
                && CanHandleDropMove(moveArgs);
            var swapState = GetSwapDropHoverState(rawDropArgs, isSameInternalTarget);
            var crossState = GetCrossDropHoverState(rawDropArgs, isSameInternalTarget);
            var canSwap = swapState.CanSwap;
            var canCross = crossState.CanCreate;
            ShowDragHoverOverlay(sender as Border, moveTarget, canMove, swapState, crossState, isSameInternalTarget);
            if (isSameInternalTarget || canMove || canSwap || canCross)
            {
                args.AcceptedOperation = DataPackageOperation.Move;
            }

            args.Handled = true;
        }
        catch (Exception ex)
        {
            args.AcceptedOperation = DataPackageOperation.None;
            args.Handled = true;
            ReportOperationFailure(ex, "드래그 위치를 확인하지 못했습니다.", oncePerDrag: true);
        }
    }

    private void OnUnifiedCellDragLeave(object sender, DragEventArgs args)
    {
        if (ReferenceEquals(sender, _dragHoverBorder))
            ClearDragHoverOverlay();
    }

    private void OnUnifiedCellDrop(object sender, DragEventArgs args)
    {
        try
        {
            if (!EnableDragDropMove
                || _dragSource == null
                || sender is not FrameworkElement { Tag: TimetableGridCellTappedEventArgs rawTarget })
            {
                return;
            }

            var moveTarget = AdjustMoveTarget(rawTarget, _dragGrabbedPeriodOffset);
            var moveArgs = new TimetableGridCellDropEventArgs(_dragSource, moveTarget);
            var rawDropArgs = new TimetableGridCellDropEventArgs(_dragSource, rawTarget);
            var isSameInternalTarget = !_dragIsExternal && IsSameCellArgs(_dragSource, rawTarget);
            if (isSameInternalTarget)
            {
                DropMoveRequested?.Invoke(this, rawDropArgs);
                _suppressNextTap = true;
                args.Handled = true;
                return;
            }
            if (rawTarget.Assignment == null
                && IsValidMoveTarget(moveTarget, _dragSource.Assignment)
                && CanHandleDropMove(moveArgs))
            {
                DropMoveRequested?.Invoke(this, moveArgs);
                _suppressNextTap = true;
                args.Handled = true;
                return;
            }

            if (!isSameInternalTarget && CanHandleSwapDrop(rawDropArgs))
            {
                SwapDropRequested?.Invoke(this, rawDropArgs);
                _suppressNextTap = true;
                args.Handled = true;
                return;
            }

            if (!isSameInternalTarget && CanHandleCrossDrop(rawDropArgs))
            {
                CrossDropRequested?.Invoke(this, rawDropArgs);
                _suppressNextTap = true;
                args.Handled = true;
            }
        }
        catch (Exception ex)
        {
            args.Handled = true;
            ReportOperationFailure(ex, "드롭 처리 중 오류가 발생했습니다.");
        }
        finally
        {
            ClearDragState();
        }
    }

    private bool CanHandleDropMove(TimetableGridCellDropEventArgs args) =>
        args.Target.Assignment == null
        && (DropMoveEvaluator?.Invoke(args) ?? true);

    private bool IsValidMoveTarget(TimetableGridCellTappedEventArgs target, CellAssignment? assignment)
    {
        if (assignment == null)
            return false;

        var periods = _unifiedModel?.Periods ?? _model?.Periods ?? Array.Empty<int>();
        var rowSpan = Math.Max(1, assignment.RowSpan);
        for (var offset = 0; offset < rowSpan; offset++)
        {
            if (!periods.Contains(target.Period + offset))
                return false;
        }

        return true;
    }

    private bool CanHandleCrossDrop(TimetableGridCellDropEventArgs args) =>
        args.Source.Assignment != null
        && args.Target.Assignment != null
        && (CrossDropHoverEvaluator?.Invoke(args) ?? CrossHoverState.Hidden()).CanCreate;

    private bool CanHandleSwapDrop(TimetableGridCellDropEventArgs args) =>
        args.Source.Assignment != null
        && args.Target.Assignment != null
        && (SwapDropHoverEvaluator?.Invoke(args) ?? SwapHoverState.Hidden()).CanSwap;

    private CrossHoverState GetCrossDropHoverState(TimetableGridCellDropEventArgs args, bool isSameInternalTarget) =>
        !isSameInternalTarget
        && args.Source.Assignment != null
        && args.Target.Assignment != null
            ? CrossDropHoverEvaluator?.Invoke(args) ?? CrossHoverState.Hidden()
            : CrossHoverState.Hidden();

    private SwapHoverState GetSwapDropHoverState(TimetableGridCellDropEventArgs args, bool isSameInternalTarget) =>
        !isSameInternalTarget
        && args.Source.Assignment != null
        && args.Target.Assignment != null
            ? SwapDropHoverEvaluator?.Invoke(args) ?? SwapHoverState.Hidden()
            : SwapHoverState.Hidden();

    private void QueueDragMovePreviewStarted(TimetableGridCellTappedEventArgs source)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_dragSource == null
                || _dragIsExternal
                || !IsSameCellArgs(_dragSource, source))
            {
                return;
            }

            try
            {
                _dragPreviewStarted = true;
                DragMovePreviewStarted?.Invoke(this, source);
                ShowDragCandidateOverlays();
            }
            catch (Exception ex)
            {
                ReportOperationFailure(ex, "드래그 미리보기를 시작하지 못했습니다.", oncePerDrag: true);
            }
        });
    }

    private void ClearDragState()
    {
        ClearDragHoverOverlay();
        ClearDragCandidateOverlays();
        var shouldRenderAfterDrag = _renderAfterDrag;
        var previewStarted = _dragPreviewStarted;
        _renderAfterDrag = false;

        _dragSource = null;
        _dragGrabbedPeriodOffset = 0;
        _dragIsExternal = false;
        _dragPreviewStarted = false;

        if (previewStarted)
        {
            try
            {
                DragMovePreviewEnded?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                ReportOperationFailure(ex, "드래그 상태를 정리하지 못했습니다.", oncePerDrag: true);
            }
        }
        _dragOperationErrorReported = false;
        if (shouldRenderAfterDrag)
            QueueRender();
    }

    private void ReportOperationFailure(Exception ex, string message, bool oncePerDrag = false)
    {
        if (oncePerDrag && _dragOperationErrorReported)
            return;

        if (oncePerDrag)
            _dragOperationErrorReported = true;

        try
        {
            OperationFailed?.Invoke(this, message);
        }
        catch
        {
            // Keep drag/drop failures from escaping the control boundary.
        }

        App.ReportUnhandledException(ex, message);
    }

    private static TimetableGridCellTappedEventArgs AdjustMoveTarget(
        TimetableGridCellTappedEventArgs hoverTarget,
        int grabbedPeriodOffset) =>
        new(
            hoverTarget.Day,
            hoverTarget.Period - grabbedPeriodOffset,
            hoverTarget.Grade,
            hoverTarget.SubColumnIdx,
            null);

    private static bool IsSameCellArgs(TimetableGridCellTappedEventArgs left, TimetableGridCellTappedEventArgs right) =>
        left.Day == right.Day
        && left.Period == right.Period
        && left.Grade == right.Grade
        && left.SubColumnIdx == right.SubColumnIdx;

    private Border CreateMoveStateOverlay(EditCellState state)
    {
        var overlay = new Border
        {
            Background = ResolveMoveStateBrush(state.State),
            BorderBrush = _transparentBrush,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(ScaleValue(5)),
            Margin = new Thickness(ScaleValue(2)),
            Opacity = 0.62,
            IsHitTestVisible = false,
        };
        if (!string.IsNullOrWhiteSpace(state.Reason))
            ToolTipService.SetToolTip(overlay, state.Reason);
        return overlay;
    }

    private void ShowDragCandidateOverlays()
    {
        ClearDragCandidateOverlays();
        if (_unifiedModel is not { EditStates.Count: > 0 } model)
            return;

        foreach (var (key, state) in model.EditStates)
        {
            if (state.State is not (ManualMoveCellState.Movable or ManualMoveCellState.Warning or ManualMoveCellState.Blocked)
                || !_unifiedCellLocations.TryGetValue(key, out var location))
            {
                continue;
            }

            var overlay = CreateMoveStateOverlay(state);
            Canvas.SetZIndex(overlay, 5);
            Grid.SetRow(overlay, location.Row);
            Grid.SetColumn(overlay, location.Column);
            TimetableRootGrid.Children.Add(overlay);
            _dragCandidateOverlays.Add(overlay);
        }
    }

    private void ClearDragCandidateOverlays()
    {
        foreach (var overlay in _dragCandidateOverlays)
            TimetableRootGrid.Children.Remove(overlay);
        _dragCandidateOverlays.Clear();
    }

    private void ShowDragHoverOverlay(
        Border? border,
        TimetableGridCellTappedEventArgs target,
        bool canMove,
        SwapHoverState swapState,
        CrossHoverState crossState,
        bool isSameInternalTarget)
    {
        if (border == null || isSameInternalTarget || _dragSource?.Assignment == null)
        {
            ClearDragHoverOverlay();
            return;
        }

        var canDrop = canMove || swapState.CanSwap || crossState.CanCreate;
        var key = new UnifiedCellKey(target.Day, target.Period, target.Grade, target.SubColumnIdx);
        var overlapWarning = canMove
            && _unifiedModel?.EditStates.TryGetValue(key, out var candidate) == true
            && candidate.State == ManualMoveCellState.Warning
                ? candidate.Reason
                : null;
        var state = new EditCellState(
            !canDrop ? ManualMoveCellState.Blocked
                : overlapWarning != null ? ManualMoveCellState.Warning : ManualMoveCellState.Movable,
            overlapWarning ?? DragHoverReason(canMove, swapState, crossState, canDrop));
        var row = Grid.GetRow(border) - _dragGrabbedPeriodOffset;
        var rowSpan = Math.Max(1, _dragSource.Assignment.RowSpan);
        if (row < 2 || row >= TimetableRootGrid.RowDefinitions.Count)
        {
            row = Grid.GetRow(border);
            rowSpan = 1;
        }
        else
        {
            rowSpan = Math.Min(rowSpan, TimetableRootGrid.RowDefinitions.Count - row);
        }

        var signature = string.Join(
            ":",
            target.Day,
            target.Period,
            target.Grade,
            target.SubColumnIdx,
            canDrop ? "ok" : "blocked",
            rowSpan,
            state.Reason);

        if (ReferenceEquals(border, _dragHoverBorder)
            && string.Equals(signature, _dragHoverSignature, StringComparison.Ordinal))
        {
            return;
        }

        ClearDragHoverOverlay();

        var overlay = CreateDragPlacementOverlay(state);
        Grid.SetRow(overlay, row);
        Grid.SetColumn(overlay, Grid.GetColumn(border));
        Grid.SetRowSpan(overlay, rowSpan);
        Canvas.SetZIndex(overlay, 10);
        TimetableRootGrid.Children.Add(overlay);

        _dragHoverBorder = border;
        _dragHoverOverlay = overlay;
        _dragHoverSignature = signature;
    }

    private static string DragHoverReason(
        bool canMove,
        SwapHoverState swapState,
        CrossHoverState crossState,
        bool canDrop)
    {
        if (canMove)
            return "이동 가능";
        if (swapState.CanSwap)
            return swapState.Reason;
        if (crossState.CanCreate)
            return crossState.Reason;
        if (!string.IsNullOrWhiteSpace(swapState.Reason))
            return swapState.Reason;
        if (!string.IsNullOrWhiteSpace(crossState.Reason))
            return crossState.Reason;
        return canDrop ? "배치 가능" : "이 위치에는 배치할 수 없습니다.";
    }

    private Border CreateDragPlacementOverlay(EditCellState state)
    {
        var canPlace = state.CanMove;
        var overlay = new Border
        {
            Background = ResolveMoveStateBrush(state.State),
            BorderBrush = state.State == ManualMoveCellState.Movable
                ? _movableOverlayBorderBrush : _blockedOverlayBorderBrush,
            BorderThickness = new Thickness(ScaleValue(2)),
            CornerRadius = new CornerRadius(ScaleValue(5)),
            Margin = new Thickness(ScaleValue(2)),
            Opacity = 0.78,
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = state.State switch
                {
                    ManualMoveCellState.Warning when state.Reason.Contains("교수 불가시간", StringComparison.Ordinal) => "교수 불가",
                    ManualMoveCellState.Warning => "중복 주의",
                    _ => canPlace ? "이동할 위치" : "이동 불가",
                },
                Foreground = state.State == ManualMoveCellState.Movable
                    ? _movableOverlayBorderBrush : _blockedOverlayBorderBrush,
                FontSize = ScaleFont(11),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        if (!string.IsNullOrWhiteSpace(state.Reason))
            ToolTipService.SetToolTip(overlay, state.Reason);
        return overlay;
    }

    private void ClearDragHoverOverlay()
    {
        try
        {
            if (_dragHoverBorder != null && _dragHoverOverlay != null)
                TimetableRootGrid.Children.Remove(_dragHoverOverlay);
        }
        catch
        {
            // Drag visual cleanup must not interrupt the drag/drop pipeline.
        }
        finally
        {
            _dragHoverBorder = null;
            _dragHoverOverlay = null;
            _dragHoverSignature = "";
        }
    }

    private Border CreateViolationBadge(string label) =>
        new()
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(ScaleValue(2)),
            Padding = new Thickness(ScaleValue(2), 0, ScaleValue(2), 0),
            CornerRadius = new CornerRadius(ScaleValue(2)),
            Background = ThemeBrushes.Get(this, "TimetableScrimBrush"),
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = label,
                Foreground = _violationTextBrush,
                FontSize = ScaleFont(8),
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = Math.Max(ScaleValue(36), ScaleValue(DayColumnWidth - 8)),
                TextAlignment = TextAlignment.Right,
            },
        };

    private Brush ResolveMoveStateBrush(ManualMoveCellState state) =>
        state switch
        {
            ManualMoveCellState.Movable => _movableBrush,
            ManualMoveCellState.Warning => _warningBrush,
            ManualMoveCellState.Blocked => _blockedBrush,
            ManualMoveCellState.Selected => _selectedBrush,
            _ => _emptyBrush,
        };

    private void ShowCrossSwapBadges(Border border, TimetableGridCellTappedEventArgs args)
    {
        if (args.Assignment == null || border.Child is not Grid overlay)
            return;

        _lastHoverEvaluatedBorder = border;

        var crossState = EnableCrossHover
            ? CrossHoverEvaluator?.Invoke(args) ?? CrossHoverState.Hidden()
            : CrossHoverState.Hidden();
        var swapState = EnableSwapHover
            ? SwapHoverEvaluator?.Invoke(args) ?? SwapHoverState.Hidden()
            : SwapHoverState.Hidden();

        if (!crossState.CanCreate && !swapState.CanSwap)
        {
            if (!string.IsNullOrWhiteSpace(crossState.Reason))
                ToolTipService.SetToolTip(border, crossState.Reason);
            return;
        }

        ClearAllHoverBadges();
        if (swapState.CanSwap)
        {
            var swapBadge = CreateHoverBadge(
                new FontIcon { Glyph = "\uE8AB", FontSize = ScaleFont(ShowAssignmentDetails ? 11 : 14) },
                HorizontalAlignment.Left,
                ThemeBrushes.Get(this, "SuccessBrush"));
            ToolTipService.SetToolTip(swapBadge, string.IsNullOrWhiteSpace(swapState.Reason) ? "Swap" : swapState.Reason);
            swapBadge.Click += (sender, eventArgs) =>
            {
                SwapRequested?.Invoke(this, args);
                ClearHoverBadges(border);
            };
            overlay.Children.Add(swapBadge);
        }

        if (crossState.CanCreate)
        {
            var crossBadge = CreateHoverBadge("+", HorizontalAlignment.Right, ThemeBrushes.Get(this, "InfoBrush"));
            ToolTipService.SetToolTip(crossBadge, string.IsNullOrWhiteSpace(crossState.Reason) ? "교차 과목" : crossState.Reason);
            crossBadge.Click += (sender, eventArgs) =>
            {
                CrossAddRequested?.Invoke(this, args);
                ClearHoverBadges(border);
            };
            overlay.Children.Add(crossBadge);
        }
    }

    private Button CreateHoverBadge(string text, HorizontalAlignment alignment, Brush background) =>
        CreateHoverBadge(new TextBlock
        {
            Text = text,
            FontSize = ScaleFont(ShowAssignmentDetails ? 11 : 15),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        }, alignment, background);

    private Button CreateHoverBadge(UIElement content, HorizontalAlignment alignment, Brush background) =>
        new()
        {
            Content = content,
            Tag = "hover-badge",
            Width = ScaleValue(22),
            Height = ScaleValue(20),
            Padding = new Thickness(0),
            Margin = new Thickness(ScaleValue(2)),
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Top,
            Background = background,
            Foreground = ThemeBrushes.Get(this, "PrimaryButtonForegroundBrush"),
            BorderThickness = new Thickness(0),
        };

    private void ClearHoverBadges(Border border)
    {
        if (border.Child is Grid overlay)
            RemoveHoverBadges(overlay);
    }

    private void ClearAllHoverBadges()
    {
        foreach (var border in TimetableRootGrid.Children.OfType<Border>())
            ClearHoverBadges(border);
    }

    private static void RemoveHoverBadges(Grid overlay)
    {
        foreach (var badge in overlay.Children.OfType<Button>().Where(button => Equals(button.Tag, "hover-badge")).ToList())
            overlay.Children.Remove(badge);
    }

    private static bool IsDisplayOnlyEmptySubColumn(
        UnifiedTimetableViewModel model,
        int day,
        int period,
        int grade,
        int subColumnIdx)
    {
        if (subColumnIdx <= 0)
            return false;

        return !model.Cells.Any(cell =>
            cell.Day == day
            && cell.Grade == grade
            && cell.SubColumnIdx == subColumnIdx
            && period >= cell.Period
            && period < cell.Period + cell.Assignment.RowSpan);
    }

    private void AddConflictConnectorOverlay(
        UnifiedTimetableViewModel model,
        IReadOnlyDictionary<UnifiedCellKey, Border> blockBorders)
    {
        if (model.ConflictConnectors.Count == 0)
            return;

        var canvas = new Canvas
        {
            IsHitTestVisible = false,
        };
        Grid.SetRow(canvas, 0);
        Grid.SetColumn(canvas, 0);
        Grid.SetRowSpan(canvas, TimetableRootGrid.RowDefinitions.Count);
        Grid.SetColumnSpan(canvas, TimetableRootGrid.ColumnDefinitions.Count);
        Canvas.SetZIndex(canvas, 55);
        TimetableRootGrid.Children.Add(canvas);

        _conflictConnectorCanvas = canvas;
        _conflictConnectorModels = model.ConflictConnectors;
        _conflictConnectorBlockBorders = blockBorders;
        TimetableRootGrid.SizeChanged += OnConflictConnectorLayoutChanged;
        TimetableRootGrid.LayoutUpdated += OnConflictConnectorLayoutUpdated;
        QueueConflictConnectorRedraw(force: true);
    }

    private void ResetConflictConnectorOverlayState()
    {
        TimetableRootGrid.SizeChanged -= OnConflictConnectorLayoutChanged;
        TimetableRootGrid.LayoutUpdated -= OnConflictConnectorLayoutUpdated;
        _conflictConnectorCanvas = null;
        _conflictConnectorModels = Array.Empty<ConflictConnector>();
        _conflictConnectorBlockBorders = new Dictionary<UnifiedCellKey, Border>();
        _conflictConnectorGeometrySignature = "";
        _conflictConnectorRedrawQueued = false;
    }

    private void OnConflictConnectorLayoutChanged(object sender, SizeChangedEventArgs e) =>
        QueueConflictConnectorRedraw();

    private void OnConflictConnectorLayoutUpdated(object? sender, object e) =>
        QueueConflictConnectorRedraw();

    public void RefreshConflictConnectors() =>
        QueueConflictConnectorRedraw(force: true);

    private void QueueConflictConnectorRedraw(bool force = false)
    {
        if (_conflictConnectorCanvas == null)
            return;

        if (force)
            _conflictConnectorGeometrySignature = "";
        if (_conflictConnectorRedrawQueued)
            return;

        _conflictConnectorRedrawQueued = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            try
            {
                _conflictConnectorRedrawQueued = false;
                RedrawConflictConnectors();
            }
            catch (Exception ex)
            {
                _conflictConnectorRedrawQueued = false;
                App.ReportUnhandledException(ex, "시간표 충돌 연결선 표시 오류");
            }
        });
    }

    private void RedrawConflictConnectors()
    {
        var canvas = _conflictConnectorCanvas;
        if (canvas == null || !TimetableRootGrid.Children.Contains(canvas))
            return;

        var paths = new List<(Path Path, string Signature)>();
        foreach (var connector in _conflictConnectorModels)
        {
            if (TryBuildConflictConnectorPath(connector, canvas, out var path, out var signature))
                paths.Add((path, signature));
        }

        var nextSignature = string.Join(";", paths.Select(item => item.Signature));
        if (nextSignature == _conflictConnectorGeometrySignature
            && canvas.Children.Count == paths.Count)
        {
            return;
        }

        canvas.Children.Clear();
        foreach (var (path, _) in paths)
            canvas.Children.Add(path);
        _conflictConnectorGeometrySignature = nextSignature;
    }

    private bool TryBuildConflictConnectorPath(
        ConflictConnector connector,
        Canvas canvas,
        out Path path,
        out string signature)
    {
        path = new Path();
        signature = "";

        if (!_conflictConnectorBlockBorders.TryGetValue(connector.Source, out var source)
            || !_conflictConnectorBlockBorders.TryGetValue(connector.Target, out var target)
            || source.ActualWidth <= 0
            || source.ActualHeight <= 0
            || target.ActualWidth <= 0
            || target.ActualHeight <= 0)
        {
            return false;
        }

        var start = source.TransformToVisual(canvas).TransformPoint(
            new Point(source.ActualWidth - ScaleValue(5), source.ActualHeight - ScaleValue(7)));
        var end = target.TransformToVisual(canvas).TransformPoint(
            new Point(target.ActualWidth - ScaleValue(5), target.ActualHeight - ScaleValue(7)));
        var horizontalOffset = Math.Clamp(Math.Abs(end.X - start.X) * 0.25, ScaleValue(16), ScaleValue(50));
        var lift = Math.Clamp(Math.Abs(end.Y - start.Y) * 0.18 + ScaleValue(12), ScaleValue(12), ScaleValue(38));
        var direction = end.X >= start.X ? 1 : -1;

        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new BezierSegment
        {
            Point1 = new Point(start.X + horizontalOffset * direction, start.Y - lift),
            Point2 = new Point(end.X - horizontalOffset * direction, end.Y - lift),
            Point3 = end,
        });

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        var strokeThickness = Math.Max(0.75, ScaleValue(1.25));
        path = new Path
        {
            Data = geometry,
            Stroke = _violationTextBrush,
            StrokeThickness = strokeThickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Opacity = 0.72,
            IsHitTestVisible = false,
        };
        ToolTipService.SetToolTip(path, connector.Label);

        signature = string.Join(
            ":",
            connector.Source,
            connector.Target,
            Math.Round(start.X, 2),
            Math.Round(start.Y, 2),
            Math.Round(end.X, 2),
            Math.Round(end.Y, 2),
            Math.Round(strokeThickness, 3));
        return true;
    }

    private Brush ResolveUnifiedBorderBrush(UnifiedCellKey key)
        => _unifiedModel?.SelectedCell == key
            ? ThemeBrushes.Get(this, "AccentLimeBrush")
            : _transparentBrush;

    private Brush ResolveUnifiedCellBrush(CellAssignment item, UnifiedCellKey key, int? grade)
    {
        if (_unifiedModel?.SelectedCell == key)
            return _selectedBrush;
        if (_unifiedModel?.EditStates.TryGetValue(key, out var state) == true)
        {
            return state.State switch
            {
                ManualMoveCellState.Movable => _movableBrush,
                ManualMoveCellState.Warning => _warningBrush,
                ManualMoveCellState.Blocked => _blockedBrush,
                ManualMoveCellState.Selected => _selectedBrush,
                _ => GradeLightBrush(grade ?? item.Grade),
            };
        }

        return GradeLightBrush(grade ?? item.Grade);
    }

    private Border CreateAssignmentCard(CellAssignment item, int rowSpan, int? grade, bool compact = false)
    {
        var titleLines = CardTitleLinesFor(rowSpan);
        var professorLines = CardProfessorLinesFor(rowSpan);
        var roomLines = CardRoomLinesFor(rowSpan);
        var panel = new StackPanel
        {
            Spacing = ScaleValue(1),
            Margin = compact
                ? new Thickness(ScaleValue(3), ScaleValue(4), ScaleValue(3), ScaleValue(3))
                : new Thickness(ScaleValue(5), ScaleValue(7), ScaleValue(5), ScaleValue(5)),
        };
        var titleFontSize = ScaleFont(compact ? 9 : ShowAssignmentDetails ? 11 : 15);
        var titleLineHeight = LineHeightFor(
            titleFontSize,
            authoredFontSize: compact ? 9 : ShowAssignmentDetails ? 11 : 15,
            authoredLineHeight: compact ? 11 : ShowAssignmentDetails ? CardTitleLineHeight : CardTitleLineHeight + 4);
        panel.Children.Add(new TextBlock
        {
            Text = item.TitleLabel,
            FontSize = titleFontSize,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = titleLines,
            MaxHeight = titleLineHeight * titleLines,
            LineHeight = titleLineHeight,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            Foreground = _textBrush,
            TextAlignment = TextAlignment.Center,
        });

        if (ShowAssignmentDetails)
        {
            AddOptionalLine(panel, item.ProfessorLine, professorLines, wrap: true, compact: compact);
            AddOptionalLine(panel, FormatRoomsForCard(item.RoomsLabel), roomLines, wrap: roomLines != 1, compact: compact);
        }

        var cardGrid = new Grid();
        cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ScaleValue(4)) });
        cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var accent = new Border
        {
            Background = GradeAccentBrush(grade ?? item.Grade),
            CornerRadius = new CornerRadius(ScaleValue(5), ScaleValue(5), 0, 0),
        };
        Grid.SetRow(accent, 0);
        cardGrid.Children.Add(accent);

        Grid.SetRow(panel, 1);
        cardGrid.Children.Add(panel);

        return new Border
        {
            Background = GradeLightBrush(grade ?? item.Grade),
            BorderBrush = GradeAccentBrush(grade ?? item.Grade),
            BorderThickness = new Thickness(ScaleValue(0.75)),
            CornerRadius = new CornerRadius(ScaleValue(7)),
            Margin = new Thickness(ScaleValue(3)),
            Child = cardGrid,
        };
    }

    private void AddOptionalLine(StackPanel panel, string text, int maxLines, bool wrap, bool compact = false)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        var fontSize = ScaleFont(compact ? 6.5 : 7.5);
        var lineHeight = LineHeightFor(
            fontSize,
            authoredFontSize: compact ? 6.5 : 7.5,
            authoredLineHeight: compact ? 8 : CardMetaLineHeight);
        panel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = maxLines,
            MaxHeight = lineHeight * maxLines,
            LineHeight = lineHeight,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            Foreground = _mutedBrush,
            TextAlignment = TextAlignment.Center,
        });
    }

    private static int CardTitleLinesFor(int rowSpan) =>
        SafeCardRowSpan(rowSpan) * MaxCardTitleLinesPerBlock;

    private static int CardProfessorLinesFor(int rowSpan) =>
        SafeCardRowSpan(rowSpan) * MaxCardProfessorLinesPerBlock;

    private static int CardRoomLinesFor(int rowSpan) =>
        SafeCardRowSpan(rowSpan) * MaxCardRoomLinesPerBlock;

    private static int SafeCardRowSpan(int rowSpan) => Math.Max(1, rowSpan);

    private static string FormatRoomsForCard(string? roomsLabel)
    {
        if (string.IsNullOrWhiteSpace(roomsLabel))
            return string.Empty;

        var lines = roomsLabel
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !string.IsNullOrWhiteSpace(line));
        return string.Join(", ", lines);
    }

    private void AddNightSeparatorLineIfNeeded(IReadOnlyList<int> periods, int columnSpan)
    {
        var index = periods.ToList().IndexOf(SchedulePeriods.FirstNightPeriod);
        if (index < 0)
            return;

        var border = new Border
        {
            BorderBrush = _boundaryBrush,
            BorderThickness = new Thickness(0, ScaleValue(NightSeparatorThickness), 0, 0),
            Background = _transparentBrush,
            IsHitTestVisible = false,
        };
        Grid.SetRow(border, index + 2);
        Grid.SetColumn(border, 0);
        Grid.SetColumnSpan(border, columnSpan);
        TimetableRootGrid.Children.Add(border);
    }

    private void AddDayBoundaryLines(IEnumerable<int> startColumns, int rowSpan)
    {
        foreach (var column in startColumns)
        {
            var border = new Border
            {
                BorderBrush = _boundaryBrush,
                BorderThickness = new Thickness(ScaleValue(1), 0, 0, 0),
                Background = _transparentBrush,
                IsHitTestVisible = false,
            };
            Grid.SetRow(border, 0);
            Grid.SetColumn(border, column);
            Grid.SetRowSpan(border, rowSpan);
            TimetableRootGrid.Children.Add(border);
        }
    }

    private void AddEmptyOverlay(int columnSpan, int rowSpan)
    {
        var text = new TextBlock
        {
            Text = "표시할 시간표가 없습니다.",
            Foreground = _mutedBrush,
            FontSize = ScaleFont(13),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        Grid.SetRow(text, 2);
        Grid.SetColumn(text, 2);
        Grid.SetColumnSpan(text, Math.Max(1, columnSpan - 2));
        Grid.SetRowSpan(text, Math.Max(1, rowSpan - 2));
        TimetableRootGrid.Children.Add(text);
    }

    private void RenderGradeLegend()
    {
        GradeLegendPanel.Children.Clear();
        var model = _unifiedModel;
        if (model is null || model.Cells.Count == 0)
        {
            GradeLegendPanel.Visibility = Visibility.Collapsed;
            return;
        }

        var visibleGrades = model.Cells.Select(cell => cell.Grade).ToHashSet();
        var definitions = model.AcademicLevelDefinitions
            .Where(item => visibleGrades.Contains(item.Grade))
            .Concat(visibleGrades
                .Where(grade => model.AcademicLevelDefinitions.All(item => item.Grade != grade))
                .OrderBy(grade => grade)
                .Select(grade => new AcademicLevelDefinition(
                    grade,
                    AcademicLevels.DisplayName(grade),
                    "#ECECE6",
                    AcademicLevelKind.Undergraduate,
                    grade)))
            .ToList();
        foreach (var definition in definitions)
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = ScaleValue(5),
                VerticalAlignment = VerticalAlignment.Center,
            };
            row.Children.Add(new Border
            {
                Width = ScaleValue(12),
                Height = ScaleValue(12),
                CornerRadius = new CornerRadius(ScaleValue(3)),
                Background = GradeLightBrush(definition.Grade),
                BorderBrush = GradeAccentBrush(definition.Grade),
                BorderThickness = new Thickness(1),
            });
            row.Children.Add(new TextBlock
            {
                Text = definition.DisplayName,
                Foreground = _mutedBrush,
                FontSize = ScaleFont(10),
                VerticalAlignment = VerticalAlignment.Center,
            });
            GradeLegendPanel.Children.Add(row);
        }
        GradeLegendPanel.Visibility = GradeLegendPanel.Children.Count > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private static string DayLabel(int day) =>
        day >= 0 && day < DayNames.Length ? DayNames[day] : day.ToString();

    private double ScaleValue(double value) => Math.Round(value * _zoomScale * _fitWidthScale, 2);

    // Text follows the app-wide monitor scale (UiScale) on top of the grid's own zoom.
    private double ScaleFont(double value) => Math.Max(6, Math.Round(ScaleValue(value) * UiScale.Factor, 2));

    // Line height keeps the authored line/font ratio of the font size actually used. ScaleFont
    // never goes below 6px, so at small preview zoom a zoom-scaled line height would be shorter
    // than the text and stacked lines would overlap.
    private static double LineHeightFor(double fontSize, double authoredFontSize, double authoredLineHeight) =>
        Math.Round(fontSize * authoredLineHeight / authoredFontSize, 2);

    private static string WpfTimeRange(int period) => $"{8 + period:00}:00~{9 + period:00}:00";

    private SolidColorBrush GradeBaseBrush(int? grade) => new(GradeBaseColor(grade));

    private SolidColorBrush GradeLightBrush(int? grade)
    {
        var selected = GradeSelectedColor(grade);
        return new SolidColorBrush(IsDarkPalette()
            ? Blend(EmptyColor(), selected, 0.20)
            : Blend(selected, Color.FromArgb(255, 255, 255, 255), 0.20));
    }

    private SolidColorBrush GradeAccentBrush(int? grade)
    {
        var color = GradeSelectedColor(grade);
        return new SolidColorBrush(IsDarkPalette()
            ? Blend(EmptyColor(), color, 0.45)
            : Color.FromArgb(color.A, Clamp(color.R * 0.72), Clamp(color.G * 0.72), Clamp(color.B * 0.72)));
    }

    private Color GradeBaseColor(int? grade)
    {
        var selected = GradeSelectedColor(grade);
        return IsDarkPalette() ? Blend(EmptyColor(), selected, 0.30) : selected;
    }

    private Color GradeSelectedColor(int? grade)
    {
        var definition = _unifiedModel?.AcademicLevelDefinitions.FirstOrDefault(item => item.Grade == grade);
        if (definition != null && TryParseRgb(definition.ColorHex, out var configured))
            return configured;

        var key = grade switch
        {
            1 => "TimetableGrade1Brush",
            2 => "TimetableGrade2Brush",
            3 => "TimetableGrade3Brush",
            4 => "TimetableGrade4Brush",
            AcademicLevels.GraduateGrade => "TimetableGradeGraduateBrush",
            _ => "TimetableGradeDefaultBrush",
        };
        return ThemeBrushes.Get(this, key) is SolidColorBrush brush
            ? brush.Color
            : Color.FromArgb(255, 236, 236, 230);
    }

    private Color EmptyColor() => _emptyBrush is SolidColorBrush brush
        ? brush.Color
        : Color.FromArgb(255, 28, 32, 26);

    private bool IsDarkPalette()
    {
        var color = EmptyColor();
        return color.R + color.G + color.B < 384;
    }

    private static bool TryParseRgb(string? value, out Color color)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length == 7
            && text[0] == '#'
            && byte.TryParse(text.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var red)
            && byte.TryParse(text.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var green)
            && byte.TryParse(text.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var blue))
        {
            color = Color.FromArgb(255, red, green, blue);
            return true;
        }

        color = default;
        return false;
    }

    private void ApplyThemeBrushes()
    {
        _headerBrush = ThemeBrushes.Get(this, "TimetableHeaderBrush");
        _lineBrush = ThemeBrushes.Get(this, "TimetableLineBrush");
        _boundaryBrush = ThemeBrushes.Get(this, "TimetableBoundaryBrush");
        _mutedBrush = ThemeBrushes.Get(this, "InkMutedBrush");
        _textBrush = ThemeBrushes.Get(this, "InkBrush");
        _emptyBrush = ThemeBrushes.Get(this, "TimetableEmptyBrush");
        _selectedBrush = ThemeBrushes.Get(this, "TimetableSelectedBrush");
        _movableBrush = ThemeBrushes.Get(this, "SuccessSurfaceBrush");
        _warningBrush = ThemeBrushes.Get(this, "ErrorSurfaceBrush");
        _blockedBrush = ThemeBrushes.Get(this, "ErrorSurfaceBrush");
        _movableOverlayBorderBrush = ThemeBrushes.Get(this, "SuccessBrush");
        _blockedOverlayBorderBrush = ThemeBrushes.Get(this, "ErrorBrush");
        _violationTextBrush = ThemeBrushes.Get(this, "ErrorBrush");
        _courseBlockBorderBrush = ThemeBrushes.Get(this, "TimetableBlockBorderBrush");
    }

    private static Color Blend(Color source, Color target, double ratio) =>
        Color.FromArgb(
            source.A,
            Clamp(source.R + (target.R - source.R) * ratio),
            Clamp(source.G + (target.G - source.G) * ratio),
            Clamp(source.B + (target.B - source.B) * ratio));

    private static byte Clamp(double value) => (byte)Math.Clamp(Math.Round(value), byte.MinValue, byte.MaxValue);

    private static string AssignmentTitle(CellAssignment item) => item.TitleLabel;
}

public sealed record TimetableGridCellTappedEventArgs(
    int Day,
    int Period,
    int Grade,
    int SubColumnIdx,
    CellAssignment? Assignment);

public sealed record TimetableGridCellDropEventArgs(
    TimetableGridCellTappedEventArgs Source,
    TimetableGridCellTappedEventArgs Target);
