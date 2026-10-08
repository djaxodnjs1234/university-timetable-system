using Google.OrTools.Sat;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class RoomAvailabilityTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"room-availability-{Guid.NewGuid():N}.db");

    [Fact]
    public void ExistingRoomsStartAvailableAndStatesSurviveSaveAndClone()
    {
        var repository = new SqliteRepository(_db);
        repository.EnsureCreated();
        var data = Data(new Room { Id = "R1", Name = "강의실" });
        repository.SaveAll(data);
        Assert.Empty(Assert.Single(repository.LoadAll().Rooms).UnavailableSlots);

        data.Rooms[0].UnavailableSlots = new List<TimeSlot> { new(0, 1), new(2, 11) };
        repository.SaveAll(data);
        var clone = repository.CloneProject(ProjectScope.LegacyProjectId, "가용시간 복제", 2027, "1학기");

        Assert.Equal(data.Rooms[0].UnavailableSlots, Assert.Single(repository.LoadAll().Rooms).UnavailableSlots);
        Assert.Equal(data.Rooms[0].UnavailableSlots, Assert.Single(repository.LoadAll(clone.Id).Rooms).UnavailableSlots);
    }

    [Fact]
    public void ExistingDatabaseMigrationKeepsRoomsAvailable()
    {
        var repository = new SqliteRepository(_db);
        repository.EnsureCreated();
        repository.SaveAll(Data(new Room { Id = "R1", Name = "기존 강의실" }));
        using (var connection = new SqliteConnection($"Data Source={_db}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM SchemaMigrations WHERE Version=19; ALTER TABLE Rooms DROP COLUMN UnavailableSlotsJson";
            command.ExecuteNonQuery();
        }

        repository.EnsureCreated();

        Assert.Empty(Assert.Single(repository.LoadAll().Rooms).UnavailableSlots);
    }

    [Fact]
    public void OlderProjectBackupRestoresRoomsWithoutAvailabilityColumn()
    {
        var backupPath = _db + ".bak";
        var destinationPath = _db + ".restored";
        var source = new SqliteRepository(_db);
        source.EnsureCreated();
        source.SaveAll(Data(new Room { Id = "R1", Name = "기존 강의실" }));
        source.ExportProjectTo(backupPath, ProjectScope.LegacyProjectId);
        using (var connection = new SqliteConnection($"Data Source={backupPath}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM SchemaMigrations WHERE Version=19; ALTER TABLE Rooms DROP COLUMN UnavailableSlotsJson";
            command.ExecuteNonQuery();
        }

        var destination = new SqliteRepository(destinationPath);
        destination.EnsureCreated();
        var restored = destination.RestoreProjectFrom(backupPath);

        Assert.Empty(Assert.Single(destination.LoadAll(restored.Id).Rooms).UnavailableSlots);
    }

    [Fact]
    public void SolverRejectsBlockedRoomSlotAndAllowsOtherSlot()
    {
        var course = Course();
        var room = new Room { Id = "R1", Name = "강의실", UnavailableSlots = new() { new(0, 1) } };
        var blocked = ModelBuilder.Build(new[] { course }, new[] { new Professor { Id = "P1", Name = "교수" } }, new[] { room });
        blocked.Model.Add(blocked.X[(course.Id, 0, 1, room.Id)] == 1);
        using var solver = new CpSolver();
        Assert.Equal(CpSolverStatus.Infeasible, solver.Solve(blocked.Model));

        var available = ModelBuilder.Build(new[] { course }, new[] { new Professor { Id = "P1", Name = "교수" } }, new[] { room });
        available.Model.Add(available.X[(course.Id, 0, 2, room.Id)] == 1);
        Assert.Contains(solver.Solve(available.Model), new[] { CpSolverStatus.Optimal, CpSolverStatus.Feasible });
    }

    [Fact]
    public void FixedRoomConflictIsReportedBeforeGenerationAndInValidation()
    {
        var room = new Room { Id = "R1", Name = "강의실", UnavailableSlots = new() { new(0, 1) } };
        var course = Course();
        course.IsFixed = true;
        course.FixedRooms = new() { room.Id };
        course.FixedSlots = new() { new(0, 1) };
        var professors = new[] { new Professor { Id = "P1", Name = "교수" } };

        Assert.Contains(TimetableDiagnostics.GetInputErrors(new[] { course }, professors, new[] { room }),
            issue => issue.Id == "IE-045");
        Assert.Contains(TimetableDiagnostics.GetGenerationErrors(new[] { course }, professors, new[] { room }),
            issue => issue.Id == "GE-036");
        Assert.Contains(ConflictDetector.Detect(new[] { new SolutionAssignment(course.Id, 0, 1, room.Id) },
            new[] { course }, professors, rooms: new[] { room }),
            issue => issue.Type == ConflictType.RoomUnavailable && issue.Severity == ConflictSeverity.Error);

        var repository = new SqliteRepository(_db);
        repository.EnsureCreated();
        repository.SaveAll(Data(room, course));
        var workspace = new WorkspaceService(repository);
        Assert.Contains(TimetableValidator.Validate(workspace, new[] { new SolutionAssignment(course.Id, 0, 1, room.Id) }),
            issue => issue.Code == nameof(ConflictType.RoomUnavailable) && issue.IsError);
    }

    private static Course Course() => new()
    {
        Id = "C1", Name = "과목", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1",
        BlockStructure = new() { 1 },
    };

    private static AppData Data(Room room, Course? course = null) => new(
        course is null ? new() : new() { course },
        new() { new Professor { Id = "P1", Name = "교수" } },
        new() { room }, new(), new());

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_db)) File.Delete(_db);
        if (File.Exists(_db + ".bak")) File.Delete(_db + ".bak");
        if (File.Exists(_db + ".restored")) File.Delete(_db + ".restored");
    }
}
