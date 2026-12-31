using TimetableScheduler.Domain;

namespace TimetableScheduler.Data;

public sealed record AppData(
    List<Course> Courses,
    List<Professor> Professors,
    List<Room> Rooms,
    List<CrossGroup> CrossGroups,
    List<RetakeScenario> RetakeScenarios)
{
    public SchedulePolicy SchedulePolicy { get; init; } = SchedulePolicy.Default;

    /// <summary>Deep copy of all input entities and project-specific academic levels.</summary>
    public AppData DeepCopy() => new(
        Courses.Select(course => course.Clone()).ToList(),
        Professors.Select(professor => professor.Clone()).ToList(),
        Rooms.Select(room => room.Clone()).ToList(),
        CrossGroups.Select(group => group.Clone()).ToList(),
        RetakeScenarios.Select(scenario => scenario.Clone()).ToList())
    {
        SchedulePolicy = SchedulePolicy with { AcademicLevels = SchedulePolicy.AcademicLevels.ToList() },
    };

    public static AppData Empty() => new(
        new List<Course>(),
        new List<Professor>(),
        new List<Room>(),
        new List<CrossGroup>(),
        new List<RetakeScenario>());
}
