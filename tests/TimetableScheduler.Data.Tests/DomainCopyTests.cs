using System.Collections;
using System.Reflection;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

// Session workspaces, snapshots, undo states and the input back-baseline all rely on deep copies of
// the input entities. These tests pin the copy contract: every writable property is copied, list
// properties are new instances, and the deprecated professor room restriction is dropped.
public sealed class DomainCopyTests
{
    [Fact]
    public void SessionSnapshotCopiesEveryWritablePropertyIntoIndependentLists()
    {
        var source = PopulatedData();

        var snapshot = WorkspaceService.CreateSession(source).Snapshot();

        Assert.Equal(source.SchedulePolicy.LunchMode, snapshot.SchedulePolicy.LunchMode);
        Assert.Equal(source.SchedulePolicy.AcademicLevels, snapshot.SchedulePolicy.AcademicLevels);
        Assert.NotSame(source.SchedulePolicy.AcademicLevels, snapshot.SchedulePolicy.AcademicLevels);
        AssertCopied(source.Courses.Single(), snapshot.Courses.Single());
        AssertCopied(source.Rooms.Single(), snapshot.Rooms.Single());
        AssertCopied(source.CrossGroups.Single(), snapshot.CrossGroups.Single());
        AssertCopied(source.RetakeScenarios.Single(), snapshot.RetakeScenarios.Single());
        AssertCopied(source.Professors.Single(), snapshot.Professors.Single(), nameof(Professor.UnavailableRooms));
        Assert.Empty(snapshot.Professors.Single().UnavailableRooms);
    }

    [Fact]
    public void AppDataDeepCopyIsIndependentOfTheSource()
    {
        var source = PopulatedData();

        var copy = source.DeepCopy();
        source.Courses.Single().FixedSlots.Add(new TimeSlot(4, 9));
        source.Professors.Single().UnavailableSlots.Clear();
        source.CrossGroups.Single().BaseIds.Add("Z");
        source.SchedulePolicy.AcademicLevels.Clear();

        Assert.Equal(source.SchedulePolicy.LunchMode, copy.SchedulePolicy.LunchMode);
        Assert.NotEmpty(copy.SchedulePolicy.AcademicLevels);
        Assert.Equal(2, copy.Courses.Single().FixedSlots.Count);
        Assert.Single(copy.Professors.Single().UnavailableSlots);
        Assert.Equal(["A", "B"], copy.CrossGroups.Single().BaseIds);
    }

    private static AppData PopulatedData() => new(
        [new Course
        {
            Id = "C-01", Name = "운영체제", Grade = 3, HoursPerWeek = 3, CourseType = "전선",
            ProfessorId = "P1", ExpectedEnrollment = 40, Section = 2, Department = "학부",
            FixedRooms = ["R1"], UnavailableRooms = ["R2"], BlockStructure = [1, 2], IsFixed = true,
            FixedSlots = [new TimeSlot(0, 1), new TimeSlot(0, 2)], IsSchoolFixed = true,
            SchoolFixedTargetGrade = 3, CoteachProfs = ["P2"],
        }],
        [new Professor { Id = "P1", Name = "교수", IsActive = false, UnavailableSlots = [new TimeSlot(1, 3)], UnavailableRooms = ["R2"] }],
        [new Room { Id = "R1", Name = "강의실", IsLab = true, Capacity = 60, IsImportedFromExcel = true, UnavailableSlots = [new TimeSlot(3, 13)] }],
        [new CrossGroup { Id = "X1", BaseIds = ["A", "B"] }],
        [new RetakeScenario { CurrentGrade = 3, RetakeBaseId = "A" }])
    {
        SchedulePolicy = new SchedulePolicy { LunchMode = LunchPolicyMode.BanOneOfPeriods4And5 },
    };

    private static void AssertCopied<T>(T source, T copy, params string[] excluded) where T : class
    {
        Assert.NotSame(source, copy);
        foreach (var property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                     .Where(property => property.CanWrite && !excluded.Contains(property.Name)))
        {
            var expected = property.GetValue(source);
            var actual = property.GetValue(copy);
            if (expected is IList expectedList)
            {
                Assert.NotSame(expected, actual);
                Assert.Equal(expectedList.Cast<object>(), ((IList)actual!).Cast<object>());
                Assert.NotEmpty(expectedList);
            }
            else
            {
                Assert.Equal(expected, actual);
            }
        }
    }
}
