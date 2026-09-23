using System;
using System.Reflection;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using Microsoft.UI.Xaml;
using TimetableScheduler.Views.Pages;

namespace TimetableScheduler.Services;

public sealed class NavigationService
{
    private Frame? _frame;
    private string? _currentRouteKey;
    private string? _currentParentRoute;
    private readonly Dictionary<string, string?> _taskParents = new();
    private bool _isParentNavigation;

    public static NavigationService Instance { get; } = new();

    public event EventHandler<NavigationChangedEventArgs>? Navigated;
    public event EventHandler<string>? NavigationFailed;

    public bool CanGoBack => _frame?.CanGoBack == true;
    public string? CurrentRouteKey => _currentRouteKey;
    public string? CurrentParentRoute => _currentParentRoute;

    public void Initialize(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (_frame is not null)
        {
            if (ReferenceEquals(_frame, frame))
                return;

            _frame.Navigated -= Frame_Navigated;
            _frame.NavigationFailed -= Frame_NavigationFailed;
        }

        _frame = frame;
        _frame.Navigated += Frame_Navigated;
        _frame.NavigationFailed += Frame_NavigationFailed;
    }

    public bool Navigate(string routeKey, object? parameter = null)
    {
        if (_currentRouteKey != routeKey && App.GetRequiredService<SchedulerAppContext>().Input.IsSolving)
        {
            RaiseNavigationFailed("자동 편성을 중지하거나 완료한 뒤 이동할 수 있습니다.");
            return false;
        }
        if (_frame is null)
        {
            RaiseNavigationFailed("Shell Navigation Frame이 초기화되지 않았습니다.");
            return false;
        }

        if (!AppRouteRegistry.TryGetByKey(routeKey, out AppRouteDefinition route))
        {
            RaiseNavigationFailed($"등록되지 않은 페이지 Route입니다: {routeKey}");
            return false;
        }

        var resetProjectListSelection = routeKey == AppRoute.ProjectList && parameter is null;
        if (resetProjectListSelection)
            parameter = new ProjectListRequest();

        if (_currentRouteKey == routeKey && !resetProjectListSelection && parameter is null)
            return true;

        try
        {
            RememberTaskParent(routeKey);
            if (parameter is null && NavigateToExistingBackStackRoute(route))
                return true;

            var navigated = _frame.Navigate(route.PageType, parameter);
            if (!navigated)
                RaiseNavigationFailed($"{route.Title} 페이지로 이동하지 못했습니다.");
            return navigated;
        }
        catch (Exception ex)
        {
            RaiseNavigationFailed(BuildPageOpenError(route.Title, ex));
            App.ReportUnhandledException(ex, $"{route.Title} 페이지 이동 실패");
            return false;
        }
    }

    public bool GoBack()
    {
        if (_frame?.CanGoBack != true)
            return false;

        try
        {
            _frame.GoBack();
            return true;
        }
        catch (Exception ex)
        {
            RaiseNavigationFailed($"이전 페이지로 돌아갈 수 없습니다. {ex.Message}");
            App.ReportUnhandledException(ex, "뒤로 가기 실패");
            return false;
        }
    }

    public bool NavigateExitingTimetableCreationWorkflow(string routeKey, object? parameter = null) =>
        ExitTimetableCreationWorkflowForNavigation(() => Navigate(routeKey, parameter));

    public bool NavigateReplacingCurrentExitingTimetableCreationWorkflow(string routeKey) =>
        ExitTimetableCreationWorkflowForNavigation(() => NavigateReplacingCurrent(routeKey));

    public bool GoBackExitingTimetableCreationWorkflow() =>
        ExitTimetableCreationWorkflowForNavigation(GoBack);

    /// <summary>
    /// Moves to the hierarchical parent screen. Uses the frame back stack only when its previous
    /// entry already is that parent, so the parent keeps its scroll and selection state; otherwise
    /// it navigates there directly. The 시간표 생성 workflow survives unless the caller says the
    /// destination leaves it.
    /// </summary>
    public bool NavigateToParent(string parentRouteKey, bool preserveCreationWorkflow)
    {
        bool MoveToParent() => IsPreviousBackStackRoute(parentRouteKey)
            ? GoBack()
            : Navigate(parentRouteKey);

        var previousParent = _currentParentRoute;
        _isParentNavigation = true;
        bool navigated;
        try
        {
            navigated = preserveCreationWorkflow
                ? MoveToParent()
                : ExitTimetableCreationWorkflowForNavigation(MoveToParent);
        }
        finally
        {
            _isParentNavigation = false;
        }
        if (navigated)
            _currentParentRoute = _taskParents.TryGetValue(parentRouteKey, out var parent) ? parent : null;
        else
            _currentParentRoute = previousParent;
        return navigated;
    }

    private void RememberTaskParent(string targetRoute)
    {
        if (_isParentNavigation)
            return;

        var parent = AppBackPolicy.GetContextParent(_currentRouteKey, targetRoute);
        _currentParentRoute = parent;
        _taskParents[targetRoute] = parent;
    }

    private bool IsPreviousBackStackRoute(string routeKey) =>
        _frame?.BackStack.Count > 0 &&
        AppRouteRegistry.TryGetByPageType(_frame.BackStack[^1].SourcePageType, out AppRouteDefinition route) &&
        route.Key == routeKey;

