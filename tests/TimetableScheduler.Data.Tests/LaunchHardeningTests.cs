using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class LaunchHardeningTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "launch-hardening-" + Guid.NewGuid().ToString("N"));
    public LaunchHardeningTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public void IncompleteDraftCanBeSavedButCannotBeFinalized()
    {
        var workspace = CreateWorkspace();
        var draft = workspace.SaveTimetable("미완성", Array.Empty<SolutionAssignment>());
        Assert.Contains(workspace.ValidateSavedTimetable(draft), issue => issue.Code == "COURSE_HOURS");
        Assert.Throws<InvalidOperationException>(() => workspace.FinalizeSavedTimetable(draft.Id));
        Assert.Null(workspace.FinalizedTimetableId);
    }

    [Fact]
    public void CapacityOverflowCanSaveAsDraftButUnknownReferencesStillBlock()
    {
        var workspace = CreateWorkspace();
        Assert.Contains(TimetableValidator.Validate(workspace, Assign("R1")), issue => issue.Code == "ROOM_CAPACITY");
        var draft = workspace.SaveTimetable("정원 초과", Assign("R1"));
        Assert.True(draft.IsDraft);
        Assert.Throws<InvalidOperationException>(() => workspace.FinalizeSavedTimetable(draft.Id));
        Assert.Throws<InvalidOperationException>(() => workspace.SaveTimetable("없는 강의실", Assign("missing")));
        Assert.Throws<InvalidOperationException>(() => workspace.SaveTimetable("없는 교과목", new[] { new SolutionAssignment("missing", 0, 1, "R1") }));
        Assert.Single(workspace.SavedTimetables);
    }

    [Fact]
    public void MultiRoomCapacityIsCombinedAndSavedInputIsUsedForFinalization()
    {
        var workspace = CreateWorkspace();
        workspace.AddRoom(new Room { Id = "R2", Name = "큰 강의실", Capacity = 60 });
        var course = workspace.Courses.Single();
        course.FixedRooms = new() { "R1", "R2" };
        workspace.UpdateCourse(course);
        var rows = new[] { new SolutionAssignment("C1", 0, 1, "R1", "a1"), new SolutionAssignment("C1", 0, 1, "R2", "a1") };
        var saved = workspace.SaveTimetable("두 강의실", rows);
        Assert.DoesNotContain(workspace.ValidateSavedTimetable(saved), issue => issue.IsError);
        course.HoursPerWeek = 3;
        workspace.UpdateCourse(course);
        workspace.FinalizeSavedTimetable(saved.Id);
        Assert.Equal(saved.Id, workspace.FinalizedTimetableId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExcelTeachingHoursDoNotUseCredits(bool explicitHours)
    {
        var path = Path.Combine(_directory, "hours.xlsx");
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("개설강좌");
            var headers = new[] { "이수 대상 학년", "이수 구분", "교과목명", "학점", "교과목코드", "담당교수", "수강학과", "강의시간(강의실)", "시수" };
            var values = new[] { "1", "필수", "실습", "2", "C1-01", "교수", "학과", explicitHours ? "월12/R1" : "월123/R1", explicitHours ? "3" : "" };
            for (var i = 0; i < headers.Length; i++) { sheet.Cell(1, i + 1).Value = headers[i]; sheet.Cell(2, i + 1).Value = values[i]; }
            workbook.SaveAs(path);
        }
        Assert.Equal(3, Assert.Single(XlsxLoader.Load(path).Courses).HoursPerWeek);
    }

    [Fact]
    public void StorageMigrationCopiesLegacyDataWithoutOverwritingOrDeletingIt()
    {
        var legacy = new SqliteRepository(Path.Combine(_directory, "legacy.db"));
        legacy.EnsureCreated();
        legacy.CreateProject("이전 프로젝트");
        var destination = AppDataStorage.ResolveDatabasePath(Path.Combine(_directory, "data"), legacy.DbPath);
        Assert.True(File.Exists(legacy.DbPath));
        Assert.Equal("이전 프로젝트", Assert.Single(new SqliteRepository(destination).LoadProjects()).Name);
        legacy.CreateProject("나중에 생긴 원본 프로젝트");
        Assert.Equal(destination, AppDataStorage.ResolveDatabasePath(Path.Combine(_directory, "data"), legacy.DbPath));
        Assert.Single(new SqliteRepository(destination).LoadProjects());
        Assert.Equal(2, legacy.LoadProjects().Count);
    }

    [Fact]
    public async Task AutomaticSchedulingUsesARoomWithEnoughSeats()
    {
        var workspace = CreateWorkspace();
        workspace.AddRoom(new Room { Id = "R2", Name = "큰 강의실", Capacity = 100 });
        var result = await new SolverService().SolveAsync(workspace, new DiverseSolverOptions { TotalSolutions = 1, TimeLimitSec = 3 });
        Assert.NotEmpty(result.Solutions);
        Assert.All(result.Solutions.SelectMany(solution => solution), assignment => Assert.Equal("R2", assignment.RoomId));
    }

    [Fact]
    public void ProvidedExcelTemplateCanBeImportedWithSeparateCreditsAndHours()
    {
        var path = Path.Combine(_directory, "template.xlsx");
        XlsxLoader.SaveTemplate(path);
        Assert.Equal(3, Assert.Single(XlsxLoader.Load(path).Courses).HoursPerWeek);
    }

    [Fact]
    public void SchoolBlockedTimeDoesNotCountAsAnUnplacedClass()
    {
        var workspace = CreateWorkspace();
        var room = workspace.Rooms.Single();
        room.Capacity = 100;
        workspace.UpdateRoom(room);
        workspace.AddCourse(new Course
        {
            Id = "SCHOOL", Name = "학교 공통 시간", Grade = 1, HoursPerWeek = 1,
            IsSchoolFixed = true, FixedSlots = new() { new TimeSlot(4, 9) }
        });
        var saved = workspace.SaveTimetable("학교 시간 포함", Assign("R1"));
        Assert.DoesNotContain(workspace.ValidateSavedTimetable(saved), issue => issue.IsError);
        workspace.FinalizeSavedTimetable(saved.Id);
        Assert.Equal(saved.Id, workspace.FinalizedTimetableId);
    }

    private WorkspaceService CreateWorkspace()
    {
        var workspace = new WorkspaceService(new SqliteRepository(Path.Combine(_directory, Guid.NewGuid() + ".db")));
        workspace.CreateEmptyProject("프로젝트");
        workspace.AddProfessor(new Professor { Id = "P1", Name = "교수" });
        workspace.AddRoom(new Room { Id = "R1", Name = "강의실", Capacity = 20 });
        workspace.AddCourse(new Course { Id = "C1", Name = "수업", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1", ExpectedEnrollment = 80 });
        return workspace;
    }

    private static SolutionAssignment[] Assign(string room) => new[] { new SolutionAssignment("C1", 0, 1, room, "a1") };
    public void Dispose() { SqliteConnection.ClearAllPools(); Directory.Delete(_directory, recursive: true); }
}
