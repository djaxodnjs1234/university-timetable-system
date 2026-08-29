using TimetableScheduler.Solver;

namespace TimetableScheduler.ViewModel;

/// <summary>Builds the sole automatic-scheduling input from the selected project's persisted data.</summary>
public sealed class SchedulerInputBuilder
{
    public SchedulerInput Build(WorkspaceService workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        var snapshot = workspace.SchedulingSnapshot();
        var preferences = snapshot.Professors
            .SelectMany(professor => workspace.GetProfessorTimePreferences(professor.Id)
                .Select(row => new SolverProfessorTimePreference(
                    row.ProfessorId, (int)row.Day, (int)row.Period, row.State)))
            .ToList();
        var roomAvailability = snapshot.Rooms
            .SelectMany(room => workspace.GetRoomAvailability(room.Id)
                .Select(row => new SolverRoomAvailability(
                    row.RoomId, (int)row.Day, (int)row.Period, row.IsAvailable)))
            .ToList();

        return new SchedulerInput(
            workspace.ActiveProjectId,
            snapshot.Courses,
            snapshot.Professors,
            snapshot.Rooms,
            snapshot.CrossGroups,
            snapshot.RetakeScenarios,
            snapshot.SchedulePolicy,
            preferences,
            roomAvailability);
    }
}
