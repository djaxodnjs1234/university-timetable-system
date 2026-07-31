using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel.Services;
using Windows.UI;

namespace TimetableScheduler.Services;

public sealed class WinUiConflictDialogService : IConflictDialogService
{
    private bool _isDialogOpen;

    public bool ConfirmDespiteConflicts(IReadOnlyList<ConflictItem> newConflicts) => true;

    public bool ConfirmDespiteConflicts(
        IReadOnlyList<ConflictItem> newConflicts,
        ConflictSelectionContext? selection) => true;

    public bool ConfirmSaveDespiteConflicts(IReadOnlyList<ConflictItem> conflicts) => true;

    public bool ConfirmDiscardChanges() => true;

    public void ShowBlockingConflicts(string title, IReadOnlyList<ConflictItem> conflicts) =>
        ShowValidationResult(title, "제약조건 위반 Error가 남아 있습니다.", conflicts);

    public void ShowValidationResult(string title, string message, IReadOnlyList<ConflictItem> conflicts) =>
        ShowValidationResult(title, message, conflicts, Array.Empty<ValidationCheckItem>());

    public void ShowValidationResult(
        string title,
        string message,
        IReadOnlyList<ConflictItem> conflicts,
        IReadOnlyList<ValidationCheckItem> checks)
    {
        if (App.MainWindow?.Content is not FrameworkElement root || root.XamlRoot is null)
            return;

        root.DispatcherQueue.TryEnqueue(async () =>
        {
            if (_isDialogOpen)
                return;

            _isDialogOpen = true;
            try
            {
                var dialog = new ContentDialog
                {
                    Title = title,
                    PrimaryButtonText = "확인",
                    DefaultButton = ContentDialogButton.Primary,
                    XamlRoot = root.XamlRoot,
                    Content = BuildValidationContent(message, conflicts, checks),
                };
                await dialog.ShowAsync();
            }
            catch (Exception ex)
            {
                App.ReportUnhandledException(ex, "전체 검증 표시 오류");
            }
            finally
            {
                _isDialogOpen = false;
            }
        });
    }

