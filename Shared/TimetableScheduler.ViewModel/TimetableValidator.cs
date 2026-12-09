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
        AppData? snapshot = null, bool requireComplete = true)
    {
        snapshot ??= workspace.SchedulingSnapshot();
        var issues = ConflictDetector.Detect(assignments, snapshot.Courses, snapshot.Professors,
                snapshot.CrossGroups, null, false, snapshot.SchedulePolicy, lunchPeriodsByDay)
            .Select(conflict => new TimetableValidationIssue(conflict.Type.ToString(), conflict.Description,
                conflict.Severity == ConflictSeverity.Error,
                conflict.Assignments?.FirstOrDefault().CourseId,
                conflict.Assignments?.FirstOrDefault().RoomId,
                conflict.Day, conflict.Period))
            .ToList();

        var rooms = snapshot.Rooms.ToDictionary(room => room.Id);
        var resolved = assignments.Select(assignment => (Assignment: assignment,
            Course: ConflictDetector.ResolveCourseForAssignment(assignment, snapshot.Courses))).ToList();
        foreach (var (assignment, course) in resolved)
        {
            if (assignment.Day < 0 || assignment.Day >= Constants.Days || !SchedulePeriods.All.Contains(assignment.Period))
                issues.Add(new("INVALID_SLOT", "지원하지 않는 요일 또는 교시입니다.", true, assignment.CourseId, assignment.RoomId, assignment.Day, assignment.Period));
            if (!rooms.ContainsKey(assignment.RoomId))
                issues.Add(new("UNKNOWN_ROOM", "등록되지 않은 강의실에 배치되었습니다.", true, assignment.CourseId, assignment.RoomId, assignment.Day, assignment.Period));
            if (course is null)
            {
                issues.Add(new("UNKNOWN_COURSE", "배치된 수업의 교과목을 확인할 수 없습니다.", true, assignment.CourseId));
                continue;
            }
            foreach (var professorId in DomainHelpers.CourseProfIds(course))
                if (workspace.GetProfessorTimePreferences(professorId).Any(row =>
                    row.State == ProjectInputState.Unavailable && row.Day == assignment.Day && row.Period == assignment.Period))
                    issues.Add(new TimetableValidationIssue("PROFESSOR_UNAVAILABLE", "교수 불가시간에 배치되었습니다.", true,
                        assignment.CourseId, assignment.RoomId, assignment.Day, assignment.Period));
        }
        foreach (var course in snapshot.Courses)
        {
            var courseAssignments = resolved.Where(row => ReferenceEquals(row.Course, course)).Select(row => row.Assignment).ToList();
            var hours = courseAssignments.Select(row => (row.Day, row.Period)).Distinct().Count();
            if (requireComplete && !course.IsSchoolFixed && hours != course.HoursPerWeek)
                issues.Add(new("COURSE_HOURS", $"{course.Name}: 필요한 {course.HoursPerWeek}시수 중 {hours}시수가 배치되었습니다.", true, course.Id));
            foreach (var slot in courseAssignments.GroupBy(row => (row.Day, row.Period)))
            {
                var assignedRooms = slot.Select(row => row.RoomId).Distinct().Select(id => rooms.GetValueOrDefault(id)).ToList();
                if (course.ExpectedEnrollment is > 0 && assignedRooms.All(room => room is { Capacity: > 0 })
                    && assignedRooms.Sum(room => room!.Capacity) < course.ExpectedEnrollment)
                    issues.Add(new("ROOM_CAPACITY", $"{course.Name}: 수강 인원 {course.ExpectedEnrollment}명보다 강의실 정원이 적습니다.", true,
                        course.Id, slot.First().RoomId, slot.Key.Day, slot.Key.Period));
            }
        }
        if (requireComplete && assignments.Count == 0)
            issues.Add(new("EMPTY_TIMETABLE", "수업이 없는 시간표는 확정할 수 없습니다.", true));
        return issues;
    }
}
