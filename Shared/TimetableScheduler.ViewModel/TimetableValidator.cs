using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;

namespace TimetableScheduler.ViewModel;

public sealed record TimetableValidationIssue(string Code, string Description, bool IsError,
    string? CourseId = null, string? RoomId = null, int? Day = null, int? Period = null);

public static class TimetableValidator
{
    public static IReadOnlyList<TimetableValidationIssue> Validate(
        WorkspaceService workspace, IReadOnlyList<SolutionAssignment> assignments,
        IReadOnlyDictionary<int, int>? lunchPeriodsByDay = null)
    {
        var snapshot = workspace.SchedulingSnapshot();
        var issues = ConflictDetector.Detect(assignments, snapshot.Courses, snapshot.Professors,
                snapshot.CrossGroups, null, false, snapshot.SchedulePolicy, lunchPeriodsByDay)
            .Select(conflict => new TimetableValidationIssue(conflict.Type.ToString(), conflict.Description,
                conflict.Severity == ConflictSeverity.Error,
                conflict.Assignments?.FirstOrDefault().CourseId,
                conflict.Assignments?.FirstOrDefault().RoomId,
                conflict.Day, conflict.Period))
            .ToList();

        var courses = snapshot.Courses.ToDictionary(course => course.Id);
        foreach (var assignment in assignments)
        {
            if (!courses.TryGetValue(assignment.CourseId, out var course)) continue;
            foreach (var professorId in DomainHelpers.CourseProfIds(course))
                if (workspace.GetProfessorTimePreferences(professorId).Any(row =>
                    row.State == ProjectInputState.Unavailable && row.Day == assignment.Day && row.Period == assignment.Period))
                    issues.Add(new TimetableValidationIssue("PROFESSOR_UNAVAILABLE", "교수 불가시간에 배치되었습니다.", true,
                        assignment.CourseId, assignment.RoomId, assignment.Day, assignment.Period));
            if (workspace.GetRoomAvailability(assignment.RoomId).Any(row =>
                !row.IsAvailable && row.Day == assignment.Day && row.Period == assignment.Period))
                issues.Add(new TimetableValidationIssue("ROOM_UNAVAILABLE", "강의실 사용 불가 시간에 배치되었습니다.", true,
                    assignment.CourseId, assignment.RoomId, assignment.Day, assignment.Period));
        }
        return issues;
    }
}
