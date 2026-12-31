using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Scoring;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Data.Tests;

public sealed class GeneratedCandidateValidationTests
{
    [Fact]
    public void MultiRoomClassCountsOncePerProfessorAndPeriod()
    {
        var course = new Course
        {
            Id = "A", Name = "A", ProfessorId = "P1", CoteachProfs = new List<string> { "P2", "P3", "P4", "P5", "P6" },
            IsFixed = true, HoursPerWeek = 3,
            FixedSlots = new List<TimeSlot> { new(0, 1), new(1, 2), new(2, 3) },
            FixedRooms = Enumerable.Range(1, 6).Select(index => $"R{index}").ToList(),
        };
        var assignments = course.FixedSlots.SelectMany(slot => course.FixedRooms.Select((room, index) =>
            new SolutionAssignment(course.Id, slot.Day, slot.Period, room, $"legacy-{slot.Day}-{index}"))).ToList();

        var conflicts = ConflictDetector.Detect(assignments, new[] { course });
        var workspace = WorkspaceService.CreateSession(new AppData(
            new List<Course> { course },
            Enumerable.Range(1, 6).Select(index => new Professor { Id = $"P{index}", Name = $"P{index}" }).ToList(),
            course.FixedRooms.Select(room => new Room { Id = room, Name = room }).ToList(),
            new List<CrossGroup>(), new List<RetakeScenario>()));

        Assert.DoesNotContain(conflicts, conflict => conflict.Type == ConflictType.ProfessorConflict);
        Assert.DoesNotContain(TimetableValidator.Validate(workspace, assignments), issue => issue.IsError);
    }

    [Fact]
    public void MultiRoomClassStillConflictsWithAnotherClassForSameProfessor()
    {
        var courses = new[]
        {
            new Course { Id = "A", Name = "A", ProfessorId = "P1", FixedRooms = new List<string> { "R1", "R2" } },
            new Course { Id = "B", Name = "B", ProfessorId = "P1" },
        };
        var assignments = new[]
        {
            new SolutionAssignment("A", 0, 1, "R1", "a1"),
            new SolutionAssignment("A", 0, 1, "R2", "a2"),
            new SolutionAssignment("B", 0, 1, "R3", "b"),
        };

        var conflicts = ConflictDetector.Detect(assignments, courses);

        Assert.Single(conflicts.Where(conflict => conflict.Type == ConflictType.ProfessorConflict));
    }

    [Fact]
    public void SeparateSectionsWithSameCourseCodeStillConflict()
    {
        var courses = new[]
        {
            new Course { Id = "A", Name = "A", Section = 1, ProfessorId = "P1", FixedRooms = new List<string> { "R1" } },
            new Course { Id = "A", Name = "A", Section = 2, ProfessorId = "P1", FixedRooms = new List<string> { "R2" } },
        };
        var assignments = new[]
        {
            new SolutionAssignment("A", 0, 1, "R1", "section-1"),
            new SolutionAssignment("A", 0, 1, "R2", "section-2"),
        };

        var conflicts = ConflictDetector.Detect(assignments, courses);

        Assert.Single(conflicts.Where(conflict => conflict.Type == ConflictType.ProfessorConflict));
    }

    [Fact]
    public async Task InvalidCandidateIsLoggedAndExcludedFromSuccessfulResults()
    {
        var invalid = Candidate(new SolutionAssignment("C1", 0, 1, "R1"),
            new SolutionAssignment("C2", 0, 1, "R1"));
        var valid = Candidate(new SolutionAssignment("C1", 0, 1, "R1"),
            new SolutionAssignment("C2", 1, 1, "R2"));
        var input = new DataInputViewModel(Workspace(), new CandidateSolverService(invalid, valid));

        await input.SolveCommand.ExecuteAsync(null);

        Assert.True(input.IsSolveComplete);
        Assert.Same(valid, Assert.Single(input.RankedResults));
        Assert.Contains(input.CandidateValidationLogMessages, message =>
            message.Contains("후보 1") && message.Contains("RoomConflict")
            && message.Contains("과목 1") && message.Contains("월 1교시"));
    }

    [Fact]
    public async Task AllInvalidCandidatesDoNotCompleteGeneration()
    {
        var invalid = Candidate(new SolutionAssignment("C1", 0, 1, "R1"),
            new SolutionAssignment("C2", 0, 1, "R1"));
        var input = new DataInputViewModel(Workspace(), new CandidateSolverService(invalid));
        var completed = false;
        input.SolveCompleted += (_, _) => completed = true;

        await input.SolveCommand.ExecuteAsync(null);

        Assert.False(input.IsSolveComplete);
        Assert.False(completed);
        Assert.Empty(input.RankedResults);
        Assert.Contains("검증 오류", input.StatusMessage);
        Assert.NotEmpty(input.CandidateValidationLogMessages);
    }

    private static RankedSolution Candidate(params SolutionAssignment[] assignments) =>
        new(assignments, new SolutionScore(0, 0, 0, 0, 0));

    private static WorkspaceService Workspace() => WorkspaceService.CreateSession(new AppData(
        new List<Course>
        {
            new() { Id = "C1", Name = "과목 1", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1", BlockStructure = new List<int> { 1 } },
            new() { Id = "C2", Name = "과목 2", Grade = 1, HoursPerWeek = 1, ProfessorId = "P2", BlockStructure = new List<int> { 1 } },
        },
        new List<Professor>
        {
            new() { Id = "P1", Name = "교수 1" },
            new() { Id = "P2", Name = "교수 2" },
        },
        new List<Room>
        {
            new() { Id = "R1", Name = "강의실 1" },
            new() { Id = "R2", Name = "강의실 2" },
        },
        new List<CrossGroup>(), new List<RetakeScenario>()));

    private sealed class CandidateSolverService(params RankedSolution[] candidates) : SolverService
    {
        public override Task<DiverseSolverResult> SolveAsync(
            WorkspaceService workspace, DiverseSolverOptions options,
            IProgress<SolverProgress>? progress = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DiverseSolverResult("FEASIBLE",
                candidates.Select(candidate => new SolverSolution(candidate.Assignment,
                    candidate.LunchPeriodsByDay ?? new Dictionary<int, int>())).ToList(),
                null, null, null, candidates.Length));

        public override IReadOnlyList<RankedSolution> Rank(
            WorkspaceService workspace, DiverseSolverResult result, int topM = 10) => candidates;
    }
}
