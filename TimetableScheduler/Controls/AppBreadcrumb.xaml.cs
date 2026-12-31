using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimetableScheduler.Navigation;
using TimetableScheduler.Services;
using TimetableScheduler.ViewModel;
using TimetableScheduler.Views.Pages;

namespace TimetableScheduler.Controls;

public sealed partial class AppBreadcrumb : UserControl
{
    public bool IsNavigationManaged { get; set; }

    public AppBreadcrumb()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (!IsNavigationManaged)
            {
                Visibility = Visibility.Collapsed;
                return;
            }

            NavigationService.Instance.Navigated += NavigationService_Navigated;
            Refresh();
        };
        Unloaded += (_, _) => NavigationService.Instance.Navigated -= NavigationService_Navigated;
    }

    private void NavigationService_Navigated(object? sender, NavigationChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        if (!IsNavigationManaged)
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        var context = App.GetRequiredService<SchedulerAppContext>();
        var routeKey = NavigationService.Instance.CurrentRouteKey;
        var isFinalizedCollection = context.IsFinalizedTimetableCollectionActive;
        var project = context.Workspace.LoadProjects()
            .FirstOrDefault(item => item.Id == context.Workspace.ActiveProjectId);

        // The title bar shows one or the other, never both stacked on top of each other.
        if (routeKey == AppRoute.AutoScheduleProgress
            || (context.IsTimetableCreationWorkflowActive
                && WorkflowStepResolver.Resolve(routeKey).HasValue))
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        Visibility = Visibility.Visible;
        var showProjectDetails = (project is not null || isFinalizedCollection) && IsProjectScopedRoute(routeKey);
        var showPageTitle = showProjectDetails && routeKey != AppRoute.SavedTimetable;
        ProjectSeparator.Visibility = showProjectDetails ? Visibility.Visible : Visibility.Collapsed;
        CurrentProjectButton.Visibility = showProjectDetails ? Visibility.Visible : Visibility.Collapsed;
        PageSeparator.Visibility = showPageTitle ? Visibility.Visible : Visibility.Collapsed;
        CurrentPageText.Visibility = showPageTitle ? Visibility.Visible : Visibility.Collapsed;

        if (!showProjectDetails || string.IsNullOrWhiteSpace(routeKey))
            return;

        CurrentProjectButton.Content = isFinalizedCollection ? "과거 시간표 모아보기" : project!.Name;
        CurrentPageText.Text = AppRouteRegistry.TryGetByKey(routeKey, out var route)
            ? route.Title
            : string.Empty;
    }

    private async void AllProjectsButton_Click(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmManualEditDiscardAsync())
            return;
        NavigationService.Instance.Navigate(AppRoute.ProjectList, new ProjectListRequest());
    }

    private async void CurrentProjectButton_Click(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmManualEditDiscardAsync())
            return;

        var context = App.GetRequiredService<SchedulerAppContext>();
        if (context.IsFinalizedTimetableCollectionActive)
            context.BeginFinalizedTimetableCollection();

        NavigationService.Instance.Navigate(
            AppRoute.SavedTimetable,
            context.IsFinalizedTimetableCollectionActive
                ? new FinalizedTimetableCollectionRequest()
                : null);
    }

    private async System.Threading.Tasks.Task<bool> ConfirmManualEditDiscardAsync()
    {
        var context = App.GetRequiredService<SchedulerAppContext>();
        if (NavigationService.Instance.CurrentRouteKey != AppRoute.ManualEdit || !context.Manual.HasUnsavedChanges)
            return true;

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "저장하지 않은 변경사항이 있습니다",
            Content = "화면을 나가면 수동 편집한 내용이 사라집니다. 계속하시겠습니까? 저장된 시간표는 유지됩니다.",
            PrimaryButtonText = "변경사항 버리고 나가기",
            CloseButtonText = "계속 편집",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return false;

        context.Manual.ResetSession();
        return true;
    }

    private static bool IsProjectScopedRoute(string? routeKey) => routeKey switch
    {
        AppRoute.ProjectReadiness or AppRoute.ProjectInfo or
        AppRoute.CourseManagement or AppRoute.ProfessorManagement or AppRoute.RoomManagement or
        AppRoute.SchedulingRules or AppRoute.ExcelImport or AppRoute.ReadinessIssues or
        AppRoute.AutoScheduleSettings or AppRoute.AutoScheduleProgress or AppRoute.AutoScheduleFailure or
        AppRoute.SolutionPreview or AppRoute.SavedTimetable or AppRoute.TimetableViewer or
        AppRoute.ManualEdit or AppRoute.ValidationReport or AppRoute.Export or AppRoute.ChangeHistory => true,
        _ => false
    };
}
