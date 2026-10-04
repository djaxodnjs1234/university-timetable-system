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
    public void ProfessorTimePreferences_StoreOnlyAvailableAndUnavailable()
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
            ProjectInputState.Unavailable,
        };

        repository.SaveProfessorTimePreferences(ProjectScope.LegacyProjectId, "P1", states.Select((state, index) =>
            new ProfessorTimePreferenceRecord(ProjectScope.LegacyProjectId, "P1", 0, index + 1, state)));

        Assert.Equal(states, repository.LoadProfessorTimePreferences(ProjectScope.LegacyProjectId, "P1").Select(row => row.State));
        Assert.Throws<ArgumentException>(() => repository.SaveProfessorTimePreferences(ProjectScope.LegacyProjectId, "P1", new[]
        {
            new ProfessorTimePreferenceRecord(ProjectScope.LegacyProjectId, "P1", 0, 3, "PREFERRED"),
        }));
    }

    [Fact]
    public void Build_UsesOnlySelectedProjectDataAndPreservesProfessorTimeMatrix()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        var workspace = new WorkspaceService(repository);
        workspace.AddProfessor(new Professor { Id = "P1", Name = "Professor" });
        workspace.AddRoom(new Room { Id = "R1", Name = "Room", Capacity = 30 });
        workspace.AddCourse(new Course { Id = "C1", Name = "Course", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1" });
        workspace.SaveProfessorTimePreferences("P1", new[]
        {
            new ProfessorTimePreferenceRecord(workspace.ActiveProjectId, "P1", 0, 1, ProjectInputState.Available),
            new ProfessorTimePreferenceRecord(workspace.ActiveProjectId, "P1", 0, 3, ProjectInputState.Unavailable),
        });
        Assert.Contains(new TimeSlot(0, 3), workspace.SchedulingSnapshot().Professors.Single().UnavailableSlots);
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
        Assert.Equal(ProjectInputState.Available, input.ProfessorTimePreferences.Single(row => row.Period == 1).State);
        Assert.Equal(ProjectInputState.Unavailable, input.ProfessorTimePreferences.Single(row => row.Period == 3).State);
        Assert.NotEqual(projectB.Id, input.ProjectId);
    }

    [Fact]
    public void Scoring_PenalizesOnlySpecialSlots()
    {
        var course = new Course { Id = "C1", Name = "Course", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1" };
        var professor = new Professor { Id = "P1", Name = "Professor" };
        var special = SolutionScoring.Score(new[] { new SolutionAssignment("C1", 0, 2, "R1") }, new[] { course }, new[] { professor });
        var ordinary = SolutionScoring.Score(new[] { new SolutionAssignment("C1", 1, 2, "R1") }, new[] { course }, new[] { professor });

        Assert.True(ordinary.Sc01 > special.Sc01);
    }

    [Fact]
    public void SolverInput_ProhibitsUnavailableProfessorSlots()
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
            new[] { new SolverProfessorTimePreference("P1", 0, 2, ProjectInputState.Unavailable) });

        var result = DiverseSolver.Solve(input, new DiverseSolverOptions { TotalSolutions = 1, TimeLimitSec = 5 });

        var assignment = Assert.Single(Assert.Single(result.Solutions).Assignment);
        Assert.NotEqual((0, 2), (assignment.Day, assignment.Period));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }
}
