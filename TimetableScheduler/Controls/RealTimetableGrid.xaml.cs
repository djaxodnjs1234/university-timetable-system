using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.ViewModel.Grid;
using Windows.UI;

namespace TimetableScheduler.Controls;

public sealed partial class RealTimetableGrid : UserControl
{
    private static readonly string[] DayNames = { "월", "화", "수", "목", "금" };
    private readonly SolidColorBrush _headerBrush = new(Color.FromArgb(255, 247, 249, 252));
    private readonly SolidColorBrush _lineBrush = new(Color.FromArgb(255, 219, 226, 236));
    private readonly SolidColorBrush _mutedBrush = new(Color.FromArgb(255, 100, 116, 139));
    private readonly SolidColorBrush _textBrush = new(Color.FromArgb(255, 15, 23, 42));
    private readonly SolidColorBrush _classBrush = new(Color.FromArgb(255, 222, 235, 255));
    private readonly SolidColorBrush _fixedClassBrush = new(Color.FromArgb(255, 220, 252, 231));
    private readonly SolidColorBrush _schoolFixedBrush = new(Color.FromArgb(255, 254, 243, 199));
    private readonly SolidColorBrush _emptyBrush = new(Color.FromArgb(255, 248, 250, 252));
    private readonly SolidColorBrush _selectedBrush = new(Color.FromArgb(255, 219, 234, 254));
    private readonly SolidColorBrush _movableBrush = new(Color.FromArgb(255, 220, 252, 231));
    private readonly SolidColorBrush _warningBrush = new(Color.FromArgb(255, 255, 237, 213));
    private readonly SolidColorBrush _blockedBrush = new(Color.FromArgb(255, 254, 226, 226));
    private readonly SolidColorBrush _violationBrush = new(Color.FromArgb(255, 255, 241, 242));

    private TimetableGridViewModel? _model;
    private UnifiedTimetableViewModel? _unifiedModel;

    public event EventHandler<TimetableGridCellTappedEventArgs>? CellTapped;

    public RealTimetableGrid()
    {
        InitializeComponent();
    }

    public void SetGrid(TimetableGridViewModel? model, string title = "시간표")
    {
        UnsubscribeModels();
        _model = model;
        if (_model is not null)
            _model.Rebuilt += Model_Rebuilt;

        TitleText.Text = title;
        Render();
    }

    public void SetGrid(UnifiedTimetableViewModel? model, string title = "시간표")
    {
        UnsubscribeModels();
        _unifiedModel = model;
        if (_unifiedModel is not null)
            _unifiedModel.Rebuilt += Model_Rebuilt;

        TitleText.Text = title;
        Render();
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

    private void RenderSimple()
    {
        TimetableRootGrid.Children.Clear();
        TimetableRootGrid.ColumnDefinitions.Clear();
        TimetableRootGrid.RowDefinitions.Clear();

        var days = _model?.Days.ToList() ?? Enumerable.Range(0, DayNames.Length).ToList();
        var periods = _model?.Periods.ToList() ?? Enumerable.Range(1, 9).ToList();
        var hasAssignment = _model?.Cells.Any(cell => cell.Items.Count > 0) == true;

        TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
        foreach (var _ in days)
            TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 132 });

        TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
        foreach (var _ in periods)
            TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(76) });

        AddHeaderCell("", 0, 0);
        for (var dayIndex = 0; dayIndex < days.Count; dayIndex++)
            AddHeaderCell(DayLabel(days[dayIndex]), 0, dayIndex + 1);

        for (var periodIndex = 0; periodIndex < periods.Count; periodIndex++)
        {
            var period = periods[periodIndex];
            var row = periodIndex + 1;
            AddPeriodCell($"{period}교시", row);

            for (var dayIndex = 0; dayIndex < days.Count; dayIndex++)
            {
                var day = days[dayIndex];
                var cell = _model?.CellAt(day, period);
                AddSlotBackground(cell?.IsLunch == true ? "점심" : "", row, dayIndex + 1, cell?.IsLunch == true);

                if (cell is null || cell.IsLunch || cell.Items.Count == 0)
                    continue;

                AddAssignmentCell(cell, row, dayIndex + 1, periods.Count - periodIndex);
            }
        }

        if (!hasAssignment)
            AddEmptyOverlay(days.Count + 1, periods.Count + 1);
    }

    private void RenderUnified()
    {
        TimetableRootGrid.Children.Clear();
        TimetableRootGrid.ColumnDefinitions.Clear();
        TimetableRootGrid.RowDefinitions.Clear();

        var model = _unifiedModel!;
        var dayGroups = model.DayGroups.Count == 0
            ? Enumerable.Range(0, DayNames.Length)
                .Select(day => new DayGroup(day, new[] { new GradeColumn(null, 1) }))
                .ToList()
            : model.DayGroups.ToList();
        var periods = model.Periods.ToList();
        var hasAssignment = model.Cells.Count > 0;
        var totalTimetableColumns = dayGroups.Sum(day => Math.Max(1, day.TotalWidth));

        TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
        foreach (var _ in Enumerable.Range(0, totalTimetableColumns))
            TimetableRootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132), MinWidth = 112 });

        TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
        TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
        foreach (var _ in periods)
            TimetableRootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(76) });

        AddHeaderCell("", 0, 0, rowSpan: 2);

        var column = 1;
        var columnLookup = new Dictionary<UnifiedCellKey, int>();
        var columnSlots = new Dictionary<int, (int Day, int? Grade, int SubColumnIdx)>();
        foreach (var dayGroup in dayGroups)
        {
            var dayWidth = Math.Max(1, dayGroup.TotalWidth);
            AddHeaderCell(DayLabel(dayGroup.Day), 0, column, dayWidth);

            foreach (var gradeColumn in dayGroup.Grades)
            {
                var width = Math.Max(1, gradeColumn.Width);
                for (var subColumn = 0; subColumn < width; subColumn++)
                {
                    AddHeaderCell(GradeLabel(gradeColumn.Grade, subColumn, width), 1, column);
                    columnSlots[column] = (dayGroup.Day, gradeColumn.Grade, subColumn);
                    if (gradeColumn.Grade is int grade)
                        foreach (var period in periods)
                            columnLookup[new UnifiedCellKey(dayGroup.Day, period, grade, subColumn)] = column;
                    column++;
                }
            }
        }

        for (var periodIndex = 0; periodIndex < periods.Count; periodIndex++)
        {
            var period = periods[periodIndex];
            var row = periodIndex + 2;
            AddPeriodCell($"{period}교시", row);

            for (var gridColumn = 1; gridColumn <= totalTimetableColumns; gridColumn++)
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

        if (!hasAssignment)
            AddEmptyOverlay(totalTimetableColumns + 1, periods.Count + 2);
    }

    private void AddHeaderCell(string text, int row, int column, int columnSpan = 1, int rowSpan = 1)
    {
        var border = new Border
        {
            Background = _headerBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(0, 0, 1, 1),
            Child = new TextBlock
            {
                Text = text,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = _textBrush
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

    private void AddPeriodCell(string text, int row)
    {
        var border = new Border
        {
            Background = _headerBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(0, 0, 1, 1),
            Child = new TextBlock
            {
                Text = text,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = _mutedBrush
            }
        };

        Grid.SetRow(border, row);
        Grid.SetColumn(border, 0);
        TimetableRootGrid.Children.Add(border);
    }

    private void AddSlotBackground(string text, int row, int column, bool isLunch)
    {
        var border = new Border
        {
            Background = isLunch ? _emptyBrush : new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)),
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(0, 0, 1, 1)
        };

        if (!string.IsNullOrWhiteSpace(text))
        {
            border.Child = new TextBlock
            {
                Text = text,
                Foreground = _mutedBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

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
        var border = new Border
        {
            Background = isLunch ? _emptyBrush : new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)),
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(0, 0, 1, 1)
        };

        if (grade is int targetGrade)
        {
            border.Tapped += (_, _) =>
                CellTapped?.Invoke(
                    this,
                    new TimetableGridCellTappedEventArgs(day, period, targetGrade, subColumnIdx, null));
        }

        if (!string.IsNullOrWhiteSpace(text))
        {
            border.Child = new TextBlock
            {
                Text = text,
                Foreground = _mutedBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        TimetableRootGrid.Children.Add(border);
    }

    private void AddAssignmentCell(SlotCellViewModel cell, int row, int column, int remainingRows)
    {
        var rowSpan = Math.Max(1, Math.Min(remainingRows, cell.Items.Max(item => item.RowSpan)));
        var panel = new StackPanel { Spacing = 4 };
        foreach (var item in cell.Items)
            panel.Children.Add(CreateAssignmentCard(item));

        var border = new Border
        {
            Margin = new Thickness(4),
            Padding = new Thickness(6),
            CornerRadius = new CornerRadius(6),
            Background = cell.Items.Any(item => item.IsSchoolFixed)
                ? _schoolFixedBrush
                : cell.Items.Any(item => item.IsFixed) ? _fixedClassBrush : _classBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(1),
            Child = panel
        };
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
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(CreateAssignmentCard(item));

        if (_unifiedModel?.ViolationLabels.TryGetValue(key, out var violation) == true
            && !string.IsNullOrWhiteSpace(violation))
        {
            panel.Children.Add(new TextBlock
            {
                Text = violation,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromArgb(255, 185, 28, 28))
            });
        }

        var border = new Border
        {
            Margin = new Thickness(4),
            Padding = new Thickness(6),
            CornerRadius = new CornerRadius(6),
            Background = ResolveUnifiedCellBrush(item, key),
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(1),
            Child = panel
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

    private Brush ResolveUnifiedCellBrush(CellAssignment item, UnifiedCellKey key)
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
                _ => BaseAssignmentBrush(item),
            };
        }
        if (_unifiedModel?.ViolationLabels.ContainsKey(key) == true)
            return _violationBrush;

        return BaseAssignmentBrush(item);
    }

    private Brush BaseAssignmentBrush(CellAssignment item) =>
        item.IsSchoolFixed
            ? _schoolFixedBrush
            : item.IsFixed ? _fixedClassBrush : _classBrush;

    private StackPanel CreateAssignmentCard(CellAssignment item)
    {
        var panel = new StackPanel { Spacing = 2 };
        panel.Children.Add(new TextBlock
        {
            Text = AssignmentTitle(item),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Foreground = _textBrush
        });

        AddOptionalLine(panel, item.CourseType);
        AddOptionalLine(panel, item.ProfessorLine);
        AddOptionalLine(panel, item.RoomsLabel.Replace("\n", ", "));
        return panel;
    }

    private void AddOptionalLine(StackPanel panel, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        panel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = _mutedBrush
        });
    }

    private void AddEmptyOverlay(int columnSpan, int rowSpan)
    {
        var text = new TextBlock
        {
            Text = "표시할 시간표가 없습니다.",
            Foreground = _mutedBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        Grid.SetRow(text, 1);
        Grid.SetColumn(text, 1);
        Grid.SetColumnSpan(text, Math.Max(1, columnSpan - 1));
        Grid.SetRowSpan(text, Math.Max(1, rowSpan - 1));
        TimetableRootGrid.Children.Add(text);
    }

    private static string DayLabel(int day) =>
        day >= 0 && day < DayNames.Length ? DayNames[day] : day.ToString();

    private static string GradeLabel(int? grade, int subColumn, int width)
    {
        if (grade is not int value)
            return "전체";

        return width > 1 ? $"{value}학년 {subColumn + 1}" : $"{value}학년";
    }

    private static string AssignmentTitle(CellAssignment item)
    {
        var section = item.ShowSectionLabel && item.Section >= 1
            ? $" {((char)('A' + item.Section - 1))}"
            : "";
        var fixedPrefix = item.IsSchoolFixed ? "[고정] " : item.IsFixed ? "★ " : "";
        return $"{fixedPrefix}{item.CourseName}{section}";
    }
}

public sealed record TimetableGridCellTappedEventArgs(
    int Day,
    int Period,
    int Grade,
    int SubColumnIdx,
    CellAssignment? Assignment);
