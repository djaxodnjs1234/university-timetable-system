using System;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TimetableScheduler.Navigation;
using TimetableScheduler.Mock;
using Microsoft.UI.Xaml;
using TimetableScheduler.Views.Pages;

namespace TimetableScheduler.Services;

public sealed class NavigationService
{
    private Frame? _frame;
    private string? _currentRouteKey;

    public static NavigationService Instance { get; } = new();

    public event EventHandler<NavigationChangedEventArgs>? Navigated;
    public event EventHandler<string>? NavigationFailed;

    public bool CanGoBack => _frame?.CanGoBack == true;
    public string? CurrentRouteKey => _currentRouteKey;

    public void Initialize(Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (_frame is not null)
        {
            if (!ReferenceEquals(_frame, frame))
                throw new InvalidOperationException("NavigationService는 하나의 Shell Frame만 사용할 수 있습니다.");
            return;
        }

        _frame = frame;
        _frame.Navigated += Frame_Navigated;
        _frame.NavigationFailed += Frame_NavigationFailed;
    }

    public bool Navigate(string routeKey, object? parameter = null)
    {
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

        if (_currentRouteKey == routeKey)
            return true;

        try
        {
            return _frame.Navigate(route.PageType, parameter);
        }
        catch (Exception ex)
        {
            RaiseNavigationFailed($"{route.Title} 페이지를 열 수 없습니다. {ex.Message}");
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
            return false;
        }
    }

    public bool NavigateHome() => Navigate(AppRoute.Home);

    private void Frame_Navigated(object sender, NavigationEventArgs e)
    {
        if (e.Content is Page page)
            NavigationIntent.Attach(page);

        if (e.Content is FrameworkElement element)
            element.DataContext ??= MockDataStore.Instance;
        if (e.Content is not null && AppRouteRegistry.TryGetByPageType(e.Content.GetType(), out AppRouteDefinition route))
        {
            _currentRouteKey = route.Key;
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

    private void Frame_NavigationFailed(object sender, NavigationFailedEventArgs e)
    {
        e.Handled = true;
        RaiseNavigationFailed($"{e.SourcePageType?.Name ?? "알 수 없는"} 페이지를 열 수 없습니다. {e.Exception.Message}");
    }

    private void RaiseNavigationFailed(string message) => NavigationFailed?.Invoke(this, message);
}
