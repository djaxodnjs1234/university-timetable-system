using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class ManualCrossManagerTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"manual-cross_{Guid.NewGuid():N}.db");

    [Fact]
    public void TryAddCross_PersistsProjectCrossAndSchedulerInputCarriesIt()
    {
        var workspace = CreateWorkspace(
            Section("A", 1, "자료구조"),
            Section("A", 2, "자료구조"),
            Section("B", 1, "운영체제"),
            Section("B", 2, "운영체제"));
        var manager = new ManualCrossManager(workspace);

        Assert.Equal(new[] { "A", "B" }, manager.GetFirstCourseOptions(2).Select(option => option.BaseId));
        Assert.Equal(new[] { "B" }, manager.GetSecondCourseOptions(2, "A").Select(option => option.BaseId));

        var result = manager.TryAddCross("A", "B");

        Assert.True(result.Success, result.Message);
        Assert.Equal("X001", result.CrossGroup!.Id);
        Assert.Equal(new[] { "A", "B" }, result.CrossGroup.BaseIds);
        Assert.Contains("자료구조", Assert.Single(manager.GetRegisteredCrossGroups()).Display);

        var reloaded = new WorkspaceService(new SqliteRepository(_dbPath));
        var persisted = Assert.Single(reloaded.CrossGroups);
        Assert.Equal("X001", persisted.Id);
        Assert.Equal(new[] { "A", "B" }, persisted.BaseIds);

        var schedulerInput = new SchedulerInputBuilder().Build(reloaded);
        Assert.Equal(new[] { "A", "B" }, Assert.Single(schedulerInput.CrossGroups).BaseIds);
    }

    [Fact]
    public void GetSecondCourseOptions_FiltersByRegistrationRules()
    {
        var workspace = CreateWorkspace(
            Section("A", 1, "기준"),
            Section("A", 2, "기준"),
            Section("B", 1, "정상"),
            Section("B", 2, "정상"),
            Section("C", 1, "단일분반"),
            Section("D", 1, "다른학년", grade: 3),
            Section("D", 2, "다른학년", grade: 3),
            Section("E", 1, "세분반"),
            Section("E", 2, "세분반"),
            Section("E", 3, "세분반"),
            Section("F", 1, "다른시수", hours: 3, blocks: new[] { 3 }),
            Section("F", 2, "다른시수", hours: 3, blocks: new[] { 3 }),
            Section("G", 1, "다른블록", blocks: new[] { 1, 1 }),
            Section("G", 2, "다른블록", blocks: new[] { 1, 1 }),
            Section("H", 1, "이미사용"),
            Section("H", 2, "이미사용"));
        workspace.AddCrossGroup(new CrossGroup { Id = "X900", BaseIds = new List<string> { "H", "Z" } });
        var manager = new ManualCrossManager(workspace);

        var secondOptions = manager.GetSecondCourseOptions(2, "A").Select(option => option.BaseId).ToList();
        var gradeOptions = manager.GetCourseOptions(2).Select(option => option.BaseId).ToList();

        Assert.Equal(new[] { "B" }, secondOptions);
        Assert.Equal(new[] { "A", "B", "E", "F", "G" }, gradeOptions);
        Assert.False(manager.ValidatePair("A", "C").CanAdd);
        Assert.DoesNotContain(manager.GetFirstCourseOptions(2), option => option.BaseId == "H");
    }

    [Fact]
    public void TryAddCross_RejectsMismatchedFixedTimesAsIe034()
    {
        var workspace = CreateWorkspace(
            Section("A", 1, "고정A", hours: 1, blocks: new[] { 1 }, fixedSlots: new[] { new TimeSlot(0, 1) }),
            Section("A", 2, "고정A", hours: 1, blocks: new[] { 1 }, fixedSlots: new[] { new TimeSlot(1, 1) }),
            Section("B", 1, "고정B", hours: 1, blocks: new[] { 1 }, fixedSlots: new[] { new TimeSlot(0, 1) }),
            Section("B", 2, "고정B", hours: 1, blocks: new[] { 1 }, fixedSlots: new[] { new TimeSlot(1, 1) }));
        var manager = new ManualCrossManager(workspace);

        var result = manager.TryAddCross("A", "B");

        Assert.False(result.Success);
        Assert.Equal("IE-034", result.DiagnosticId);
        Assert.Empty(workspace.CrossGroups);
        Assert.DoesNotContain(manager.GetSecondCourseOptions(2, "A"), option => option.BaseId == "B");
    }

    [Fact]
    public void TryAddCross_RejectsSharedFixedRoomsAsIe039()
    {
        var workspace = CreateWorkspace(
            Section("A", 1, "강의실A", fixedRooms: new[] { "R1" }),
            Section("A", 2, "강의실A", fixedRooms: new[] { "R2" }),
            Section("B", 1, "강의실B", fixedRooms: new[] { "R2" }),
            Section("B", 2, "강의실B", fixedRooms: new[] { "R1" }));
        var manager = new ManualCrossManager(workspace);

        var result = manager.TryAddCross("A", "B");

        Assert.False(result.Success);
        Assert.Equal("IE-039", result.DiagnosticId);
        Assert.Empty(workspace.CrossGroups);
        Assert.DoesNotContain(manager.GetSecondCourseOptions(2, "A"), option => option.BaseId == "B");
    }

    [Fact]
    public void TryAddCross_RejectsSharedFixedRoomAcrossNonCorrespondingSections()
    {
        var workspace = CreateWorkspace(
            Section("A", 1, "강의실A", fixedRooms: new[] { "R1" }),
            Section("A", 2, "강의실A", fixedRooms: new[] { "R2" }),
            Section("B", 1, "강의실B", fixedRooms: new[] { "R1" }),
            Section("B", 2, "강의실B", fixedRooms: new[] { "R3" }));
        var manager = new ManualCrossManager(workspace);

        var result = manager.TryAddCross("A", "B");

        Assert.False(result.Success);
        Assert.Equal("IE-039", result.DiagnosticId);
        Assert.Empty(workspace.CrossGroups);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TryAddCross_RejectsSharedProfessorAcrossNonCorrespondingSections(bool coteaching)
    {
        var first = Section("A", 1, "교수A");
        var second = Section("B", 1, "교수B");
        if (coteaching)
            second.CoteachProfs.Add(first.ProfessorId);
        else
            second.ProfessorId = first.ProfessorId;

        var workspace = CreateWorkspace(
            first,
            Section("A", 2, "교수A"),
            second,
            Section("B", 2, "교수B"));
        var manager = new ManualCrossManager(workspace);

        var result = manager.TryAddCross("A", "B");

        Assert.False(result.Success);
        Assert.Contains("같은 교수", result.Message);
        Assert.Empty(workspace.CrossGroups);
        Assert.DoesNotContain(manager.GetSecondCourseOptions(2, "A"), option => option.BaseId == "B");
    }

    [Fact]
    public void AutomaticScheduling_ManualCrossSyncsCorrespondingSections()
    {
        var courses = new[]
        {
            Section("A", 1, "자료구조", hours: 1, blocks: new[] { 1 }),
            Section("A", 2, "자료구조", hours: 1, blocks: new[] { 1 }),
            Section("B", 1, "운영체제", hours: 1, blocks: new[] { 1 }),
            Section("B", 2, "운영체제", hours: 1, blocks: new[] { 1 }),
        };
        var professors = courses
            .Select(course => new Professor { Id = course.ProfessorId, Name = course.ProfessorId })
            .ToList();
        var input = new SchedulerInput(
            "project-a",
            courses,
            professors,
            new[]
            {
                new Room { Id = "R1", Name = "Room 1", Capacity = 30 },
                new Room { Id = "R2", Name = "Room 2", Capacity = 30 },
            },
            new[] { new CrossGroup { Id = "X001", BaseIds = new List<string> { "A", "B" } } },
            Array.Empty<RetakeScenario>(),
            new SchedulePolicy { LunchMode = LunchPolicyMode.None },
            Array.Empty<SolverProfessorTimePreference>());

        var result = DiverseSolver.Solve(input, new DiverseSolverOptions { TotalSolutions = 1, TimeLimitSec = 5 });

        var assignment = Assert.Single(result.Solutions).Assignment.ToDictionary(row => row.CourseId);
        Assert.Equal((assignment["A-1"].Day, assignment["A-1"].Period), (assignment["B-2"].Day, assignment["B-2"].Period));
        Assert.Equal((assignment["A-2"].Day, assignment["A-2"].Period), (assignment["B-1"].Day, assignment["B-1"].Period));
    }

    private WorkspaceService CreateWorkspace(params Course[] courses)
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        repository.SaveAll(new AppData(
            courses.ToList(),
            courses
                .Select(course => course.ProfessorId)
                .Distinct(StringComparer.Ordinal)
                .Select(id => new Professor { Id = id, Name = id })
                .ToList(),
            new List<Room>
            {
                new() { Id = "R1", Name = "Room 1", Capacity = 30 },
                new() { Id = "R2", Name = "Room 2", Capacity = 30 },
                new() { Id = "R3", Name = "Room 3", Capacity = 30 },
            },
            new List<CrossGroup>(),
            new List<RetakeScenario>()));
        return new WorkspaceService(repository);
    }

    private static Course Section(
        string baseId,
        int section,
        string name,
        int grade = 2,
        int hours = 2,
        IReadOnlyList<int>? blocks = null,
        IReadOnlyList<TimeSlot>? fixedSlots = null,
        IReadOnlyList<string>? fixedRooms = null) =>
        new()
        {
            Id = $"{baseId}-{section}",
            Name = name,
            Grade = grade,
            Section = section,
            HoursPerWeek = hours,
            BlockStructure = blocks?.ToList() ?? new List<int> { 2 },
            ProfessorId = $"P-{baseId}-{section}",
            FixedSlots = fixedSlots?.ToList() ?? new List<TimeSlot>(),
            IsFixed = fixedSlots is { Count: > 0 },
            FixedRooms = fixedRooms?.ToList() ?? new List<string>(),
        };

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