    private static bool ExitTimetableCreationWorkflowForNavigation(Func<bool> navigate)
    {
        var context = App.GetRequiredService<SchedulerAppContext>();
        var wasActive = context.IsTimetableCreationWorkflowActive;
        if (wasActive)
            context.EndTimetableCreationWorkflow();

        var navigated = navigate();
        if (!navigated && wasActive)
            context.BeginTimetableCreationWorkflow();

        return navigated;
    }

    public bool NavigateReplacingCurrent(string routeKey, object? parameter = null)
    {
        if (_frame is null)
            return false;

        if (!AppRouteRegistry.TryGetByKey(routeKey, out AppRouteDefinition route))
            return false;

        if (_currentRouteKey == routeKey)
            return true;

        try
        {
            if (parameter is null && NavigateToExistingBackStackRoute(route))
                return true;

            if (!NavigateNew(route, parameter))
                return false;
        }
        catch (Exception ex)
        {
            RaiseNavigationFailed(BuildPageOpenError(route.Title, ex));
            App.ReportUnhandledException(ex, $"{route.Title} 페이지 이동 실패");
            return false;
        }

        if (_frame.BackStack.Count > 0)
            _frame.BackStack.RemoveAt(_frame.BackStack.Count - 1);

        RaiseNavigated(route);
        return true;
    }

    private bool NavigateNew(AppRouteDefinition route, object? parameter)
    {
        if (_frame is null)
            return false;

        var navigated = _frame.Navigate(route.PageType, parameter);
        if (!navigated)
            RaiseNavigationFailed($"{route.Title} 페이지로 이동하지 못했습니다.");
        return navigated;
    }

    private bool NavigateToExistingBackStackRoute(AppRouteDefinition route)
    {
        if (_frame is null)
            return false;

        var targetIndex = LastBackStackIndexOf(
            route.Key,
            includeFinalizedTimetableCollection: route.Key != AppRoute.SavedTimetable);
        if (targetIndex < 0)
            return false;

        for (var index = _frame.BackStack.Count - 1; index > targetIndex; index--)
            _frame.BackStack.RemoveAt(index);

        if (!_frame.CanGoBack)
            return false;

        _frame.GoBack();
        return true;
    }

    private int LastBackStackIndexOf(string routeKey, bool includeFinalizedTimetableCollection = true)
    {
        if (_frame is null)
            return -1;

        for (var index = _frame.BackStack.Count - 1; index >= 0; index--)
        {
            var entry = _frame.BackStack[index];
            if (AppRouteRegistry.TryGetByPageType(entry.SourcePageType, out AppRouteDefinition route) &&
                route.Key == routeKey &&
                (includeFinalizedTimetableCollection || entry.Parameter is not FinalizedTimetableCollectionRequest))
            {
                return index;
            }
        }

        return -1;
    }

    private void Frame_Navigated(object sender, NavigationEventArgs e)
    {
        try
        {
            if (e.Content is Page page)
                NavigationIntent.Attach(page);

            if (e.Content is FrameworkElement element && App.Services is not null)
                element.DataContext ??= App.GetRequiredService<SchedulerAppContext>();
            if (e.Content is not null && AppRouteRegistry.TryGetByPageType(e.Content.GetType(), out AppRouteDefinition route))
            {
                _currentRouteKey = route.Key;
                if (_taskParents.TryGetValue(route.Key, out var parent))
                    _currentParentRoute = parent;
                RaiseNavigated(route);
            }
        }
        catch (Exception ex)
        {
            RaiseNavigationFailed($"페이지 표시 중 오류가 발생했습니다. {ex.Message}");
            App.ReportUnhandledException(ex, "페이지 표시 오류");
        }
    }

    private void Frame_NavigationFailed(object sender, NavigationFailedEventArgs e)
    {
        e.Handled = true;
        var exception = e.Exception;
        RaiseNavigationFailed(BuildPageOpenError(e.SourcePageType?.Name ?? "알 수 없는", exception));
        App.ReportUnhandledException(exception, "페이지 생성 실패");
    }

    private static string BuildPageOpenError(string pageTitle, Exception exception)
    {
        var root = UnwrapException(exception);
        if (root is XamlParseException)
        {
            return $"{pageTitle} 페이지 XAML 로딩 오류: {root.Message} 리소스 키, 스타일 이름, XAML 속성을 확인해 주세요.";
        }

        return $"{pageTitle} 페이지를 열 수 없습니다. {root.Message}";
    }

    private static Exception UnwrapException(Exception exception)
    {
        while (exception.InnerException is not null
            && exception is TargetInvocationException or TypeInitializationException)
        {
            exception = exception.InnerException;
        }

        return exception;
    }

    private void RaiseNavigationFailed(string message)
    {
        try
        {
            NavigationFailed?.Invoke(this, message);
        }
        catch
        {
            // Navigation failure reporting must not bring down the shell.
        }
    }

    private void RaiseNavigated(AppRouteDefinition route)
    {
        Navigated?.Invoke(this, new NavigationChangedEventArgs
        {
            RouteKey = route.Key,
            PageType = route.PageType,
            Title = route.Title,
            Section = route.Section,
            Breadcrumb = route.Breadcrumb,
            CanGoBack = CanGoBack
        });
    }
}
