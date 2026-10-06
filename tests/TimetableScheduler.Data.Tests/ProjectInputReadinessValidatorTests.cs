using Microsoft.Data.Sqlite;
using System.Text.Json;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class ProjectInputReadinessValidatorTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"readiness_{Guid.NewGuid():N}.db");

    [Fact]
    public void Validate_UsesPersistedProfessorMatrixAndCarriesExactEntityId()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        repository.SaveAll(new AppData(
            new List<Course>
            {
                new() { Id = "C1", Name = "Course", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1", FixedRooms = new List<string> { "R1" } },
            },
            new List<Professor> { new() { Id = "P1", Name = "Professor" } },
            new List<Room> { new() { Id = "R1", Name = "Room", Capacity = 30 } },
            new List<CrossGroup>(),
            new List<RetakeScenario>()));
        var workspace = new WorkspaceService(repository);

        var missing = ProjectInputReadinessValidator.Validate(workspace);
        Assert.Contains(missing, issue => issue.RuleCode == "INPUT-PROF-TIME-MISSING" && issue.EntityId == "P1" && !issue.IsError);

        workspace.SaveProfessorTimePreferences("P1", new ProfessorPreferenceMatrixModel()
            .ToRecords(workspace.ActiveProjectId, "P1"));
        Assert.Empty(ProjectInputReadinessValidator.Validate(workspace));
    }

    [Fact]
    public void DeactivateProfessor_ClearsCourseAssignmentsAndPersistsStatus()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        repository.SaveAll(new AppData(
            new List<Course>
            {
                new() { Id = "C1", Name = "Primary", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1" },
                new() { Id = "C2", Name = "Coteaching", Grade = 1, HoursPerWeek = 1, ProfessorId = "P2", CoteachProfs = new List<string> { "P1" } },
            },
            new List<Professor>
            {
                new() { Id = "P1", Name = "Inactive Professor" },
                new() { Id = "P2", Name = "Active Professor" },
            },
            new List<Room>(),
            new List<CrossGroup>(),
            new List<RetakeScenario>()));

        var workspace = new WorkspaceService(repository);
        var savedSnapshot = JsonSerializer.Serialize(workspace.Snapshot());
        repository.UpsertSavedTimetable(new SavedTimetableRecord(
            "before-deactivation", "Before", DateTime.UtcNow,
            Array.Empty<TimetableAssignmentRow>(), SnapshotJson: savedSnapshot));
        workspace.SetProfessorActive("P1", false);

        var reloaded = new WorkspaceService(repository);
        Assert.False(reloaded.Professors.Single(professor => professor.Id == "P1").IsActive);
        Assert.Empty(reloaded.Courses.Single(course => course.Id == "C1").ProfessorId);
        Assert.Empty(reloaded.Courses.Single(course => course.Id == "C2").CoteachProfs);
        Assert.DoesNotContain(reloaded.SchedulingSnapshot().Professors, professor => professor.Id == "P1");
        Assert.DoesNotContain(ProjectInputReadinessValidator.Validate(reloaded), issue => issue.EntityId == "P1");
        Assert.Equal(savedSnapshot, Assert.Single(repository.LoadSavedTimetables(reloaded.ActiveProjectId)).SnapshotJson);

        reloaded.SetProfessorActive("P1", true);
        Assert.True(new WorkspaceService(repository).Professors.Single(professor => professor.Id == "P1").IsActive);
        Assert.Empty(reloaded.Courses.Single(course => course.Id == "C1").ProfessorId);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
