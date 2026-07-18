using System;

namespace TimetableScheduler.Services;

public sealed class NavigationChangedEventArgs : EventArgs
{
    public required string RouteKey { get; init; }
    public required Type PageType { get; init; }
    public required string Title { get; init; }
    public required string Section { get; init; }
    public required string Breadcrumb { get; init; }
    public required bool CanGoBack { get; init; }
}
