using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class ProjectInputReadinessValidatorTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"readiness_{Guid.NewGuid():N}.db");

    [Fact]
    public void Validate_UsesPersistedMatricesAndCarriesExactEntityIds()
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
        Assert.Contains(missing, issue => issue.RuleCode == "INPUT-ROOM-AVAILABILITY-MISSING" && issue.EntityId == "R1" && !issue.IsError);

        workspace.SaveProfessorTimePreferences("P1", new ProfessorPreferenceMatrixModel()
            .ToRecords(workspace.ActiveProjectId, "P1"));
        var roomRows = new RoomAvailabilityMatrixModel().ToRecords(workspace.ActiveProjectId, "R1")
            .Select(row => row with { IsAvailable = false, UnavailableReason = "폐쇄" })
            .ToArray();
        workspace.SaveRoomAvailability("R1", roomRows);

        var unusable = ProjectInputReadinessValidator.Validate(workspace);
        Assert.DoesNotContain(unusable, issue => issue.RuleCode.EndsWith("MISSING", StringComparison.Ordinal));
        Assert.Contains(unusable, issue => issue.RuleCode == "INPUT-ROOM-UNUSABLE" && issue.EntityId == "R1" && issue.IsError);

        roomRows[0] = roomRows[0] with { IsAvailable = true, UnavailableReason = null };
        workspace.SaveRoomAvailability("R1", roomRows);
        Assert.Empty(ProjectInputReadinessValidator.Validate(workspace));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
