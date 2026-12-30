using System.Diagnostics;
using Google.OrTools.Sat;
using TimetableScheduler.Domain;

namespace TimetableScheduler.Solver;

/// <summary>
/// A smallest set of courses that still cannot be scheduled on its own.
/// <see cref="IsMinimal"/> is false when the time budget ran out before the set was fully reduced.
/// </summary>
public sealed record InfeasibleCore(IReadOnlyList<Course> Courses, bool IsMinimal);

/// <summary>
/// Explains an INFEASIBLE result the rule-based diagnostics could not explain, by shrinking the
/// course list to a small subset that is still infeasible. Courses linked by Cross stay together.
/// </summary>
public static class InfeasibilityExplainer
{
    public static InfeasibleCore? FindCore(
        SchedulerInput input,
        bool considerRetakeStudents,
        TimeSpan budget,
        CancellationToken cancellationToken = default)
    {
        var clock = Stopwatch.StartNew();
        var schedulable = SchoolFixedTimePolicy.SchedulableCourses(input.Courses);
        var schoolFixed = SchoolFixedTimePolicy.SchoolFixedCourses(input.Courses).ToList();
        var units = CrossLinkedUnits(schedulable, input.CrossGroups);
        if (units.Count == 0) return null;

        bool? Infeasible(IReadOnlyList<List<Course>> subset)
        {
            var remaining = budget - clock.Elapsed;
            if (remaining <= TimeSpan.Zero || cancellationToken.IsCancellationRequested) return null;
            var courses = subset.SelectMany(unit => unit).ToList();
            var baseIds = courses.Select(c => DomainHelpers.BaseId(c.Id)).ToHashSet(StringComparer.Ordinal);
            var crosses = input.CrossGroups.Where(g => g.BaseIds.All(baseIds.Contains)).ToList();
            var retakes = DiverseSolver.EffectiveRetakes(courses, input.RetakeScenarios, considerRetakeStudents)?
                .Where(r => baseIds.Contains(r.RetakeBaseId)).ToList();
            var built = ModelBuilder.Build(courses, input.Professors, input.Rooms, crosses, retakes,
                schoolFixed, input.SchedulePolicy, input.ProfessorTimePreferences);
            var solver = new CpSolver
            {
                StringParameters = "max_time_in_seconds:" +
                    Math.Min(5, remaining.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture),
            };
            var status = solver.Solve(built.Model);
            return status switch
            {
                CpSolverStatus.Infeasible => true,
                CpSolverStatus.Feasible or CpSolverStatus.Optimal => false,
                _ => null,
            };
        }

        // One unit alone that cannot be placed is the clearest explanation.
        foreach (var unit in units)
        {
            var single = Infeasible(new[] { unit });
            if (single == true) return new InfeasibleCore(unit, true);
            if (single == null && (clock.Elapsed >= budget || cancellationToken.IsCancellationRequested)) return null;
        }

        // Otherwise shrink the whole list: drop chunks while the rest stays infeasible.
        var core = units.ToList();
        var minimal = true;
        for (var chunk = Math.Max(1, core.Count / 2); ; chunk = Math.Max(1, chunk / 2))
        {
            for (var start = 0; start < core.Count && core.Count > 1;)
            {
                var take = Math.Min(chunk, core.Count - start);
                var trial = core.Take(start).Concat(core.Skip(start + take)).ToList();
                var result = trial.Count == 0 ? false : Infeasible(trial);
                if (result == true) { core = trial; continue; }
                if (result == null) { minimal = false; if (clock.Elapsed >= budget || cancellationToken.IsCancellationRequested) goto done; }
                start += take;
            }
            if (chunk == 1) break;
        }
    done:
        // Without any reduction the "core" is just the whole project, which explains nothing.
        if (core.Count == units.Count && units.Count > 1) return null;
        return new InfeasibleCore(core.SelectMany(unit => unit).ToList(), minimal);
    }

