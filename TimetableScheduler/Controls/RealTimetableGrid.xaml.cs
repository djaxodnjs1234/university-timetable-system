using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel.Grid;
using Windows.UI;

namespace TimetableScheduler.Controls;

public sealed partial class RealTimetableGrid : UserControl
{
    private const double MinZoomScale = 0.5;
    private const double MaxZoomScale = 2.0;
    private const double PeriodColumnWidth = 40;
    private const double TimeColumnWidth = 82;
    private const double DayColumnWidth = 68;
    private const double HeaderRowHeight = 24;
    private const double GradeHeaderRowHeight = 4;
    private const double PeriodRowHeight = 52;
    private const double NightSeparatorThickness = 3;

    private static readonly string[] DayNames = { "월", "화", "수", "목", "금" };
    private readonly SolidColorBrush _headerBrush = new(Color.FromArgb(255, 248, 248, 248));
    private readonly SolidColorBrush _lineBrush = new(Color.FromArgb(255, 236, 239, 243));
    private readonly SolidColorBrush _boundaryBrush = new(Color.FromArgb(255, 148, 163, 184));
    private readonly SolidColorBrush _mutedBrush = new(Color.FromArgb(255, 100, 116, 139));
    private readonly SolidColorBrush _textBrush = new(Color.FromArgb(255, 17, 24, 39));
    private readonly SolidColorBrush _emptyBrush = new(Color.FromArgb(255, 255, 255, 255));
    private readonly SolidColorBrush _selectedBrush = new(Color.FromArgb(255, 219, 234, 254));
    private readonly SolidColorBrush _movableBrush = new(Color.FromArgb(255, 232, 245, 233));
    private readonly SolidColorBrush _warningBrush = new(Color.FromArgb(255, 255, 235, 238));
    private readonly SolidColorBrush _blockedBrush = new(Color.FromArgb(255, 255, 235, 238));
    private readonly SolidColorBrush _violationTextBrush = new(Color.FromArgb(255, 186, 26, 26));
    private readonly SolidColorBrush _courseBlockBorderBrush = new(Color.FromArgb(255, 216, 216, 216));
    private readonly SolidColorBrush _transparentBrush = new(Color.FromArgb(0, 255, 255, 255));

    private TimetableGridViewModel? _model;
    private UnifiedTimetableViewModel? _unifiedModel;
    private double _zoomScale = 1.0;

    public event EventHandler<TimetableGridCellTappedEventArgs>? CellTapped;

    public RealTimetableGrid()
    {
        InitializeComponent();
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

    public void SetGrid(TimetableGridViewModel? model, string title = "시간표")
    {
        UnsubscribeModels();
        _model = model;
        if (_model is not null)
            _model.Rebuilt += Model_Rebuilt;

        SetTitle(title);
        Render();
    }

    public void SetGrid(UnifiedTimetableViewModel? model, string title = "시간표")
    {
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

    private void Model_Rebuilt(object? sender, EventArgs args) => Render();

    private void Render()
    {
        if (_unifiedModel is not null)
        {
            RenderUnified();
            return;
        }

        RenderSimple();
    }

    private void ResetGrid()
    {
        TimetableRootGrid.Children.Clear();
        TimetableRootGrid.ColumnDefinitions.Clear();
        TimetableRootGrid.RowDefinitions.Clear();
    }

    private void RenderSimple()
    {
        ResetGrid();

        var days = _model?.Days.ToList() ?? Enumerable.Range(0, DayNames.Length).ToList();
        var periods = _model?.Periods.ToList() ?? SchedulePeriods.All.ToList();
        var hasAssignment = _model?.Cells.Any(cell => cell.Items.Count > 0) == true;

        AddLabelColumns();
        foreach (var _ in days)
            TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ScaleValue(DayColumnWidth)) });

        AddRows(periods.Count);
        TimetableRootGrid.MinWidth = ScaleValue(PeriodColumnWidth + TimeColumnWidth + days.Count * DayColumnWidth);

        AddHeaderCell("교시", 0, 0, rowSpan: 2);
        AddHeaderCell("시간", 0, 1, rowSpan: 2);
        for (var dayIndex = 0; dayIndex < days.Count; dayIndex++)
            AddHeaderCell(DayLabel(days[dayIndex]), 0, dayIndex + 2, rowSpan: 2);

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

