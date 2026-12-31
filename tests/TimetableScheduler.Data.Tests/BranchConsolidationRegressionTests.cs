using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class BranchConsolidationRegressionTests : IDisposable
{
    private readonly List<string> _files = new();

    private string FilePath()
    {
        var path = Path.Combine(Path.GetTempPath(), $"branch-233-{Guid.NewGuid():N}.db");
        _files.Add(path);
        return path;
    }

    private SqliteRepository Repository()
    {
        var repository = new SqliteRepository(FilePath());
        repository.EnsureCreated();
        return repository;
    }

    private static AppData Inputs() => new(
        [new Course { Id = "C", Name = "수업", Grade = 1, ProfessorId = "P", HoursPerWeek = 1,
            BlockStructure = [1], UnavailableRoomRule = CourseUnavailableRoomRule.NonLab, UnavailableRooms = ["R"] }],
        [new Professor { Id = "P", Name = "교수" }, new Professor { Id = "OLD", Name = "비활성 교수", IsActive = false }],
        [new Room { Id = "R", Name = "강의실", UnavailableSlots = [new TimeSlot(2, 11)] }], [], []);

    [Fact]
    public void Version16UpgradePreservesFirstRunSettingsContactAndCourseConnections()
    {
        var repository = Repository();
        var data = Inputs();
        data.Courses.Single().UnavailableRoomRule = CourseUnavailableRoomRule.Manual;
        data.Professors.RemoveAt(1);
        repository.SaveAll(data);
        repository.SaveSchoolOnboarding("시험 학교", "시험 담당자");
        var guide = repository.LoadFirstRunGuide();
        using (var connection = new SqliteConnection($"Data Source={repository.DbPath}"))
        {
            connection.Open();
            connection.Execute(@"DELETE FROM SchemaMigrations WHERE Version IN (17,18,19);
                ALTER TABLE Professors DROP COLUMN IsActive;
                ALTER TABLE ProjectCourseSections DROP COLUMN UnavailableRoomRule;
                ALTER TABLE Rooms DROP COLUMN UnavailableSlotsJson;");
        }

        var upgraded = new SqliteRepository(repository.DbPath);
        upgraded.EnsureCreated();
        var restored = upgraded.LoadAll();

        Assert.Equal(guide, upgraded.LoadFirstRunGuide());
        Assert.Equal(new SchoolOnboardingRecord(true, "시험 학교", "시험 담당자"), upgraded.LoadSchoolOnboarding());
        Assert.Equal("P", Assert.Single(restored.Courses).ProfessorId);
        Assert.True(Assert.Single(restored.Professors).IsActive);
        Assert.Empty(Assert.Single(restored.Rooms).UnavailableSlots);
        Assert.True(File.Exists(upgraded.LastMigrationBackupPath));
        using var check = new SqliteConnection($"Data Source={repository.DbPath}");
        check.Open();
        Assert.Equal(19, check.ExecuteScalar<int>("SELECT MAX(Version) FROM SchemaMigrations"));
        Assert.Equal("first-run-guide", check.ExecuteScalar<string>("SELECT Name FROM SchemaMigrations WHERE Version=16"));
    }

    [Fact]
    public void NewFieldsSurviveTransferAndCloneWithoutChangingTheSourceOrExistingProject()
    {
        var source = Repository();
        var workspace = new WorkspaceService(source);
        var sourceProject = workspace.CreateEmptyProject("전달할 프로젝트", 2026, "1학기");
        source.SaveAll(Inputs(), sourceProject.Id);
        var exported = FilePath();
        source.ExportProject(sourceProject.Id, exported);
        var sourceBytes = SHA256.HashData(File.ReadAllBytes(exported));
        var destination = Repository();
        var ownWorkspace = new WorkspaceService(destination);
        var ownProject = ownWorkspace.CreateEmptyProject("기존 프로젝트", 2026, "1학기");
        ownWorkspace.AddRoom(new Room { Id = "OWN", Name = "기존 강의실" });
        var imported = destination.ImportProject(exported);
        var copied = destination.CloneProject(imported.Id, "복사본");

        Assert.Equal(sourceBytes, SHA256.HashData(File.ReadAllBytes(exported)));
        Assert.Equal("OWN", Assert.Single(destination.LoadAll(ownProject.Id).Rooms).Id);
        foreach (var project in new[] { imported, copied })
        {
            var data = destination.LoadAll(project.Id);
            Assert.False(data.Professors.Single(professor => professor.Id == "OLD").IsActive);
            Assert.Equal(new[] { new TimeSlot(2, 11) }, Assert.Single(data.Rooms).UnavailableSlots);
            Assert.Equal(CourseUnavailableRoomRule.NonLab, Assert.Single(data.Courses).UnavailableRoomRule);
            Assert.Equal(new[] { "R" }, Assert.Single(data.Courses).UnavailableRooms);
        }
    }

    [Fact]
    public void RoomUnavailablePlacementCanResumeAsDraftButCannotFinalize()
    {
        var repository = Repository();
        var workspace = new WorkspaceService(repository);
        workspace.CreateEmptyProject("강의실 불가시간 임시 저장", 2026, "1학기");
        workspace.AddProfessor(new Professor { Id = "P", Name = "교수" });
        workspace.AddRoom(new Room { Id = "R", Name = "강의실", UnavailableSlots = [new TimeSlot(0, 1)] });
        workspace.AddCourse(new Course { Id = "C", Name = "수업", Grade = 1, ProfessorId = "P", HoursPerWeek = 1, BlockStructure = [1] });
        var saved = workspace.SaveTimetable("임시 저장", [new SolutionAssignment("C", 0, 1, "R")]);
        var reopened = new WorkspaceService(new SqliteRepository(repository.DbPath));
        var draft = Assert.Single(reopened.SavedTimetables);

        Assert.Equal(saved.Id, draft.Id);
        Assert.True(draft.IsDraft);
        Assert.Contains(reopened.ValidateSavedTimetable(draft), issue => issue.Code == "RoomUnavailable" && issue.IsError);
        Assert.Throws<InvalidOperationException>(() => reopened.FinalizeSavedTimetable(draft.Id));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var path in _files)
            if (File.Exists(path)) File.Delete(path);
    }
}
