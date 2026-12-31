using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class InputEntityDeletionTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"input-delete_{Guid.NewGuid():N}.db");

    [Fact]
    public void DeleteProfessor_ClearsCourseReferencesAndPersistedPreferences()
    {
        var workspace = CreateWorkspace();
        workspace.SaveProfessorTimePreferences("P1", new[]
        {
            new ProfessorTimePreferenceRecord(workspace.ActiveProjectId, "P1", 0, 1, ProjectInputState.Unavailable),
        });

        workspace.DeleteProfessor("P1");
        workspace.Reload();

        Assert.DoesNotContain(workspace.Professors, professor => professor.Id == "P1");
        var course = Assert.Single(workspace.Courses);
        Assert.Equal("", course.ProfessorId);
        Assert.DoesNotContain("P1", course.CoteachProfs);
        Assert.Contains("P2", course.CoteachProfs);
        Assert.Empty(workspace.GetProfessorTimePreferences("P1"));
    }

    [Fact]
    public void DeleteRoom_ClearsCourseRoomReferencesAndPersistsDeletion()
    {
        var workspace = CreateWorkspace();
        workspace.AddCourse(new Course
        {
            Id = "C2",
            Name = "불가 강의실 과목",
            UnavailableRooms = new List<string> { "R1", "R2" },
        });

        workspace.DeleteRoom("R1");
        workspace.Reload();

        Assert.DoesNotContain(workspace.Rooms, room => room.Id == "R1");
        var fixedCourse = Assert.Single(workspace.Courses, course => course.Id == "C1");
        Assert.DoesNotContain("R1", fixedCourse.FixedRooms);
        Assert.Contains("R2", fixedCourse.FixedRooms);
        Assert.DoesNotContain("R1", fixedCourse.UnavailableRooms);
        Assert.Contains("R2", fixedCourse.UnavailableRooms);
        var unavailableCourse = Assert.Single(workspace.Courses, course => course.Id == "C2");
        Assert.DoesNotContain("R1", unavailableCourse.UnavailableRooms);
        Assert.Contains("R2", unavailableCourse.UnavailableRooms);
    }

    private WorkspaceService CreateWorkspace()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        var workspace = new WorkspaceService(repository);
        workspace.AddProfessor(new Professor { Id = "P1", Name = "삭제 대상" });
        workspace.AddProfessor(new Professor { Id = "P2", Name = "유지 대상" });
        workspace.AddRoom(new Room { Id = "R1", Name = "삭제 대상" });
        workspace.AddRoom(new Room { Id = "R2", Name = "유지 대상" });
        workspace.AddCourse(new Course
        {
            Id = "C1",
            Name = "과목",
            Grade = 1,
            HoursPerWeek = 1,
            ProfessorId = "P1",
            CoteachProfs = new List<string> { "P1", "P2" },
            FixedRooms = new List<string> { "R1", "R2" },
            UnavailableRooms = new List<string> { "R1", "R2" },
        });
        return workspace;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
