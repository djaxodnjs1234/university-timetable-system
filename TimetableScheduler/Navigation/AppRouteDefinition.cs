using System;

namespace TimetableScheduler.Navigation;

public sealed record AppRouteDefinition(
    string Key,
    Type PageType,
    string Title,
    string Section,
    string Breadcrumb,
    string? SidebarRouteKey = null);
