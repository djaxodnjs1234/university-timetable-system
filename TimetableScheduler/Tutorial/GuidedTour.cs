using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimetableScheduler.Data;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.Views;
using TimetableScheduler.Views.Pages;

namespace TimetableScheduler.Tutorial;

/// <summary>
/// The first-run tour. It opens the practice example on the real screens (project list → saved timetables →
/// timetable viewer, switching the view on the way) and points at one control per step. Each body is at most
/// two short lines. A step whose screen or control is missing (for example the example was deleted before a
/// replay) still shows its card, centred, without a highlight.
/// </summary>
public static class GuidedTour
{
    private const string ExampleProjectNamePrefix = "연습용 예시";
    private const string PreferredTimetableName = "연습용 시간표 1";

    /// <summary>True once, for a new user whose example project is ready and who has not seen the tour.</summary>
    public static bool IsDue()
    {
        var guide = App.GetRequiredService<SqliteRepository>().LoadFirstRunGuide();
        return guide.ExampleProjectState == FirstRunGuideStates.ExampleDone && guide.TutorialState is null;
    }

    public static ShellPage? FindShell(DependencyObject? element)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
            if (current is ShellPage shell) return shell;
        return null;
    }

    public static IReadOnlyList<GuidedTourStep> CreateSteps(ShellPage shell)
    {
        var context = App.GetRequiredService<SchedulerAppContext>();
        var (projectId, timetableId) = ResolveExample(context);

        return
        [
            new("연습용 예시 프로젝트",
                "실제 시간표가 아닌 연습용 예시 프로젝트입니다.\n마음껏 바꿔 보셔도 원본 파일은 그대로입니다.",
                async () =>
                {
                    var page = await ShowAsync(shell, AppRoute.ProjectList);
                    if (page?.FindName("ProjectListView") is not ListView list || projectId is null) return null;
                    var item = list.Items.OfType<ProjectTimetableItem>().FirstOrDefault(row => row.ProjectId == projectId);
                    if (item is null) return list;
                    list.SelectedItem = item;
                    list.ScrollIntoView(item);
                    await Settle();
                    return list.ContainerFromItem(item) as FrameworkElement ?? list;
                }),
            new("저장된 시간표",
                "예시에는 자동 편성으로 만든 시간표 3개가 있습니다.\n하나를 고르면 오른쪽에 미리 보입니다.",
                async () =>
                {
                    var page = await ShowProjectTimetablesAsync(shell, context, projectId);
                    if (page?.FindName("SavedTimetableListView") is ListView list && timetableId is not null)
                    {
                        var row = list.Items.OfType<SavedTimetableDisplayRow>().FirstOrDefault(item => item.Id == timetableId);
                        if (row is not null) list.SelectedItem = row;
                        await Settle();
                    }
                    return page?.FindName("SavedTimetableListPanel") as FrameworkElement;
                }),
            new("새 시간표 만들기",
                "조건을 확인한 뒤 자동 편성으로 새 시간표를 만듭니다.",
                async () =>
                {
                    var page = await ShowProjectTimetablesAsync(shell, context, projectId);
                    return page?.FindName("CreateTimetableButton") as FrameworkElement;
                }),
            new("시간표 조회",
                "요일·교시별로 배치된 모든 수업을 한눈에 봅니다.",
                async () =>
                {
                    var page = await ShowViewerAsync(shell, context, projectId, timetableId);
                    await PressAsync(page, "ViewerUnifiedViewButton");
                    return page?.FindName("ViewerTimetableGrid") as FrameworkElement;
                }),
            new("보기 바꾸기",
                "교수별 보기로 바꿨습니다.\n학년별·강의실별로도 나눠 볼 수 있습니다.",
                async () =>
                {
                    var page = await ShowViewerAsync(shell, context, projectId, timetableId);
                    await PressAsync(page, "ViewerProfessorViewButton");
                    return (page?.FindName("ViewerUnifiedViewButton") as FrameworkElement)?.Parent as FrameworkElement;
                },
                CardSide.Right),
            new("수정과 검증",
                "‘수정하기’로 수업을 옮기고\n검증으로 충돌이 없는지 확인합니다.",
                async () =>
                {
                    var page = await ShowViewerAsync(shell, context, projectId, timetableId);
                    await PressAsync(page, "ViewerUnifiedViewButton");
                    return (page?.FindName("ViewerEditButton") as FrameworkElement)?.Parent as FrameworkElement;
                }),
            new("Excel로 내보내기",
                "완성한 시간표를 Excel 파일로 저장합니다.",
                async () =>
                {
                    var page = await ShowViewerAsync(shell, context, projectId, timetableId);
                    return page?.FindName("ExportViewerExcelButton") as FrameworkElement;
                }),
            new("기본 데이터 관리",
                "교과목·교수·강의실과 편성 규칙은\n왼쪽 메뉴에서 관리합니다.",
                async () =>
                {
                    SelectProject(context, projectId);
                    await ShowAsync(shell, AppRoute.CourseManagement);
                    return shell.FindChromeElement("DataNavigationSection");
                },
                CardSide.Right),
            new("언제든 다시 보기",
                "이 안내는 ‘도움말 및 지원’에서 다시 볼 수 있습니다.",
                () => Task.FromResult(shell.FindChromeElement("HelpNavigationButton"))),
        ];
    }

    /// <summary>The bundled example if it still exists, otherwise any project that has a saved timetable.</summary>
    private static (string? ProjectId, string? TimetableId) ResolveExample(SchedulerAppContext context)
    {
        var projects = context.Workspace.LoadProjects();
        var candidates = projects.Where(p => p.Name.StartsWith(ExampleProjectNamePrefix, StringComparison.Ordinal))
            .Concat(projects.Where(p => p.Id == context.Workspace.ActiveProjectId))
            .Concat(projects);
        foreach (var project in candidates)
        {
            var timetables = context.Workspace.LoadProjectTimetables(project.Id);
            if (timetables.Count == 0) continue;
            var preferred = timetables.FirstOrDefault(t => t.Name == PreferredTimetableName) ?? timetables[0];
            return (project.Id, preferred.Id);
        }
        return (projects.FirstOrDefault()?.Id, null);
    }

    private static async Task<Page?> ShowAsync(ShellPage shell, string route, object? parameter = null)
    {
        if (NavigationService.Instance.CurrentRouteKey != route)
            NavigationService.Instance.NavigateExitingTimetableCreationWorkflow(route, parameter);
        if (shell.ContentFrame.Content is not Page page) return null;
        await WaitLoadedAsync(page);
        await Settle();
        return page;
    }

    private static Task<Page?> ShowProjectTimetablesAsync(ShellPage shell, SchedulerAppContext context, string? projectId)
    {
        SelectProject(context, projectId);
        return ShowAsync(shell, AppRoute.SavedTimetable);
    }

    private static Task<Page?> ShowViewerAsync(ShellPage shell, SchedulerAppContext context, string? projectId, string? timetableId)
    {
        if (timetableId is null) return Task.FromResult<Page?>(null);
        SelectProject(context, projectId);
        return ShowAsync(shell, AppRoute.TimetableViewer, new TimetableViewerRequest(timetableId));
    }

    private static void SelectProject(SchedulerAppContext context, string? projectId)
    {
        if (projectId is not null && !string.Equals(context.Workspace.ActiveProjectId, projectId, StringComparison.Ordinal))
            context.SelectProject(projectId);
    }

    /// <summary>Presses a real button through UI Automation, so the page reacts exactly as to a click.</summary>
    private static async Task PressAsync(Page? page, string buttonName)
    {
        if (page?.FindName(buttonName) is not Button { IsEnabled: true } button) return;
        new ButtonAutomationPeer(button).Invoke();
        await Settle();
    }

    private static Task WaitLoadedAsync(FrameworkElement element)
    {
        if (element.IsLoaded) return Task.CompletedTask;
        var loaded = new TaskCompletionSource();
        void OnLoaded(object sender, RoutedEventArgs e)
        {
            element.Loaded -= OnLoaded;
            loaded.TrySetResult();
        }
        element.Loaded += OnLoaded;
        return Task.WhenAny(loaded.Task, Task.Delay(2000));
    }

    private static Task Settle() => Task.Delay(120);
}
