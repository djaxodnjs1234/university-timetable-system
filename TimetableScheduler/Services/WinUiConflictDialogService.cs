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
        checks = checks.Where(check => !check.IsNormal).ToArray();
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
                    Content = BuildValidationContent(root, message, conflicts, checks),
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
        FrameworkElement themeSource,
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
            panel.Children.Add(BuildValidationCheckList(themeSource, checks));
        }
        else if (conflicts.Count > 0)
        {
            panel.Children.Add(BuildConflictList(themeSource, conflicts));
        }

        return panel;
    }

    private static ScrollViewer BuildValidationCheckList(
        FrameworkElement themeSource,
        IReadOnlyList<ValidationCheckItem> checks)
    {
        var items = new StackPanel();
        foreach (var check in checks)
            items.Children.Add(BuildValidationCheckRow(themeSource, check));

        return new ScrollViewer
        {
            MaxHeight = 460,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = items,
        };
    }

    private static Border BuildValidationCheckRow(FrameworkElement themeSource, ValidationCheckItem check)
    {
        var header = BuildValidationCheckHeader(themeSource, check);
        UIElement child;
        if (check.IsNormal)
        {
            child = header;
        }
        else
        {
            child = new Expander
            {
                Header = header,
                Content = BuildValidationCheckDetails(themeSource, check),
                IsExpanded = false,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
                BorderThickness = new Thickness(0),
            };
        }

        var row = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
            BorderBrush = ThemeBrushes.Get(themeSource, "BorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 0, 0, 6),
            Child = child,
        };
        if (!string.IsNullOrWhiteSpace(check.Tooltip))
            ToolTipService.SetToolTip(row, check.Tooltip);

        return row;
    }

    private static Grid BuildValidationCheckHeader(
        FrameworkElement themeSource,
        ValidationCheckItem check)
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
            FontFamily = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["AppFontRegular"],
            FontSize = UiScale.Font(14),
            FontWeight = FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap,
        });
        if (!string.IsNullOrWhiteSpace(check.CountText))
        {
            titlePanel.Children.Add(new TextBlock
            {
                Text = check.CountText,
                Foreground = ThemeBrushes.Get(themeSource, "InkMutedBrush"),
                FontSize = UiScale.Font(12),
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
                Foreground = ThemeBrushes.Get(themeSource, "InkSecondaryBrush"),
                FontFamily = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["AppFontRegular"],
                FontSize = UiScale.Font(12),
                FontWeight = FontWeights.Normal,
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            });
        }

        header.Children.Add(textPanel);
        if (check.IsNormal || check.WarningCount > 0 && check.ErrorCount == 0)
        {
            var status = new TextBlock
            {
                Text = check.StatusText,
                Foreground = ThemeBrushes.Get(themeSource, "InkSecondaryBrush"),
                FontFamily = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["AppFontRegular"],
                FontWeight = FontWeights.Normal,
                Margin = new Thickness(14, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(status, 1);
            header.Children.Add(status);
        }

        return header;
    }

    private static StackPanel BuildValidationCheckDetails(
        FrameworkElement themeSource,
        ValidationCheckItem check)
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
                Foreground = ThemeBrushes.Get(themeSource, "InkSecondaryBrush"),
                FontFamily = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["AppFontRegular"],
                Margin = new Thickness(0, 0, 0, 6),
                FontSize = UiScale.Font(12),
                FontWeight = FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
            });
        }

        if (check.DetailConflicts.Count == 0)
        {
            details.Children.Add(new TextBlock
            {
                Text = "상세 위반 항목은 별도로 기록되지 않은 검증 항목입니다.",
                Foreground = ThemeBrushes.Get(themeSource, "InkSecondaryBrush"),
                FontFamily = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["AppFontRegular"],
                FontSize = UiScale.Font(12),
                FontWeight = FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
            });
            return details;
        }

        foreach (var conflict in check.DetailConflicts)
            details.Children.Add(BuildConflictBlock(themeSource, conflict, locationFirst: true));
        return details;
    }

    private static ScrollViewer BuildConflictList(
        FrameworkElement themeSource,
        IReadOnlyList<ConflictItem> conflicts)
    {
        var items = new StackPanel();
        foreach (var conflict in conflicts)
            items.Children.Add(BuildConflictBlock(themeSource, conflict, locationFirst: false));

        return new ScrollViewer
        {
            MaxHeight = 336,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = items,
        };
    }

    private static Border BuildConflictBlock(
        FrameworkElement themeSource,
        ConflictItem conflict,
        bool locationFirst)
    {
        var stack = new StackPanel();
        if (locationFirst)
        {
            AddLine(themeSource, stack, "위치:", BuildConflictLocationText(conflict));
            AddLine(themeSource, stack, "사유:", KoreanLabel(conflict.Type));
        }

        foreach (var line in conflict.Description.Split(
                     new[] { "\r\n", "\n" },
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            AddLine(themeSource, stack, locationFirst ? "상세:" : "사유:", line);

        stack.Margin = new Thickness(0, 0, 0, 6);
        return new Border { Child = stack };
    }

    private static void AddLine(
        FrameworkElement themeSource,
        Panel stack,
        string label,
        string text)
    {
        var row = new Grid { Margin = new Thickness(0, 1, 0, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = ThemeBrushes.Get(themeSource, "InkMutedBrush"),
            FontFamily = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["AppFontRegular"],
            FontSize = UiScale.Font(12),
            FontWeight = FontWeights.Normal,
            Margin = new Thickness(0, 0, 6, 0),
        });
        var value = new TextBlock
        {
            Text = text,
            Foreground = ThemeBrushes.Get(themeSource, "InkBrush"),
            FontFamily = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["AppFontRegular"],
            FontSize = UiScale.Font(12),
            FontWeight = FontWeights.Normal,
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
        ConflictType.RoomUnavailable => "강의실 불가시간",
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
        ConflictType.RetakeConflict => "학년별 전필 충돌 회피",
        ConflictType.CourseRoomInconsistent => "교과목별 동일 강의실",
        _ => "제약조건 위반",
    };
}
