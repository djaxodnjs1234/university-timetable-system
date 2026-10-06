using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;

namespace TimetableScheduler.Views.Pages;

public sealed partial class ProjectReadinessPage : Page
{
    private readonly SchedulerAppContext _context = App.GetRequiredService<SchedulerAppContext>();

    public ProjectReadinessPage()
    {
        InitializeComponent();
        NavigationIntent.Attach(this);
        ActualThemeChanged += (_, _) => BuildChecklist();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _context.RefreshWorkspace(force: true);
        BuildChecklist();
    }

    /// <summary>
    /// The reference shows readiness as a checklist rather than a row of shortcut cards.
    /// Each step reports whether the data it needs actually exists.
    /// </summary>
    private void BuildChecklist()
    {
        ReadinessStepsPanel.Children.Clear();

        var courses = _context.Workspace.Courses.Count;
        var professors = _context.Workspace.Professors.Count(professor => professor.IsActive);
        var rooms = _context.Workspace.Rooms.Count;
        var blockingIssues = _context.GetReadinessIssues(force: true).Count(issue => issue.BlocksSave);

        var steps = new List<ChecklistStep>
        {
            new("교과목 입력", courses > 0,
                courses > 0 ? $"교과목 {courses}개가 등록되어 있습니다." : "등록된 교과목이 없습니다.",
                new (string Label, Action Navigate)[]
                {
                    ("교과목 관리 이동", () => OpenInputManagement(AppRoute.CourseManagement)),
                }),
            new("강의실 입력", rooms > 0,
                rooms > 0 ? $"강의실 {rooms}개가 등록되어 있습니다." : "등록된 강의실이 없습니다.",
                new (string Label, Action Navigate)[]
                {
                    ("강의실 관리 이동", () => OpenInputManagement(AppRoute.RoomManagement)),
                }),
            new("교수 입력", professors > 0,
                professors > 0 ? $"교수 {professors}명이 등록되어 있습니다." : "등록된 교수가 없습니다.",
                new (string Label, Action Navigate)[]
                {
                    ("교수 관리 이동", () => OpenInputManagement(AppRoute.ProfessorManagement)),
                }),
            new("규칙 및 제약 조건 확인", true,
                "자동 편성과 최종 검증에 적용될 읽기 전용 규칙입니다.",
                new (string Label, Action Navigate)[]
                {
                    ("편성 규칙 보기", () => NavigationService.Instance.Navigate(AppRoute.SchedulingRules)),
                }),
            new("데이터 최종 검토", blockingIssues == 0,
                blockingIssues == 0
                    ? "자동 편성을 막는 오류가 없습니다."
                    : $"해결해야 할 오류가 {blockingIssues}건 있습니다.",
                new (string Label, Action Navigate)[]
                {
                    ("준비 상태 확인", () => NavigationService.Instance.Navigate(AppRoute.ReadinessIssues)),
                }),
        };

        foreach (var step in steps)
            ReadinessStepsPanel.Children.Add(BuildChecklistRow(step));

        var allDone = steps.All(step => step.IsDone);
        OpenAutoScheduleSettingsButton.IsEnabled = allDone;
        OpenAutoScheduleSettingsButton.Content = allDone
            ? "자동 편성 설정으로 이동"
            : "자동 편성 설정으로 이동 (모든 단계 완료 필요)";
    }

    private UIElement BuildChecklistRow(ChecklistStep step)
    {
        // Done rows are filled; pending rows stay outlined, matching the reference.
        var row = new Border
        {
            Background = step.IsDone ? ThemeBrushes.Get(this, "SurfaceSubtleBrush") : null,
            BorderBrush = step.IsDone ? null : ThemeBrushes.Get(this, "BorderBrush"),
            BorderThickness = new Thickness(step.IsDone ? 0 : 1),
            CornerRadius = AppRadii.Input,
            Padding = new Thickness(16, 14, 16, 14),
        };

        var layout = new Grid { ColumnSpacing = 14 };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var marker = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = AppRadii.Small,
            VerticalAlignment = VerticalAlignment.Top,
            Background = step.IsDone
                ? ThemeBrushes.Get(this, "SurfaceSubtleBrush")
                : ThemeBrushes.Get(this, "AccentLimeBrush"),
            Child = step.IsDone
                ? new FontIcon
            {
                Glyph = "",
                FontSize = UiScale.Font(12),
                Foreground = ThemeBrushes.Get(this, "InkMutedBrush"),
            }
                : new TextBlock
                {
                    Text = "!",
                    FontSize = UiScale.Font(17),
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = ThemeBrushes.Get(this, "InkOnAccentBrush"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
        };
        layout.Children.Add(marker);

        var text = new StackPanel { Spacing = 4 };
        text.Children.Add(new TextBlock
        {
            Text = step.Title,
            Style = (Style)Application.Current.Resources["BodyStrongTextStyle"],
        });
        text.Children.Add(new TextBlock
        {
            Text = step.Detail,
            Style = (Style)Application.Current.Resources["CaptionTextStyle"],
            TextWrapping = TextWrapping.WrapWholeWords,
        });

        // Keep step actions beside their title and description.
        var links = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        foreach (var (label, navigate) in step.Links)
        {
            var link = new Button
            {
                Content = label,
                MinWidth = 0,
                Style = (Style)Application.Current.Resources["OutlineButtonStyle"],
            };
            link.Click += (_, _) => navigate();
            links.Children.Add(link);
        }
        Grid.SetColumn(text, 1);
        Grid.SetColumn(links, 2);
        layout.Children.Add(text);
        layout.Children.Add(links);
        row.Child = layout;
        return row;
    }

    private void ExcelImportButton_Click(object sender, RoutedEventArgs e) =>
        NavigationService.Instance.Navigate(AppRoute.ExcelImport);

    private static void OpenInputManagement(string routeKey) =>
        NavigationService.Instance.Navigate(routeKey, new InputManagementRequest(ReturnToReadiness: true));

    private sealed record ChecklistStep(
        string Title,
        bool IsDone,
        string Detail,
        (string Label, Action Navigate)[] Links);
}