        AddLabelColumns();
        foreach (var _ in Enumerable.Range(0, totalTimetableColumns))
            TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ScaleValue(DayColumnWidth)) });

        AddRows(periods.Count);
        TimetableRootGrid.MinWidth = ScaleValue(PeriodColumnWidth + TimeColumnWidth + totalTimetableColumns * DayColumnWidth);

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
            AddHeaderCell(DayLabel(dayGroup.Day), 0, column, dayWidth);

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

            AddUnifiedAssignmentCell(cell, periodIndex + 2, targetColumn, periods.Count - periodIndex);
        }

        AddNightSeparatorLineIfNeeded(periods, totalTimetableColumns + 2);
        AddDayBoundaryLines(dayStartColumns, periods.Count + 2);

        if (!hasAssignment)
            AddEmptyOverlay(totalTimetableColumns + 2, periods.Count + 2);
    }

    private void AddLabelColumns()
    {
        TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ScaleValue(PeriodColumnWidth)) });
        TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ScaleValue(TimeColumnWidth)) });
    }

    private void AddRows(int periodCount)
    {
        TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ScaleValue(HeaderRowHeight)) });
        TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ScaleValue(GradeHeaderRowHeight)) });
        foreach (var _ in Enumerable.Range(0, periodCount))
            TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ScaleValue(PeriodRowHeight)) });
    }

    private void AddHeaderCell(string text, int row, int column, int columnSpan = 1, int rowSpan = 1)
    {
        var border = new Border
        {
            Background = _headerBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(0, 0, ScaleValue(1), ScaleValue(1)),
            Child = new TextBlock
            {
                Text = text,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                FontSize = ScaleFont(12),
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
            BorderThickness = new Thickness(0, 0, ScaleValue(1), ScaleValue(1)),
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
        var border = CreateLabelCell(WpfTimeRange(period), fontSize: 10);
        Grid.SetRow(border, row);
        Grid.SetColumn(border, 1);
        TimetableRootGrid.Children.Add(border);
    }

    private Border CreateLabelCell(string text, double fontSize = 11) =>
        new()
        {
            Background = _headerBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(0, 0, ScaleValue(1), ScaleValue(1)),
            Child = new TextBlock
            {
                Text = text,
                FontSize = ScaleFont(fontSize),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Foreground = _mutedBrush,
                TextWrapping = TextWrapping.Wrap,
            }
        };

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
            border.Tapped += (_, _) =>
                CellTapped?.Invoke(
                    this,
                    new TimetableGridCellTappedEventArgs(day, period, targetGrade, subColumnIdx, null));
        }

        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        TimetableRootGrid.Children.Add(border);
    }

    private Border CreateSlotBackground(string text, bool isLunch)
    {
        var border = new Border
        {
            Background = isLunch ? _emptyBrush : new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)),
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(0, 0, ScaleValue(1), ScaleValue(1)),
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

    private void AddUnifiedAssignmentCell(UnifiedCell cell, int row, int column, int remainingRows)
    {
        var item = cell.Assignment;
        var key = new UnifiedCellKey(cell.Day, cell.Period, cell.Grade, cell.SubColumnIdx);
        var rowSpan = Math.Max(1, Math.Min(remainingRows, item.RowSpan));
        var content = new Grid();
        content.Children.Add(CreateAssignmentCard(item, rowSpan, cell.Grade));

        if (_unifiedModel?.ViolationLabels.TryGetValue(key, out var violation) == true
            && !string.IsNullOrWhiteSpace(violation))
        {
            var badge = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, ScaleValue(4), ScaleValue(4)),
                Padding = new Thickness(ScaleValue(4), ScaleValue(1), ScaleValue(4), ScaleValue(1)),
                CornerRadius = new CornerRadius(ScaleValue(3)),
                Background = new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)),
                BorderBrush = _violationTextBrush,
                BorderThickness = new Thickness(ScaleValue(1)),
                Child = new TextBlock
                {
                    Text = violation,
                    FontSize = ScaleFont(8),
                    Foreground = _violationTextBrush,
                    TextAlignment = TextAlignment.Center,
                },
            };
            content.Children.Add(badge);
        }

        var hasOutline = _unifiedModel?.SelectedCell == key
            || (_unifiedModel?.EditStates.TryGetValue(key, out var outlineState) == true
                && outlineState.State == ManualMoveCellState.Blocked);
        var border = new Border
        {
            Margin = new Thickness(ScaleValue(2)),
            Padding = new Thickness(hasOutline ? ScaleValue(1) : 0),
            CornerRadius = new CornerRadius(ScaleValue(5)),
            Background = ResolveUnifiedCellBrush(item, key, cell.Grade),
            BorderBrush = ResolveUnifiedBorderBrush(key),
            BorderThickness = new Thickness(hasOutline ? ScaleValue(2) : 0),
            Child = content,
        };
        border.Tapped += (_, _) =>
            CellTapped?.Invoke(
                this,
                new TimetableGridCellTappedEventArgs(
                    cell.Day,
                    cell.Period,
                    cell.Grade,
                    cell.SubColumnIdx,
                    item));

        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        Grid.SetRowSpan(border, rowSpan);
        TimetableRootGrid.Children.Add(border);
    }

    private Brush ResolveUnifiedBorderBrush(UnifiedCellKey key)
    {
        if (_unifiedModel?.EditStates.TryGetValue(key, out var state) == true
            && state.State == ManualMoveCellState.Blocked)
        {
            return _violationTextBrush;
        }

        return _unifiedModel?.SelectedCell == key
            ? new SolidColorBrush(Color.FromArgb(255, 0, 95, 184))
            : _transparentBrush;
    }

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

    private Border CreateAssignmentCard(CellAssignment item, int rowSpan, int? grade)
    {
        var panel = new StackPanel
        {
            Spacing = ScaleValue(1),
            Margin = new Thickness(ScaleValue(5), ScaleValue(6), ScaleValue(5), ScaleValue(4)),
        };
        panel.Children.Add(new TextBlock
        {
            Text = AssignmentTitle(item),
            FontSize = ScaleFont(11),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = Math.Max(1, rowSpan * 2),
            Foreground = _textBrush,
            TextAlignment = TextAlignment.Center,
        });

        AddOptionalLine(panel, item.ProfessorLine, Math.Max(1, rowSpan * 2));
        AddOptionalLine(panel, item.RoomsLabel.Replace("\n", ", "), Math.Max(1, rowSpan));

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
            BorderBrush = _courseBlockBorderBrush,
            BorderThickness = new Thickness(ScaleValue(1)),
            CornerRadius = new CornerRadius(ScaleValue(5)),
            Child = cardGrid,
        };
    }

    private void AddOptionalLine(StackPanel panel, string text, int maxLines)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        panel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = ScaleFont(7.5),
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = maxLines,
            Foreground = _mutedBrush,
            TextAlignment = TextAlignment.Center,
        });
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
            Background = new SolidColorBrush(Color.FromArgb(0, 255, 255, 255)),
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

    private static string DayLabel(int day) =>
        day >= 0 && day < DayNames.Length ? DayNames[day] : day.ToString();

    private double ScaleValue(double value) => Math.Round(value * _zoomScale, 2);

    private double ScaleFont(double value) => Math.Max(6, ScaleValue(value));

    private static string WpfTimeRange(int period) => $"{8 + period:00}:00~{9 + period:00}:00";

    private SolidColorBrush GradeBaseBrush(int? grade) => new(GradeBaseColor(grade));

    private SolidColorBrush GradeLightBrush(int? grade) =>
        new(Blend(GradeBaseColor(grade), Color.FromArgb(255, 255, 255, 255), 0.2));

    private SolidColorBrush GradeAccentBrush(int? grade)
    {
        var color = GradeBaseColor(grade);
        return new SolidColorBrush(Color.FromArgb(color.A, Clamp(color.R * 0.72), Clamp(color.G * 0.72), Clamp(color.B * 0.72)));
    }

    private static Color GradeBaseColor(int? grade) =>
        grade switch
        {
            1 => Color.FromArgb(255, 255, 249, 196),
            2 => Color.FromArgb(255, 220, 237, 200),
            3 => Color.FromArgb(255, 187, 222, 251),
            4 => Color.FromArgb(255, 255, 205, 210),
            AcademicLevels.GraduateGrade => Color.FromArgb(255, 209, 196, 233),
            _ => Color.FromArgb(255, 248, 248, 248),
        };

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

