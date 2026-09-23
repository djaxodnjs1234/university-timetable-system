namespace TimetableScheduler.ViewModel;

/// <summary>
/// Maps application routes to the timetable-creation workflow step shown in the shared header.
/// Routes outside that workflow intentionally return <c>null</c>.
/// </summary>
public static class WorkflowStepResolver
{
    public static int? Resolve(string? routeKey) => routeKey switch
    {
        "data.courses" or "data.professors" or "data.rooms" or "project.readiness" or
        "data.rules" or "data.issues" or "data.excel" => 1,
        "schedule.settings" or "schedule.progress" or "schedule.failure" => 2,
        "schedule.preview" or "timetable.viewer" or "timetable.manual" or "timetable.validation" => 3,
        "timetable.saved" or "timetable.export" => 4,
        _ => null
    };
}
