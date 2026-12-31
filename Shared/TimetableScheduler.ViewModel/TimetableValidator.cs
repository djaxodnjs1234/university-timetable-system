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
        AppData? snapshot = null, bool requireComplete = true,
        IReadOnlyList<SavedManualCrossLinkRow>? manualCrossLinks = null,
        IReadOnlyList<SavedStagedBlockRecord>? stagedBlocks = null,
        bool checkProfessorPreferences = true)
    {
        snapshot ??= workspace.SchedulingSnapshot();
        var conflicts = ConflictDetector.Detect(assignments, snapshot.Courses, snapshot.Professors,
                snapshot.CrossGroups, ManualCrossOverlapRule(assignments, manualCrossLinks), false,
                snapshot.SchedulePolicy, lunchPeriodsByDay, snapshot.Rooms);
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

        var rooms = snapshot.Rooms.ToDictionary(room => room.Id);
        var professors = snapshot.Professors.Select(professor => professor.Id).ToHashSet();
        var resolved = assignments.Select(assignment => (Assignment: assignment,
            Course: ConflictDetector.ResolveCourseForAssignment(assignment, snapshot.Courses))).ToList();
        if (assignments.Where(row => !string.IsNullOrWhiteSpace(row.AssignmentId))
            .GroupBy(row => row.AssignmentId).Any(group => group.Select(row => row.CourseId).Distinct().Count() > 1))
            issues.Add(new("INVALID_ASSIGNMENT_ID", "서로 다른 수업이 같은 배치 식별자를 사용하고 있습니다.", true));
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
            {
                if (!professors.Contains(professorId))
                    issues.Add(new("UNKNOWN_PROFESSOR", "수업의 담당 교수가 등록되어 있지 않습니다.", true, course.Id));
                if (checkProfessorPreferences && workspace.GetProfessorTimePreferences(professorId).Any(row =>
                    row.State == ProjectInputState.Unavailable && row.Day == assignment.Day && row.Period == assignment.Period))
                    issues.Add(new TimetableValidationIssue("PROFESSOR_UNAVAILABLE", "교수 불가시간에 배치되었습니다.", true,
                        assignment.CourseId, assignment.RoomId, assignment.Day, assignment.Period));
            }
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
        if (stagedBlocks is { Count: > 0 })
        {
            issues.Add(new("UNPLACED_BLOCKS", $"보관함에 배치하지 않은 수업 {stagedBlocks.Count}개가 남아 있습니다.", true));
            foreach (var block in stagedBlocks)
            {
                if (!snapshot.Courses.Any(course => course.Id == block.Course.Id && course.Section == block.Course.Section))
                    issues.Add(new("UNKNOWN_COURSE", "보관함 수업의 교과목을 확인할 수 없습니다.", true, block.Course.Id));
                foreach (var roomId in block.Assignments.Select(row => row.RoomId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct())
                    if (!rooms.ContainsKey(roomId))
                        issues.Add(new("UNKNOWN_ROOM", "보관함 수업의 강의실이 등록되어 있지 않습니다.", true, block.Course.Id, roomId));
                foreach (var professorId in DomainHelpers.CourseProfIds(block.Course))
                    if (!professors.Contains(professorId))
                        issues.Add(new("UNKNOWN_PROFESSOR", "보관함 수업의 담당 교수가 등록되어 있지 않습니다.", true, block.Course.Id));
            }
        }
        return issues;
    }

    private static string CourseLabel(ConflictItem conflict) =>
        conflict.Assignments is { Count: > 0 } ? conflict.Assignments[0].CourseId : "수업";

    private static bool IsMovedFixedCourse(
        ConflictItem conflict, IReadOnlyList<SolutionAssignment> assignments, IReadOnlyList<Course> courses)
    {
        if (conflict.Assignments is not { Count: > 0 }) return false;
        var course = ConflictDetector.ResolveCourseForAssignment(conflict.Assignments[0], courses);
        return course is not null && assignments
            .Where(assignment => ReferenceEquals(ConflictDetector.ResolveCourseForAssignment(assignment, courses), course))
            .Select(assignment => (assignment.Day, assignment.Period))
            .Distinct().Count() >= course.FixedSlots.Count;
    }

    /// <summary>
    /// Same-grade overlaps the user made on purpose with manual Cross in the editor. Mirrors the
    /// editor's rule: two courses may share a slot when Cross links connect them at that slot.
    /// </summary>
    public static Func<string, string, int, int, bool>? ManualCrossOverlapRule(
        IReadOnlyList<SolutionAssignment> assignments,
        IReadOnlyList<SavedManualCrossLinkRow>? links)
    {
        if (links is null || links.Count == 0) return null;
        var edgesBySlot = new Dictionary<(int Day, int Period), List<(string Left, string Right)>>();
        foreach (var link in links.Where(link => link.SourceDay == link.TargetDay))
        {
            var source = BlockPeriods(assignments, link.SourceCourseId, link.SourceDay, link.SourcePeriod, link.SourceAssignmentId);
            var target = BlockPeriods(assignments, link.TargetCourseId, link.TargetDay, link.TargetPeriod, link.TargetAssignmentId);
            foreach (var period in source.Intersect(target))
            {
                if (!edgesBySlot.TryGetValue((link.SourceDay, period), out var edges))
                    edgesBySlot[(link.SourceDay, period)] = edges = new();
                edges.Add((link.SourceCourseId, link.TargetCourseId));
            }
        }
        if (edgesBySlot.Count == 0) return null;

        return (left, right, day, period) =>
        {
            if (string.Equals(left, right, StringComparison.Ordinal)) return true;
            if (!edgesBySlot.TryGetValue((day, period), out var edges)) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal) { left };
            var queue = new Queue<string>(seen);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var (a, b) in edges)
                {
                    var next = a == current ? b : b == current ? a : null;
                    if (next is null || !seen.Add(next)) continue;
                    if (next == right) return true;
                    queue.Enqueue(next);
                }
            }
            return false;
        };
    }

    private static HashSet<int> BlockPeriods(
        IReadOnlyList<SolutionAssignment> assignments, string courseId, int day, int start, string? assignmentId)
    {
        HashSet<int> PeriodsFor(bool matchId) => assignments
            .Where(a => a.CourseId == courseId && a.Day == day
                && (!matchId || string.Equals(a.AssignmentId, assignmentId, StringComparison.Ordinal)))
            .Select(a => a.Period)
            .ToHashSet();

        var periods = string.IsNullOrWhiteSpace(assignmentId) ? PeriodsFor(false) : PeriodsFor(true);
        if (!periods.Contains(start)) periods = PeriodsFor(false);
        var block = new HashSet<int>();
        for (var period = start; periods.Contains(period); period++) block.Add(period);
        return block;
    }
}