    private static UIElement BuildValidationContent(
        string message,
        IReadOnlyList<ConflictItem> conflicts,
        IReadOnlyList<ValidationCheckItem> checks)
    {
        var panel = new StackPanel
        {
            Spacing = 10,
            MinWidth = 420,
            MaxWidth = 680,
        };
        panel.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
        });

        if (checks.Count > 0)
        {
            panel.Children.Add(BuildValidationCheckList(checks));
        }
        else if (conflicts.Count > 0)
        {
            panel.Children.Add(BuildConflictList(conflicts));
        }

        return panel;
    }

    private static ScrollViewer BuildValidationCheckList(IReadOnlyList<ValidationCheckItem> checks)
    {
        var items = new StackPanel();
        foreach (var check in checks)
            items.Children.Add(BuildValidationCheckRow(check));

        return new ScrollViewer
        {
            MaxHeight = 460,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = items,
        };
    }

    private static Border BuildValidationCheckRow(ValidationCheckItem check)
    {
        var accent = check.IsNormal
            ? Color.FromArgb(255, 0x1B, 0x7F, 0x3A)
            : Color.FromArgb(255, 0xBA, 0x1A, 0x1A);
        var background = check.IsNormal
            ? Color.FromArgb(255, 0xF1, 0xFA, 0xF3)
            : Color.FromArgb(255, 0xFF, 0xF8, 0xF8);
        var accentBrush = new SolidColorBrush(accent);
        var header = BuildValidationCheckHeader(check, accentBrush);
        UIElement child = check.IsNormal
            ? header
            : new Expander
            {
                Header = header,
                Content = BuildValidationCheckDetails(check),
                IsExpanded = false,
            };

        var row = new Border
        {
            Background = new SolidColorBrush(background),
            BorderBrush = accentBrush,
            BorderThickness = new Thickness(4, 1, 1, 1),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 0, 0, 6),
            Child = child,
        };
        if (!string.IsNullOrWhiteSpace(check.Tooltip))
            ToolTipService.SetToolTip(row, check.Tooltip);

        return row;
    }

    private static Grid BuildValidationCheckHeader(ValidationCheckItem check, Brush accentBrush)
    {
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var textPanel = new StackPanel();
        var titlePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
        };
        titlePanel.Children.Add(new TextBlock
        {
            Text = check.Name,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        });
        if (!string.IsNullOrWhiteSpace(check.CountText))
        {
            titlePanel.Children.Add(new TextBlock
            {
                Text = check.CountText,
                Foreground = new SolidColorBrush(Color.FromArgb(255, 128, 128, 128)),
                FontSize = 12,
                Margin = new Thickness(8, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        textPanel.Children.Add(titlePanel);
        if (!string.IsNullOrWhiteSpace(check.Detail))
        {
            textPanel.Children.Add(new TextBlock
            {
                Text = check.Detail,
                Foreground = new SolidColorBrush(Color.FromArgb(255, 96, 96, 96)),
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            });
        }

        header.Children.Add(textPanel);
        if (check.IsNormal)
        {
            var status = new TextBlock
            {
                Text = check.StatusText,
                Foreground = accentBrush,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(14, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(status, 1);
            header.Children.Add(status);
        }

        return header;
    }

    private static StackPanel BuildValidationCheckDetails(ValidationCheckItem check)
    {
        var details = new StackPanel
        {
            Margin = new Thickness(0, 8, 0, 0),
        };

        if (!string.IsNullOrWhiteSpace(check.Detail))
        {
            details.Children.Add(new TextBlock
            {
                Text = check.Detail,
                Foreground = new SolidColorBrush(Color.FromArgb(255, 96, 96, 96)),
                Margin = new Thickness(0, 0, 0, 6),
                TextWrapping = TextWrapping.Wrap,
            });
        }

        if (check.DetailConflicts.Count == 0)
        {
            details.Children.Add(new TextBlock
            {
                Text = "상세 위반 항목은 별도로 기록되지 않은 검증 항목입니다.",
                Foreground = new SolidColorBrush(Color.FromArgb(255, 96, 96, 96)),
                TextWrapping = TextWrapping.Wrap,
            });
            return details;
        }

        foreach (var conflict in check.DetailConflicts)
            details.Children.Add(BuildConflictBlock(conflict, locationFirst: true));
        return details;
    }

    private static ScrollViewer BuildConflictList(IReadOnlyList<ConflictItem> conflicts)
    {
        var items = new StackPanel();
        foreach (var conflict in conflicts)
            items.Children.Add(BuildConflictBlock(conflict, locationFirst: false));

        return new ScrollViewer
        {
            MaxHeight = 336,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = items,
        };
    }

    private static Border BuildConflictBlock(ConflictItem conflict, bool locationFirst)
    {
        var accentBrush = new SolidColorBrush(Color.FromArgb(255, 0xBA, 0x1A, 0x1A));
        var stack = new StackPanel();
        if (locationFirst)
        {
            AddLine(stack, "위치:", BuildConflictLocationText(conflict), accentBrush, FontWeights.SemiBold);
            AddLine(stack, "사유:", KoreanLabel(conflict.Type), accentBrush, FontWeights.SemiBold);
        }

        foreach (var line in conflict.Description.Split(
                     new[] { "\r\n", "\n" },
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            AddLine(stack, locationFirst ? "상세:" : "사유:", line, accentBrush, FontWeights.Normal);

        return new Border
        {
            MinHeight = 78,
            Background = new SolidColorBrush(Color.FromArgb(255, 0xFF, 0xF8, 0xF8)),
            BorderBrush = accentBrush,
            BorderThickness = new Thickness(4, 1, 1, 1),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 0, 0, 6),
            Child = stack,
        };
    }

    private static void AddLine(
        Panel stack,
        string label,
        string text,
        Brush valueBrush,
        Windows.UI.Text.FontWeight valueWeight)
    {
        var row = new Grid { Margin = new Thickness(0, 1, 0, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var accentBrush = new SolidColorBrush(Color.FromArgb(255, 0xBA, 0x1A, 0x1A));
        row.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = accentBrush,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 6, 0),
        });
        var value = new TextBlock
        {
            Text = text,
            Foreground = valueBrush,
            FontWeight = valueWeight,
            TextWrapping = TextWrapping.Wrap,
        };
        Grid.SetColumn(value, 1);
        row.Children.Add(value);
        stack.Children.Add(row);
    }

    private static string BuildConflictLocationText(ConflictItem conflict)
    {
        var locations = (conflict.Assignments ?? Array.Empty<SolutionAssignment>())
            .GroupBy(assignment => assignment.Day)
            .OrderBy(group => group.Key)
            .Select(group =>
            {
                var periods = group
                    .Select(assignment => assignment.Period)
                    .Distinct()
                    .OrderBy(period => period)
                    .ToList();
                return periods.Count == 0
                    ? ""
                    : $"{DayName(group.Key)} {FormatPeriodRange(periods[0], periods[^1])}";
            })
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return locations.Count > 0
            ? string.Join(", ", locations)
            : $"{DayName(conflict.Day)} {conflict.Period}교시";
    }

    private static string FormatPeriodRange(int startPeriod, int endPeriod) =>
        startPeriod == endPeriod
            ? $"{startPeriod}교시"
            : $"{startPeriod}~{endPeriod}교시";

    private static string DayName(int day) => day switch
    {
        0 => "월",
        1 => "화",
        2 => "수",
        3 => "목",
        4 => "금",
        _ => "?",
    };

    private static string KoreanLabel(ConflictType type) => type switch
    {
        ConflictType.RoomConflict => "강의실 중복",
        ConflictType.ProfessorConflict => "교수 중복",
        ConflictType.ProfUnavailable => "교수 불가시간",
        ConflictType.LunchConflict => "점심시간 배치",
        ConflictType.SectionConflict => "분반 중복",
        ConflictType.GradeConflict => "학년 중복",
        ConflictType.FixedRoomViolation => "고정 강의실 위반",
        ConflictType.CourseUnavailableRoomViolation => "불가 강의실 위반",
        ConflictType.FixedTimeViolation => "고정시간 이탈",
        ConflictType.BlockStartViolation => "블록 시작 교시",
        ConflictType.SameCourseSameDayConflict => "같은 요일 중복",
        ConflictType.ProfRoomInconsistent => "강의실 불일치",
        ConflictType.AcademicLevelTimeBandViolation => "시간대 위반",
        ConflictType.RetakeConflict => "재수강생 고려",
        ConflictType.CourseRoomInconsistent => "교과목별 동일 강의실",
        _ => "제약조건 위반",
    };
}