    /// <summary>User-facing message (GE-035) naming the core courses and what they have in common.</summary>
    public static string Describe(InfeasibleCore core, SchedulerInput input)
    {
        var courses = core.Courses;
        var profs = input.Professors.ToDictionary(p => p.Id, StringComparer.Ordinal);
        var rooms = input.Rooms.ToDictionary(r => r.Id, StringComparer.Ordinal);
        string CourseLabel(Course c) => string.IsNullOrWhiteSpace(c.Name) ? c.Id : $"{c.Name}({c.Id})";
        string ProfLabel(string id) => profs.TryGetValue(id, out var p) && !string.IsNullOrWhiteSpace(p.Name) ? p.Name : id;
        string RoomLabel(string id) => rooms.TryGetValue(id, out var r) && !string.IsNullOrWhiteSpace(r.Name) ? r.Name : id;

        var hints = new List<string>();
        var profCounts = courses.SelectMany(c => DomainHelpers.CourseProfIds(c)).GroupBy(id => id, StringComparer.Ordinal).ToList();
        var sharedProfs = courses.Count == 1
            ? profCounts.Select(g => g.Key).ToList()
            : profCounts.Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (sharedProfs.Count > 0)
            hints.Add($"교수 불가 시간·담당 시수({string.Join(", ", sharedProfs.Select(ProfLabel))})");
        if (courses.Any(c => c.IsFixed && !c.IsSchoolFixed))
            hints.Add("시간고정");
        if (courses.Any(c => c.CoteachProfs.Count > 0))
            hints.Add("팀티칭 교수");
        var roomLimited = courses.Where(c => c.FixedRooms.Count > 0 || c.UnavailableRooms.Count > 0).ToList();
        var limitedRoomIds = roomLimited.SelectMany(c => c.FixedRooms).Distinct().ToList();
        if (roomLimited.Count > 0)
            hints.Add(limitedRoomIds.Count > 0
                ? $"고정/불가 강의실({string.Join(", ", limitedRoomIds.Select(RoomLabel))})"
                : "불가 강의실");
        if (courses.Any(c => c.ExpectedEnrollment is > 0))
            hints.Add("수강 인원과 강의실 정원");
        if (courses.Select(c => DomainHelpers.BaseId(c.Id)).Distinct().Count() > 1
            && courses.Select(c => c.Grade).Distinct().Count() == 1)
            hints.Add($"같은 {AcademicLevels.DisplayName(courses[0].Grade)} 과목끼리 시간이 겹치지 않아야 하는 조건");
        var baseIds = courses.Select(c => DomainHelpers.BaseId(c.Id)).ToHashSet(StringComparer.Ordinal);
        if (input.CrossGroups.Any(g => g.BaseIds.All(baseIds.Contains)))
            hints.Add("Cross");
        if (courses.Any(c => c.BlockStructure.Count > 1))
            hints.Add("블록구조(블록마다 다른 요일)");
        if (SchedulePolicyRules.UsesFlexibleLunch(input.SchedulePolicy))
            hints.Add("점심 4·5교시 중 하나 비우기");

        var subject = courses.Count == 1
            ? $"{CourseLabel(courses[0])} 과목은 혼자서도 배치할 자리가 없습니다."
            : $"다음 과목들만 모아도 함께 배치할 수 없습니다: {string.Join(", ", courses.Select(CourseLabel).Distinct())}.";
        var tail = core.IsMinimal ? "" : " (시간 제한으로 범위를 끝까지 좁히지 못했습니다.)";
        return $"GE-035: {subject} 확인할 조건: {string.Join(", ", hints.DefaultIfEmpty("교수 불가 시간, 블록구조, 강의실 조건"))}.{tail}";
    }

    /// <summary>Sections of one course, plus every course tied to it by Cross, form one unit.</summary>
    private static List<List<Course>> CrossLinkedUnits(IReadOnlyList<Course> courses, IReadOnlyList<CrossGroup> crosses)
    {
        var byBase = ConstraintHelpers.GroupByBaseId(courses);
        var parent = byBase.Keys.ToDictionary(k => k, k => k, StringComparer.Ordinal);
        string Find(string k) => parent[k] == k ? k : parent[k] = Find(parent[k]);
        foreach (var cross in crosses)
        {
            var ids = cross.BaseIds.Where(parent.ContainsKey).ToList();
            for (var i = 1; i < ids.Count; i++) parent[Find(ids[i])] = Find(ids[0]);
        }
        return byBase.Keys
            .GroupBy(Find, StringComparer.Ordinal)
            .Select(g => g.SelectMany(baseId => byBase[baseId]).ToList())
            .ToList();
    }
}
