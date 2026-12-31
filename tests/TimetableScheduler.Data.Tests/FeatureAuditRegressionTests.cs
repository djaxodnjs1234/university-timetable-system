using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Grid;
using TimetableScheduler.ViewModel.Pages;
using TimetableScheduler.ViewModel.Services;

namespace TimetableScheduler.Data.Tests;

/// <summary>Regressions found by the 2026-12 feature audit (plan 225).</summary>
public sealed class FeatureAuditRegressionTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"audit-225-{Guid.NewGuid():N}.db");

    private static Course Course(string id, int hours, string prof, params int[] blocks) => new()
    {
        Id = id, Name = "과목" + id, Grade = 1, HoursPerWeek = hours, ProfessorId = prof, CourseType = "전선",
        BlockStructure = blocks.Length == 0 ? new List<int> { hours } : blocks.ToList(),
    };

    private static List<Professor> Professors(int count) =>
        Enumerable.Range(1, count).Select(i => new Professor { Id = "P" + i, Name = "교수" + i }).ToList();

    private static List<Room> Rooms() => new() { new Room { Id = "R1", Name = "강의실1", Capacity = 60 } };

    // ---- Generation diagnostics: causes that used to surface as GE-025 "해를 찾지 못했습니다" ----

    [Fact]
    public void CoTeacherWithoutThreeFreeConsecutivePeriods_ReportsGe036()
    {
        var course = Course("1", 3, "P1", 3);
        course.CoteachProfs.Add("P2");
        var professors = Professors(2);
        for (var day = 0; day < Constants.Days; day++)
            foreach (var period in new[] { 3, 6, 9 })
                professors[1].UnavailableSlots.Add(new TimeSlot(day, period));

        var diagnostics = TimetableDiagnostics.GetGenerationErrors(new[] { course }, professors, Rooms());

        var diagnostic = Assert.Single(diagnostics, d => d.Id == "GE-036");
        Assert.Contains("교수2", diagnostic.Message);
    }

    [Fact]
    public void TwoBlocksButCommonAvailabilityOnOneDay_ReportsGe036()
    {
        var course = Course("1", 3, "P1", 1, 2);
        var professors = Professors(1);
        for (var day = 1; day < Constants.Days; day++)
            professors[0].UnavailableSlots.AddRange(Enumerable.Range(1, 13).Select(p => new TimeSlot(day, p)));

        var diagnostics = TimetableDiagnostics.GetGenerationErrors(new[] { course }, professors, Rooms());

        Assert.Contains(diagnostics, d => d.Id == "GE-036" && d.Message.Contains("서로 다른 요일"));
    }

    [Fact]
    public void TwoHourBlockOnlyAcrossFlexibleLunch_ReportsGe036()
    {
        var course = Course("1", 2, "P1", 2);
        var professors = Professors(1);
        for (var day = 0; day < Constants.Days; day++)
            professors[0].UnavailableSlots.AddRange(Enumerable.Range(1, 13).Where(p => p is not (4 or 5)).Select(p => new TimeSlot(day, p)));
        var policy = new SchedulePolicy { LunchMode = LunchPolicyMode.BanOneOfPeriods4And5 };

        var diagnostics = TimetableDiagnostics.GetGenerationErrors(new[] { course }, professors, Rooms(), schedulePolicy: policy);

        Assert.Contains(diagnostics, d => d.Id == "GE-036");
    }

    [Fact]
    public void EnrollmentLargerThanEveryUsableRoom_ReportsGe037()
    {
        var course = Course("1", 3, "P1", 1, 2);
        course.ExpectedEnrollment = 200;

        var diagnostics = TimetableDiagnostics.GetGenerationErrors(new[] { course }, Professors(1), Rooms());

        var diagnostic = Assert.Single(diagnostics, d => d.Id == "GE-037");
        Assert.Contains("200명", diagnostic.Message);
        Assert.Contains("60명", diagnostic.Message);
    }

    [Fact]
    public void ProfessorLoadIncludingCoTeachingAboveFreePeriods_ReportsGe038()
    {
        var professors = Professors(3);
        var courses = new List<Course> { Course("1", 3, "P1", 3), Course("2", 3, "P2", 3), Course("3", 3, "P3", 3) };
        courses[1].CoteachProfs.Add("P1");
        courses[2].CoteachProfs.Add("P1");
        for (var day = 1; day < Constants.Days; day++)
            professors[0].UnavailableSlots.AddRange(Enumerable.Range(1, 13).Select(p => new TimeSlot(day, p)));

        var diagnostics = TimetableDiagnostics.GetGenerationErrors(courses, professors, Rooms());

        var diagnostic = Assert.Single(diagnostics, d => d.Id == "GE-038");
        Assert.Contains("교수1", diagnostic.Message);
        Assert.Contains("9시간", diagnostic.Message);
    }

    [Fact]
    public void CrossPairTaughtBySameProfessor_ReportsGe039()
    {
        var courses = new List<Course> { Course("1", 2, "P1", 2), Course("2", 2, "P2", 2) };
        courses[1].CoteachProfs.Add("P1");
        var crosses = new List<CrossGroup> { new() { Id = "X1", BaseIds = new List<string> { "1", "2" } } };

        var diagnostics = TimetableDiagnostics.GetGenerationErrors(courses, Professors(2), Rooms(), crosses);

        var diagnostic = Assert.Single(diagnostics, d => d.Id == "GE-039");
        Assert.Contains("교수1", diagnostic.Message);
    }

    [Fact]
    public void CrossPairWithDifferentProfessors_HasNoGe039()
    {
        var courses = new List<Course> { Course("1", 2, "P1", 2), Course("2", 2, "P2", 2) };
        var crosses = new List<CrossGroup> { new() { Id = "X1", BaseIds = new List<string> { "1", "2" } } };

        var diagnostics = TimetableDiagnostics.GetGenerationErrors(courses, Professors(2), Rooms(), crosses);

        Assert.DoesNotContain(diagnostics, d => d.Id == "GE-039");
    }

    [Fact]
    public void NewChecks_StayQuietForAnOrdinaryFeasibleProject()
    {
        var professors = Professors(2);
        professors[0].UnavailableSlots.Add(new TimeSlot(0, 1));
        var courses = new List<Course> { Course("1", 3, "P1", 1, 2), Course("2", 3, "P2", 3) };
        courses[1].CoteachProfs.Add("P1");
        courses[0].ExpectedEnrollment = 40;

        var diagnostics = TimetableDiagnostics.GetGenerationErrors(courses, professors, Rooms());

        Assert.DoesNotContain(diagnostics, d => d.Id is "GE-036" or "GE-037" or "GE-038");
    }

    [Fact]
    public void ExplainerNamesTheCrossPairWhenFixedPartnerMeetsUnavailableProfessor()
    {
        var professors = Professors(3);
        var a = Course("1", 3, "P1", 3);
        a.IsFixed = true;
        a.FixedSlots = Enumerable.Range(1, 3).Select(p => new TimeSlot(3, p)).ToList();
        var b = Course("2", 3, "P2", 3);
        professors[1].UnavailableSlots.Add(new TimeSlot(3, 2));
        var filler = Course("3", 2, "P3", 2);
        var input = new SchedulerInput("p", new List<Course> { a, b, filler }, professors, Rooms(),
            new List<CrossGroup> { new() { Id = "X1", BaseIds = new List<string> { "1", "2" } } },
            new List<RetakeScenario>(), SchedulePolicy.Default, Array.Empty<SolverProfessorTimePreference>());

        var core = InfeasibilityExplainer.FindCore(input, considerRetakeStudents: false, TimeSpan.FromSeconds(20));

        Assert.NotNull(core);
        Assert.Equal(new[] { "1", "2" }, core!.Courses.Select(c => c.Id).OrderBy(id => id));
        var message = InfeasibilityExplainer.Describe(core, input);
        Assert.StartsWith("GE-035:", message);
        Assert.Contains("Cross", message);
        Assert.DoesNotContain("과목3", message);
    }

    // ---- Manual edit: a block must never land on another block of the same course ----

    private ManualEditViewModel LoadEditorWithSelfOverlapSetup()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        var data = new AppData(
            new List<Course> { Course("C1", 3, "P1", 1, 2), Course("C2", 1, "P2", 1) },
            Professors(2),
            new List<Room> { new() { Id = "R1", Name = "강의실1", Capacity = 60 }, new() { Id = "R2", Name = "강의실2", Capacity = 60 } },
            new List<CrossGroup>(), new List<RetakeScenario>());
        repo.SaveAll(data);
        // C1: 1h on Mon 1 and 2h on Tue 3-4. C2 shares Tue 3 in another room (an existing grade conflict).
        repo.UpsertSavedTimetable(new SavedTimetableRecord("t", "t", DateTime.UtcNow, new[]
        {
            new TimetableAssignmentRow("C1", 0, 1, "R1", "A1"),
            new TimetableAssignmentRow("C1", 1, 3, "R1", "A2"),
            new TimetableAssignmentRow("C1", 1, 4, "R1", "A2"),
            new TimetableAssignmentRow("C2", 1, 3, "R2", "A3"),
        }, SnapshotJson: System.Text.Json.JsonSerializer.Serialize(data)));
        var workspace = new WorkspaceService(repo);
        var manual = new ManualEditViewModel(workspace, new NullConflictDialogService());
        manual.LoadFromSavedTimetable(Assert.Single(workspace.SavedTimetables));
        return manual;
    }

    private static UnifiedCell CellOf(ManualEditViewModel manual, string courseId, int day, int period) =>
        manual.Grid.Cells.Single(c => c.Assignment.CourseId == courseId && c.Day == day && c.Period == period);

    private static int C1RowsAt(ManualEditViewModel manual, int day, int period) =>
        manual.Grid.Cells.Count(c => c.Assignment.CourseId == "C1" && c.Day == day
            && c.Period <= period && period < c.Period + Math.Max(1, c.Assignment.RowSpan));

    [Fact]
    public void SwapCannotStackABlockOnItsOwnCourse()
    {
        var manual = LoadEditorWithSelfOverlapSetup();
        var source = CellOf(manual, "C1", 0, 1);
        var target = CellOf(manual, "C2", 1, 3);

        manual.HandleSwapDrop(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment,
            target.Day, target.Period, target.Grade, target.SubColumnIdx, target.Assignment);

        Assert.Equal(1, C1RowsAt(manual, 1, 3));
        Assert.Equal(1, C1RowsAt(manual, 0, 1));
    }

    [Fact]
    public void CrossCannotStackABlockOnItsOwnCourse()
    {
        var manual = LoadEditorWithSelfOverlapSetup();
        var source = CellOf(manual, "C1", 0, 1);
        var target = CellOf(manual, "C2", 1, 3);

        manual.HandleCrossDrop(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment,
            target.Day, target.Period, target.Grade, target.SubColumnIdx, target.Assignment);

        Assert.Equal(1, C1RowsAt(manual, 1, 3));
        Assert.Equal(1, C1RowsAt(manual, 0, 1));
    }

    // ---- Saving: manual Cross from the editor must survive the save-time validator ----

    private WorkspaceService CreateTwoCourseWorkspace()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        repo.SaveAll(new AppData(
            new List<Course> { Course("C1", 1, "P1", 1), Course("C2", 1, "P2", 1) },
            Professors(2),
            new List<Room> { new() { Id = "R1", Name = "강의실1", Capacity = 60 }, new() { Id = "R2", Name = "강의실2", Capacity = 60 } },
            new List<CrossGroup>(), new List<RetakeScenario>()));
        return new WorkspaceService(repo);
    }

    private static readonly SolutionAssignment[] OverlappingSameGrade =
    {
        new("C1", 0, 1, "R1", "A1"),
        new("C2", 0, 1, "R2", "A2"),
    };

    [Fact]
    public void SaveAcceptsSameGradeOverlapCoveredByManualCross()
    {
        var workspace = CreateTwoCourseWorkspace();
        var link = new SavedManualCrossLinkRow("C1", 1, "1", 0, 1, "R1", "C2", 1, "1", 0, 1, "R2", "HC11_ONLY_EXCEPTION", "A1", "A2");

        var saved = workspace.SaveTimetable("cross", OverlappingSameGrade, new[] { link });

        Assert.DoesNotContain(workspace.ValidateSavedTimetable(saved), issue => issue.IsError);
    }

    [Fact]
    public void UpdatedEditorPreservesMainManualCrossSaveAndExportValidation()
    {
        var workspace = CreateTwoCourseWorkspace();
        var link = new SavedManualCrossLinkRow("C1", 1, "1", 0, 1, "R1", "C2", 1, "1", 0, 1, "R2", "HC11_ONLY_EXCEPTION", "A1", "A2");
        var saved = workspace.SaveTimetable("cross", OverlappingSameGrade, new[] { link });
        var editor = new ManualEditViewModel(workspace, new NullConflictDialogService());
        editor.LoadFromSavedTimetable(saved);

        Assert.True(editor.ValidateBeforeExport(), editor.StatusMessage);
        Assert.True(editor.TrySaveTimetable(), editor.StatusMessage);
        Assert.Single(Assert.Single(workspace.SavedTimetables).ManualCrossLinks!);
    }

    [Fact]
    public void SaveRefusalNamesMissingReference()
    {
        var workspace = CreateTwoCourseWorkspace();

        var ex = Assert.Throws<InvalidOperationException>(() => workspace.SaveTimetable("missing-room",
            OverlappingSameGrade.Select(row => row with { RoomId = "missing" }).ToArray()));

        Assert.StartsWith("시간표 검증 오류가 있어 저장할 수 없습니다: ", ex.Message);
        Assert.Contains("강의실", ex.Message);
    }

    // ---- Generation run: an unexpected error must leave the user able to continue ----

    private sealed class ScriptedSolverService(Func<int, DiverseSolverResult> result, string? explanation = null, bool explainThrows = false)
        : SolverService
    {
        public int Calls { get; private set; }

        public override Task<DiverseSolverResult> SolveAsync(WorkspaceService workspace, DiverseSolverOptions options,
            IProgress<SolverProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(result(Calls));
        }

        public override Task<string?> ExplainInfeasibleAsync(WorkspaceService workspace, bool considerRetakeStudents,
            TimeSpan budget, CancellationToken cancellationToken = default) =>
            explainThrows ? throw new InvalidOperationException("boom") : Task.FromResult(explanation);
    }

    private WorkspaceService CreateSmallProject()
    {
        var repo = new SqliteRepository(_db);
        repo.EnsureCreated();
        var workspace = new WorkspaceService(repo);
        workspace.CreateEmptyProject("audit", 2026, "1학기");
        workspace.AddProfessor(new Professor { Id = "P1", Name = "교수1" });
        workspace.AddRoom(new Room { Id = "R1", Name = "강의실1", Capacity = 60 });
        workspace.AddCourse(Course("1", 3, "P1", 1, 2));
        return workspace;
    }

    [Fact]
    public async Task SolverCrash_ReportsErrorKeepsDataAndAllowsRetry()
    {
        var workspace = CreateSmallProject();
        var solver = new ScriptedSolverService(call => call == 1
            ? throw new InvalidOperationException("solver exploded")
            : new DiverseSolverResult("INFEASIBLE", Array.Empty<SolverSolution>(), null, null, null, 1));
        var input = new DataInputViewModel(workspace, solver);

        await input.SolveCommand.ExecuteAsync(null);

        Assert.StartsWith("오류:", input.StatusMessage);
        Assert.False(input.IsSolving);
        Assert.False(input.IsSolveComplete);
        Assert.Single(workspace.Courses);
        Assert.True(input.SolveCommand.CanExecute(null));

        await input.SolveCommand.ExecuteAsync(null);
        Assert.Equal(2, solver.Calls);
        Assert.StartsWith("INFEASIBLE", input.StatusMessage);
    }

    [Fact]
    public async Task UnexplainedInfeasible_UsesCoreExplanation()
    {
        var workspace = CreateSmallProject();
        var solver = new ScriptedSolverService(_ => new DiverseSolverResult("INFEASIBLE", Array.Empty<SolverSolution>(), null, null, null, 1),
            explanation: "GE-035: 과목1(1) 과목은 혼자서도 배치할 자리가 없습니다.");
        var input = new DataInputViewModel(workspace, solver);

        await input.SolveCommand.ExecuteAsync(null);

        Assert.Equal("INFEASIBLE: GE-035: 과목1(1) 과목은 혼자서도 배치할 자리가 없습니다.", input.StatusMessage);
        Assert.False(input.IsSolving);
    }

    [Fact]
    public async Task ExplanationFailure_FallsBackToGenericInfeasibleMessage()
    {
        var workspace = CreateSmallProject();
        var solver = new ScriptedSolverService(_ => new DiverseSolverResult("INFEASIBLE", Array.Empty<SolverSolution>(), null, null, null, 1),
            explainThrows: true);
        var input = new DataInputViewModel(workspace, solver);

        await input.SolveCommand.ExecuteAsync(null);

        Assert.Contains("GE-025", input.StatusMessage);
        Assert.False(input.IsSolving);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_db)) File.Delete(_db);
    }
}
