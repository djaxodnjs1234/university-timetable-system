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
        IReadOnlyDictionary<int, int>? lunchPeriodsByDay = null,
        AppData? savedSnapshot = null,
        bool checkProfessorPreferences = true)
    {
        var snapshot = savedSnapshot ?? workspace.SchedulingSnapshot();
        var conflicts = ConflictDetector.Detect(assignments, snapshot.Courses, snapshot.Professors,
            snapshot.CrossGroups, null, false, snapshot.SchedulePolicy, lunchPeriodsByDay, snapshot.Rooms);
        var timeBandSlots = conflicts
            .Where(conflict => conflict.Type == ConflictType.AcademicLevelTimeBandViolation)
            .SelectMany(conflict => conflict.Assignments ?? Array.Empty<SolutionAssignment>())
            .Select(assignment => (assignment.CourseId, assignment.Day, assignment.Period))
            .ToHashSet();
        var issues = conflicts
            .Select(conflict => new TimetableValidationIssue(conflict.Type.ToString(),
                conflict.Type switch
                {
                    ConflictType.FixedTimeViolation when IsMovedFixedCourse(conflict, assignments, snapshot.Courses) =>
                        $"{CourseLabel(conflict)}이 고정시간을 벗어났습니다. 의도한 배치인지 확인해 주세요.",
                    ConflictType.AcademicLevelTimeBandViolation =>
                        $"{CourseLabel(conflict)}이 허용 시간대 밖에 배치됐습니다. 의도한 배치인지 확인해 주세요.",
                    ConflictType.BlockStartViolation when conflict.Period + 1 == SchedulePeriods.FirstNightPeriod =>
                        $"{CourseLabel(conflict)}의 2시간 블록이 주간·야간 경계를 가로지릅니다. 의도한 배치인지 확인해 주세요.",
                    _ => conflict.Description,
                },
                conflict.Severity == ConflictSeverity.Error
                && conflict.Type != ConflictType.AcademicLevelTimeBandViolation
                && (conflict.Type != ConflictType.FixedTimeViolation
                    || !IsMovedFixedCourse(conflict, assignments, snapshot.Courses))
                && (conflict.Type != ConflictType.BlockStartViolation
                    || (conflict.Period + 1 != SchedulePeriods.FirstNightPeriod
                        && conflict.Assignments?.Any(assignment => timeBandSlots.Contains(
                            (assignment.CourseId, assignment.Day, assignment.Period))) != true)),
                conflict.Assignments?.FirstOrDefault().CourseId,
                conflict.Assignments?.FirstOrDefault().RoomId,
                conflict.Day, conflict.Period))
            .ToList();

        if (!checkProfessorPreferences)
            return issues;

        var courses = snapshot.Courses.ToDictionary(course => course.Id);
        foreach (var assignment in assignments)
        {
            if (!courses.TryGetValue(assignment.CourseId, out var course)) continue;
            foreach (var professorId in DomainHelpers.CourseProfIds(course))
                if (workspace.GetProfessorTimePreferences(professorId).Any(row =>
                    row.State == ProjectInputState.Unavailable && row.Day == assignment.Day && row.Period == assignment.Period))
                    issues.Add(new TimetableValidationIssue("PROFESSOR_UNAVAILABLE", "교수 불가시간에 배치되었습니다.", true,
                        assignment.CourseId, assignment.RoomId, assignment.Day, assignment.Period));
        }
        return issues;
    }

    private static string CourseLabel(ConflictItem conflict) =>
        conflict.Assignments is { Count: > 0 } ? conflict.Assignments[0].CourseId : "수업";

    private static bool IsMovedFixedCourse(
        ConflictItem conflict, IReadOnlyList<SolutionAssignment> assignments, IReadOnlyList<Course> courses)
    {
        if (conflict.Assignments is not { Count: > 0 }) return false;
        var courseId = conflict.Assignments[0].CourseId;
        var course = courses.FirstOrDefault(item => item.Id == courseId);
        return course != null && assignments
            .Where(assignment => assignment.CourseId == courseId)
            .Select(assignment => (assignment.Day, assignment.Period))
            .Distinct()
            .Count() >= course.FixedSlots.Count;
    }
}
