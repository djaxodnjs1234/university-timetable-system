using TimetableScheduler.Domain;

namespace TimetableScheduler.Solver;

/// <summary>Project-scoped, immutable data used by automatic scheduling.</summary>
public sealed record SchedulerInput(
    string ProjectId,
    IReadOnlyList<Course> Courses,
    IReadOnlyList<Professor> Professors,
    IReadOnlyList<Room> Rooms,
    IReadOnlyList<CrossGroup> CrossGroups,
    IReadOnlyList<RetakeScenario> RetakeScenarios,
    SchedulePolicy SchedulePolicy,
    IReadOnlyList<SolverProfessorTimePreference> ProfessorTimePreferences,
    IReadOnlyList<SolverRoomAvailability> RoomAvailability);

public sealed record SolverProfessorTimePreference(string ProfessorId, int Day, int Period, string State);

public sealed record SolverRoomAvailability(string RoomId, int Day, int Period, bool IsAvailable);
