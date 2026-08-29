using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Scoring;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class SchedulerInputBuilderTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"scheduler-input_{Guid.NewGuid():N}.db");

    [Fact]
    public void ProfessorTimePreferences_RoundTripAllFourStates()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        repository.SaveAll(new AppData(
            new List<Course>(),
            new List<Professor> { new() { Id = "P1", Name = "Professor" } },
            new List<Room>(),
            new List<CrossGroup>(),
            new List<RetakeScenario>()));
        var states = new[]
        {
            ProjectInputState.Available,
            ProjectInputState.Preferred,
            ProjectInputState.Discouraged,
            ProjectInputState.Unavailable,
        };

        repository.SaveProfessorTimePreferences(ProjectScope.LegacyProjectId, "P1", states.Select((state, index) =>
            new ProfessorTimePreferenceRecord(ProjectScope.LegacyProjectId, "P1", 0, index + 1, state)));

        Assert.Equal(states, repository.LoadProfessorTimePreferences(ProjectScope.LegacyProjectId, "P1").Select(row => row.State));
    }

    [Fact]
    public void Build_UsesOnlySelectedProjectDataAndPreservesTimeMatrices()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        var workspace = new WorkspaceService(repository);
        workspace.AddProfessor(new Professor { Id = "P1", Name = "Professor" });
        workspace.AddRoom(new Room { Id = "R1", Name = "Room", Capacity = 30 });
        workspace.AddCourse(new Course { Id = "C1", Name = "Course", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1" });
        workspace.SaveProfessorTimePreferences("P1", new[]
        {
            new ProfessorTimePreferenceRecord(workspace.ActiveProjectId, "P1", 0, 1, ProjectInputState.Preferred),
            new ProfessorTimePreferenceRecord(workspace.ActiveProjectId, "P1", 0, 2, ProjectInputState.Discouraged),
            new ProfessorTimePreferenceRecord(workspace.ActiveProjectId, "P1", 0, 3, ProjectInputState.Unavailable),
        });
        workspace.SaveRoomAvailability("R1", new[]
        {
            new RoomAvailabilityRecord(workspace.ActiveProjectId, "R1", 1, 4, false, "maintenance"),
        });

        var projectA = workspace.ActiveProjectId;
        var projectB = workspace.CreateEmptyProject("Project B");
        workspace.AddProfessor(new Professor { Id = "P2", Name = "Other" });
        workspace.AddRoom(new Room { Id = "R2", Name = "Other room" });
        workspace.AddCourse(new Course { Id = "C2", Name = "Other course", Grade = 2, HoursPerWeek = 1, ProfessorId = "P2" });
        workspace.SelectProject(projectA);

        var input = new SchedulerInputBuilder().Build(workspace);

        Assert.Equal(projectA, input.ProjectId);
        Assert.Equal("C1", Assert.Single(input.Courses).Id);
        Assert.Equal("P1", Assert.Single(input.Professors).Id);
        Assert.Equal("R1", Assert.Single(input.Rooms).Id);
        Assert.Equal(ProjectInputState.Preferred, input.ProfessorTimePreferences.Single(row => row.Period == 1).State);
        Assert.Equal(ProjectInputState.Discouraged, input.ProfessorTimePreferences.Single(row => row.Period == 2).State);
        Assert.Equal(ProjectInputState.Unavailable, input.ProfessorTimePreferences.Single(row => row.Period == 3).State);
        Assert.False(Assert.Single(input.RoomAvailability).IsAvailable);
        Assert.NotEqual(projectB.Id, input.ProjectId);
    }

    [Fact]
    public void Scoring_PrefersPreferredAndPenalizesDiscouragedProfessorSlots()
    {
        var course = new Course { Id = "C1", Name = "Course", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1" };
        var professor = new Professor { Id = "P1", Name = "Professor" };
        var preferences = new[]
        {
            new SolverProfessorTimePreference("P1", 0, 2, ProjectInputState.Preferred),
            new SolverProfessorTimePreference("P1", 0, 3, ProjectInputState.Discouraged),
        };

        var preferred = SolutionScoring.Score(new[] { new SolutionAssignment("C1", 0, 2, "R1") }, new[] { course }, new[] { professor }, preferences);
        var discouraged = SolutionScoring.Score(new[] { new SolutionAssignment("C1", 0, 3, "R1") }, new[] { course }, new[] { professor }, preferences);

        Assert.True(preferred.Total > discouraged.Total);
    }

    [Fact]
    public void SolverInput_ProhibitsUnavailableProfessorAndRoomSlots()
    {
        var course = new Course { Id = "C1", Name = "Course", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1" };
        var input = new SchedulerInput(
            "project-a",
            new[] { course },
            new[] { new Professor { Id = "P1", Name = "Professor" } },
            new[] { new Room { Id = "R1", Name = "Room" } },
            Array.Empty<CrossGroup>(),
            Array.Empty<RetakeScenario>(),
            new SchedulePolicy { LunchMode = LunchPolicyMode.None },
            new[] { new SolverProfessorTimePreference("P1", 0, 2, ProjectInputState.Unavailable) },
            new[] { new SolverRoomAvailability("R1", 0, 1, false) });

        var result = DiverseSolver.Solve(input, new DiverseSolverOptions { TotalSolutions = 1, TimeLimitSec = 5 });

        var assignment = Assert.Single(Assert.Single(result.Solutions).Assignment);
        Assert.NotEqual((0, 1), (assignment.Day, assignment.Period));
        Assert.NotEqual((0, 2), (assignment.Day, assignment.Period));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }
}
