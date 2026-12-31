using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Scoring;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;
using TimetableScheduler.ViewModel.Services;

namespace TimetableScheduler.Data.Tests;

public sealed class ValidationPersistenceRegressionTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"validation-{Guid.NewGuid():N}.db");

    [Fact]
    public void ValidationReportUsesTimetableValidator()
    {
        var workspace = CreateWorkspace();
        var assignment = InvalidAssignments();

        Assert.Empty(ProjectInputReadinessValidator.Validate(workspace));
        Assert.Contains(TimetableValidator.Validate(workspace, assignment), issue => issue.IsError);
    }

    [Fact]
    public void InvalidTimetableCanSaveAsDraftButCannotFinalize()
    {
        var workspace = CreateWorkspace();
        var saved = workspace.SaveTimetable("invalid", InvalidAssignments());
        Assert.True(saved.IsDraft);
        Assert.Single(workspace.SavedTimetables);
        Assert.Throws<InvalidOperationException>(() => workspace.FinalizeSavedTimetable(saved.Id));
    }

    [Fact]
    public void ConflictingManualSaveKeepsErrorsForFinalization()
    {
        var repository = new SqliteRepository(_db);
        repository.EnsureCreated();
        repository.SaveAll(new AppData(
            new List<Course>
            {
                new() { Id = "C101", Name = "자료구조", Grade = 1, HoursPerWeek = 1, ProfessorId = "17" },
                new() { Id = "C102", Name = "운영체제", Grade = 2, HoursPerWeek = 1, ProfessorId = "17" },
            },
            new List<Professor>
            {
                new() { Id = "1", Name = "박교수" },
                new() { Id = "17", Name = "김교수" },
            },
            new List<Room>
            {
                new() { Id = "30", Name = "소강의실" },
                new() { Id = "301", Name = "대강의실" },
            },
            new List<CrossGroup>(), new List<RetakeScenario>()));
        var workspace = new WorkspaceService(repository);
        var manual = new ManualEditViewModel(workspace, new NullConflictDialogService());
        manual.LoadFromSnapshot(workspace.SchedulingSnapshot(),
            new RankedSolution(new[]
            {
                new SolutionAssignment("C101", 0, 1, "301"),
                new SolutionAssignment("C102", 0, 1, "301"),
            }, new SolutionScore(0, 0, 0, 0, 0)),
            "conflicting timetable");

        Assert.True(manual.TrySaveTimetable(), manual.StatusMessage);
        var saved = Assert.Single(workspace.SavedTimetables);
        Assert.True(saved.IsDraft);
        Assert.Contains(workspace.ValidateSavedTimetable(saved), issue => issue.Code == "RoomConflict" && issue.IsError);
        Assert.Contains(workspace.ValidateSavedTimetable(saved), issue => issue.Code == "ProfessorConflict" && issue.IsError);
        Assert.Throws<InvalidOperationException>(() => workspace.FinalizeSavedTimetable(saved.Id));
    }

    [Fact]
    public void LunchPlacementDependsOnTheSelectedPolicy()
    {
        var workspace = CreateWorkspace();
        var assignment = new[] { new SolutionAssignment("C1", 0, 5, "R1") };
        var noLunch = workspace.SchedulingSnapshot() with
        {
            SchedulePolicy = new SchedulePolicy { LunchMode = LunchPolicyMode.None },
        };
        noLunch.Courses.RemoveAll(course => course.Id != "C1");

        Assert.DoesNotContain(TimetableValidator.Validate(workspace, assignment, snapshot: noLunch),
            issue => issue.IsError);
        Assert.Contains(TimetableValidator.Validate(workspace, assignment),
            issue => issue.Code == "LunchConflict" && issue.IsError);
    }

    [Fact]
    public void ManualTimeBandAndFixedTimeWarningsCanBeSavedAndFinalized()
    {
        var workspace = CreateWorkspace();
        var snapshot = workspace.SchedulingSnapshot();
        snapshot.Courses.RemoveAll(course => course.Id != "C1");
        var course = snapshot.Courses.Single(row => row.Id == "C1");
        course.IsFixed = true;
        course.FixedSlots = new List<TimeSlot> { new(0, 1) };
        var manual = new ManualEditViewModel(workspace, new NullConflictDialogService());
        manual.LoadFromSnapshot(snapshot,
            new RankedSolution(new[] { new SolutionAssignment("C1", 0, 10, "R1") },
                new SolutionScore(0, 0, 0, 0, 0)),
            "intentional-night-class");

        Assert.True(manual.TrySaveTimetable());
        var saved = Assert.Single(workspace.SavedTimetables);
        var issues = workspace.ValidateSavedTimetable(saved);
        Assert.Contains(issues, issue => issue.Code == "AcademicLevelTimeBandViolation" && !issue.IsError);
        Assert.Contains(issues, issue => issue.Code == "FixedTimeViolation" && !issue.IsError);
        Assert.DoesNotContain(issues, issue => issue.IsError);

        workspace.FinalizeSavedTimetable(saved.Id);
        Assert.Equal(saved.Id, workspace.FinalizedTimetableId);
    }

    [Fact]
    public void DayNightCrossingBlockWarnsAndCanBeSavedAndFinalized()
    {
        var workspace = CreateWorkspace();
        var snapshot = workspace.SchedulingSnapshot();
        snapshot.Courses.RemoveAll(course => course.Id != "C1");
        var course = snapshot.Courses.Single(row => row.Id == "C1");
        course.HoursPerWeek = 2;
        course.BlockStructure = new List<int> { 2 };

        var nightBlock = TimetableValidator.Validate(workspace,
            new[] { new SolutionAssignment("C1", 0, 10, "R1"), new SolutionAssignment("C1", 0, 11, "R1") },
            snapshot: snapshot);
        var crossingAssignments = new[]
        {
            new SolutionAssignment("C1", 0, 9, "R1", "crossing-block"),
            new SolutionAssignment("C1", 0, 10, "R1", "crossing-block"),
        };
        var crossingBlock = TimetableValidator.Validate(workspace, crossingAssignments,
            snapshot: snapshot);

        Assert.Contains(nightBlock, issue => issue.Code == "BlockStartViolation" && !issue.IsError);
        Assert.DoesNotContain(nightBlock, issue => issue.IsError);
        Assert.Contains(crossingBlock, issue => issue.Code == "BlockStartViolation" && !issue.IsError);
        Assert.Contains(crossingBlock, issue => issue.Code == "AcademicLevelTimeBandViolation" && !issue.IsError);
        Assert.DoesNotContain(crossingBlock, issue => issue.IsError);

        var manual = new ManualEditViewModel(workspace, new NullConflictDialogService());
        manual.LoadFromSnapshot(snapshot,
            new RankedSolution(crossingAssignments, new SolutionScore(0, 0, 0, 0, 0)),
            "crossing-day-night");

        manual.ValidateAllCommand.Execute(null);
        Assert.Contains("경고", manual.StatusMessage);
        Assert.Contains("확정 가능", manual.StatusMessage);
        Assert.True(manual.TrySaveTimetable(), manual.StatusMessage);
        var saved = Assert.Single(workspace.SavedTimetables);
        Assert.DoesNotContain(workspace.ValidateSavedTimetable(saved), issue => issue.IsError);
        workspace.FinalizeSavedTimetable(saved.Id);
        Assert.Equal(saved.Id, workspace.FinalizedTimetableId);
    }

    [Fact]
    public void MissingFixedCourseIsStillAnError()
    {
        var workspace = CreateWorkspace();
        var snapshot = workspace.SchedulingSnapshot();
        var course = snapshot.Courses.Single(row => row.Id == "C1");
        course.IsFixed = true;
        course.FixedSlots = new List<TimeSlot> { new(0, 1) };

        var issues = TimetableValidator.Validate(workspace, Array.Empty<SolutionAssignment>(),
            snapshot: snapshot);

        Assert.Contains(issues, issue => issue.Code == "FixedTimeViolation" && issue.IsError);
        var saved = workspace.SaveTimetable(
            "missing-fixed-course", Array.Empty<SolutionAssignment>(), snapshot: snapshot);
        Assert.True(saved.IsDraft);
        Assert.Throws<InvalidOperationException>(() => workspace.FinalizeSavedTimetable(saved.Id));

        var manual = new ManualEditViewModel(workspace, new NullConflictDialogService());
        manual.LoadFromSnapshot(snapshot,
            new RankedSolution(Array.Empty<SolutionAssignment>(), new SolutionScore(0, 0, 0, 0, 0)),
            "missing fixed class");
        Assert.True(manual.TrySaveTimetable(), manual.StatusMessage);
        Assert.Contains("임시 저장", manual.StatusMessage);
    }

    [Fact]
    public void FinalizationChecksTheSavedCourseSnapshot()
    {
        var workspace = CreateWorkspace();
        var assignments = new[]
        {
            new SolutionAssignment("C1", 0, 1, "R1"),
            new SolutionAssignment("C2", 0, 1, "R2"),
        };
        var snapshot = workspace.SchedulingSnapshot();
        snapshot.Courses.Single(course => course.Id == "C2").ProfessorId = "P1";
        snapshot.Rooms.Add(new Room { Id = "R2", Name = "R2" });
        var saved = new SavedTimetableRecord(
            "snapshot-conflict", "snapshot-conflict", DateTime.UtcNow,
            assignments.Select(row => new TimetableAssignmentRow(row.CourseId, row.Day, row.Period, row.RoomId, row.AssignmentId)).ToList(),
            SnapshotJson: System.Text.Json.JsonSerializer.Serialize(snapshot));
        new SqliteRepository(_db).UpsertSavedTimetable(saved, workspace.ActiveProjectId);
        workspace.Reload();

        Assert.DoesNotContain(TimetableValidator.Validate(workspace, assignments), issue => issue.Code == "ProfessorConflict");
        Assert.Contains(workspace.ValidateSavedTimetable(Assert.Single(workspace.SavedTimetables)),
            issue => issue.Code == "ProfessorConflict" && issue.IsError);
        Assert.Throws<InvalidOperationException>(() => workspace.FinalizeSavedTimetable(saved.Id));
    }

    [Fact]
    public void InvalidCandidateCannotPromote()
    {
        var workspace = CreateWorkspace();
        const string runId = "invalid-run";
        const string candidateId = "invalid-candidate";
        workspace.CreateSchedulingRun(new SchedulingRunRecord(runId, workspace.ActiveProjectId,
            DateTime.UtcNow, null, "RUNNING", 1, 1, 1, 0, 0, 0, System.Text.Json.JsonSerializer.Serialize(AppData.Empty())));
        workspace.CompleteSchedulingRun(runId, "COMPLETED",
            new[] { new SchedulingCandidateRecord(candidateId, runId, 1, 0, 0, 0, 0, 0, "{}") },
            new[]
            {
                new SchedulingCandidateAssignmentRecord(candidateId, 0, "C1", 0, 1, "R1", "A1"),
                new SchedulingCandidateAssignmentRecord(candidateId, 1, "C2", 0, 1, "R1", "A2"),
            });

        Assert.Throws<InvalidOperationException>(() => workspace.PromoteSchedulingCandidate(runId, candidateId, "invalid"));
        Assert.Empty(workspace.SavedTimetables);
    }

    [Fact]
    public void FailedSaveCreatesNoVersion()
    {
        var workspace = CreateWorkspace();
        var saved = workspace.SaveTimetable("valid", Array.Empty<SolutionAssignment>());
        var before = workspace.GetTimetableVersions(saved.Id).Count;

        Assert.Throws<InvalidOperationException>(() => workspace.SaveTimetable("invalid",
            InvalidAssignments().Select(row => row with { RoomId = "missing" }).ToArray()));
        Assert.Equal(before, workspace.GetTimetableVersions(saved.Id).Count);
    }

    [Fact]
    public void FailedSaveCreatesNoSuccessHistory()
    {
        var workspace = CreateWorkspace();
        var saved = workspace.SaveTimetable("valid", Array.Empty<SolutionAssignment>());
        var before = workspace.GetSavedTimetableActivities(saved.Id).Count;

        Assert.Throws<InvalidOperationException>(() => workspace.SaveTimetable("invalid",
            InvalidAssignments().Select(row => row with { RoomId = "missing" }).ToArray()));
        Assert.Equal(before, workspace.GetSavedTimetableActivities(saved.Id).Count);
    }

    [Fact]
    public void ProjectValidationIsIsolated()
    {
        var workspace = CreateWorkspace();
        var projectA = workspace.ActiveProjectId;
        var aIssues = TimetableValidator.Validate(workspace, InvalidAssignments());
        var projectB = workspace.CreateEmptyProject("Project B");
        workspace.AddProfessor(new Professor { Id = "PB", Name = "PB" });
        workspace.AddRoom(new Room { Id = "RB", Name = "RB" });
        workspace.AddCourse(new Course { Id = "CB", Name = "CB", Grade = 1, HoursPerWeek = 1, ProfessorId = "PB" });
        var bIssues = TimetableValidator.Validate(workspace, new[] { new SolutionAssignment("CB", 0, 1, "RB") });

        Assert.Contains(aIssues, issue => issue.IsError && issue.Code == "RoomConflict");
        Assert.DoesNotContain(bIssues, issue => issue.IsError);
        Assert.Equal(projectB.Id, workspace.ActiveProjectId);
        workspace.SelectProject(projectA);
        Assert.Contains(TimetableValidator.Validate(workspace, InvalidAssignments()), issue => issue.IsError && issue.Code == "RoomConflict");
    }

    [Fact]
    public void MissingLastProjectFallsBackSafely()
    {
        var workspace = CreateWorkspace();
        var project = workspace.CreateEmptyProject("User project");
        var repository = new SqliteRepository(_db);
        repository.SaveLastActiveProjectId("deleted-project");

        var restored = new WorkspaceService(repository);

        Assert.Equal(project.Id, restored.ActiveProjectId);
        Assert.NotEqual("deleted-project", restored.ActiveProjectId);
    }

    [Fact]
    public void FinalizedTimetableIsUniqueWithinProjectAndIsolatedAcrossProjects()
    {
        var workspace = CreateWorkspace();
        var projectA = workspace.ActiveProjectId;
        var first = workspace.SaveTimetable("A-1", ValidAssignments());
        var second = workspace.SaveTimetable("A-2", ValidAssignments());

        workspace.FinalizeSavedTimetable(first.Id);
        Assert.Equal(first.Id, workspace.FinalizedTimetableId);

        Assert.Throws<InvalidOperationException>(() => workspace.FinalizeSavedTimetable(second.Id));
        Assert.Equal(first.Id, workspace.FinalizedTimetableId);

        var copy = workspace.CloneSavedTimetable(first.Id);
        Assert.NotEqual(copy.Id, workspace.FinalizedTimetableId);

        var projectB = workspace.CreateEmptyProject("Project B");
        workspace.AddProfessor(new Professor { Id = "PB", Name = "PB" });
        workspace.AddRoom(new Room { Id = "RB", Name = "RB" });
        workspace.AddCourse(new Course { Id = "CB", Name = "CB", Grade = 1, HoursPerWeek = 1, ProfessorId = "PB" });
        var other = workspace.SaveTimetable("B-1", new[] { new SolutionAssignment("CB", 0, 1, "RB") });
        workspace.FinalizeSavedTimetable(other.Id);
        Assert.Equal(other.Id, workspace.FinalizedTimetableId);

        workspace.SelectProject(projectA);
        Assert.Equal(first.Id, workspace.FinalizedTimetableId);
        Assert.NotEqual(projectB.Id, workspace.ActiveProjectId);
    }

    [Fact]
    public void InvalidSavedTimetableCannotBeFinalized()
    {
        var workspace = CreateWorkspace();
        var invalid = new SavedTimetableRecord(
            "invalid-saved",
            "invalid",
            DateTime.UtcNow,
            InvalidAssignments().Select(row => new TimetableAssignmentRow(row.CourseId, row.Day, row.Period, row.RoomId, row.AssignmentId)).ToList(),
            new List<SavedManualCrossLinkRow>());
        var repository = new SqliteRepository(_db);
        repository.UpsertSavedTimetable(invalid, workspace.ActiveProjectId);
        workspace.Reload();

        Assert.Throws<InvalidOperationException>(() => workspace.FinalizeSavedTimetable(invalid.Id));
        Assert.Null(workspace.FinalizedTimetableId);
    }

    [Fact]
    public void FinalizedTimetableCanBeUnfinalized()
    {
        var workspace = CreateWorkspace();
        var saved = workspace.SaveTimetable("finalized", ValidAssignments());

        workspace.FinalizeSavedTimetable(saved.Id);
        workspace.UnfinalizeSavedTimetable(saved.Id);

        Assert.Null(workspace.FinalizedTimetableId);
        workspace.Reload();
        Assert.Null(workspace.FinalizedTimetableId);
    }

    [Fact]
    public void TimetableNameRejectsEmoji()
    {
        var workspace = CreateWorkspace();

        Assert.Throws<InvalidOperationException>(() => workspace.SaveTimetable("✅ 시간표", Array.Empty<SolutionAssignment>()));
        Assert.Empty(workspace.SavedTimetables);
    }

    private WorkspaceService CreateWorkspace()
    {
        var repo = new SqliteRepository(_db); repo.EnsureCreated();
        repo.SaveAll(new AppData(
            new List<Course>
            {
                new() { Id = "C1", Name = "One", Grade = 1, HoursPerWeek = 1, ProfessorId = "P1" },
                new() { Id = "C2", Name = "Two", Grade = 2, HoursPerWeek = 1, ProfessorId = "P2" },
            },
            new List<Professor> { new() { Id = "P1", Name = "P1" }, new() { Id = "P2", Name = "P2" } },
            new List<Room> { new() { Id = "R1", Name = "R1" } }, new List<CrossGroup>(), new List<RetakeScenario>()));
        var workspace = new WorkspaceService(repo);
        foreach (var professorId in new[] { "P1", "P2" })
            workspace.SaveProfessorTimePreferences(professorId, Enumerable.Range(0, 5).SelectMany(day => Enumerable.Range(1, 9)
                .Select(period => new ProfessorTimePreferenceRecord(workspace.ActiveProjectId, professorId, day, period, ProjectInputState.Available))));
        return workspace;
    }

    private static IReadOnlyList<SolutionAssignment> InvalidAssignments() => new[]
    {
        new SolutionAssignment("C1", 0, 1, "R1"),
        new SolutionAssignment("C2", 0, 1, "R1"),
    };

    private static IReadOnlyList<SolutionAssignment> ValidAssignments() => new[]
    {
        new SolutionAssignment("C1", 0, 1, "R1"),
        new SolutionAssignment("C2", 1, 1, "R1"),
    };

    public void Dispose() { SqliteConnection.ClearAllPools(); if (File.Exists(_db)) File.Delete(_db); }
}
