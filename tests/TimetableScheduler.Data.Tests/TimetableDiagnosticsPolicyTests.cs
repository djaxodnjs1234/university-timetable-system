using TimetableScheduler.Domain;
using TimetableScheduler.Solver;

namespace TimetableScheduler.Data.Tests;

public sealed class TimetableDiagnosticsPolicyTests
{
    private static readonly Professor[] Professors = { new() { Id = "P1", Name = "Professor" } };
    private static readonly Room[] Rooms = { new() { Id = "R1", Name = "Room" } };

    [Fact]
    public void ThirtyCourses_AreCheckedByRequiredSlotsRatherThanCourseCount()
    {
        List<Course> Courses(int hours) => Enumerable.Range(1, 30)
            .Select(index => new Course
            {
                Id = $"C{index}", Name = $"Course {index}", Grade = 1,
                HoursPerWeek = hours, ProfessorId = "P1", BlockStructure = new List<int> { hours },
            }).ToList();

        Assert.DoesNotContain(TimetableDiagnostics.GetInputErrors(Courses(1), Professors, Rooms),
            issue => issue.Id == "IE-038");
        Assert.Contains(TimetableDiagnostics.GetInputErrors(Courses(2), Professors, Rooms),
            issue => issue.Id == "IE-038");
        Assert.Contains(TimetableDiagnostics.GetGenerationErrors(Courses(2), Professors, Rooms),
            issue => issue.Id == "GE-027");
    }

    [Fact]
    public void FixedOverlap_IsReportedDuringInputValidation()
    {
        var courses = new[]
        {
            FixedCourse("A", 1, "P1", 1),
            FixedCourse("B", 1, "P2", 1),
        };
        var professors = new[] { Professors[0], new Professor { Id = "P2", Name = "P2" } };
        var rooms = new[] { Rooms[0], new Room { Id = "R2", Name = "R2" } };

        Assert.Contains(TimetableDiagnostics.GetInputErrors(courses, professors, rooms),
            issue => issue.Id == "IE-016");
    }

    [Fact]
    public void SharedProfessorWithOneAvailableSlotAndThreeCourses_IsRejectedAtBothStages()
    {
        var professor = new Professor
        {
            Id = "P1", Name = "Professor",
            UnavailableSlots = Enumerable.Range(0, 5)
                .SelectMany(day => Enumerable.Range(1, 9).Select(period => new TimeSlot(day, period)))
                .Where(slot => slot != new TimeSlot(0, 1)).ToList(),
        };
        var courses = Enumerable.Range(1, 3).Select(index => new Course
        {
            Id = $"C{index}", Name = $"C{index}", Grade = 1,
            HoursPerWeek = 1, ProfessorId = "P1", BlockStructure = new List<int> { 1 },
        }).ToList();

        Assert.Contains(TimetableDiagnostics.GetInputErrors(courses, new[] { professor }, Rooms),
            issue => issue.Id == "IE-044");
        Assert.Contains(TimetableDiagnostics.GetGenerationErrors(courses, new[] { professor }, Rooms),
            issue => issue.Id == "GE-035");
    }

    [Fact]
    public void LunchPolicy_RejectsFixedLunchAndBothFlexibleCandidates()
    {
        var courses = new[] { FixedCourse("A", 1, "P1", 4), FixedCourse("B", 2, "P2", 5) };
        var professors = new[] { Professors[0], new Professor { Id = "P2", Name = "P2" } };
        var rooms = new[] { Rooms[0], new Room { Id = "R2", Name = "R2" } };
        var ban4 = new SchedulePolicy { LunchMode = LunchPolicyMode.BanPeriod4 };
        var flexible = new SchedulePolicy { LunchMode = LunchPolicyMode.BanOneOfPeriods4And5 };

        Assert.Contains(TimetableDiagnostics.GetInputErrors(courses, professors, rooms, schedulePolicy: ban4),
            issue => issue.Id == "IE-011");
        Assert.Contains(TimetableDiagnostics.GetGenerationErrors(courses, professors, rooms, schedulePolicy: ban4),
            issue => issue.Id == "GE-002");
        Assert.Contains(TimetableDiagnostics.GetInputErrors(courses, professors, rooms, schedulePolicy: flexible),
            issue => issue.Id == "IE-043");
        Assert.Contains(TimetableDiagnostics.GetGenerationErrors(courses, professors, rooms, schedulePolicy: flexible),
            issue => issue.Id == "GE-034");
        Assert.DoesNotContain(TimetableDiagnostics.GetInputErrors(courses, professors, rooms,
            schedulePolicy: new SchedulePolicy { LunchMode = LunchPolicyMode.None }),
            issue => issue.Id is "IE-011" or "IE-043");
    }

    private static Course FixedCourse(string id, int grade, string professorId, int period) => new()
    {
        Id = id, Name = id, Grade = grade, HoursPerWeek = 1, ProfessorId = professorId,
        IsFixed = true, FixedSlots = new List<TimeSlot> { new(0, period) },
        BlockStructure = new List<int> { 1 },
    };
}
