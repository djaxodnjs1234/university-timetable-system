using Microsoft.Data.Sqlite;
using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class ProjectLifecycleTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "TimetableScheduler.ProjectLifecycleTests", Guid.NewGuid().ToString("N"));
    private readonly string _dbPath;

    public ProjectLifecycleTests()
    {
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "projects.db");
    }

    [Fact]
    public void CreateAndCloneProject_CopiesProjectDataAndSavedTimetablesIndependently()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        repository.SaveAll(BuildSourceData());
        repository.SaveProfessorTimePreferences(ProjectScope.LegacyProjectId, "P1", new[]
        {
            new ProfessorTimePreferenceRecord(ProjectScope.LegacyProjectId, "P1", 0, 1, ProjectInputState.Unavailable),
        });
        repository.UpsertSavedTimetable(new SavedTimetableRecord(
            "saved-source", "원본 시간표", DateTime.UtcNow,
            new[] { new TimetableAssignmentRow("C1", 0, 1, "R1", "A1") }));

        var blank = repository.CreateProject("빈 프로젝트", 2027, "1학기");
        var clone = repository.CloneProject(ProjectScope.LegacyProjectId, "복제 프로젝트", 2027, "2학기");

        var blankData = repository.LoadAll(blank.Id);
        var clonedData = repository.LoadAll(clone.Id);
        Assert.Empty(blankData.Courses);
        Assert.Single(clonedData.Courses);
        Assert.Equal("C1", clonedData.Courses[0].Id);
        Assert.Single(clonedData.Professors);
        Assert.Single(clonedData.Rooms);
        Assert.Single(clonedData.CrossGroups);
        Assert.Single(clonedData.RetakeScenarios);
        Assert.Equal(LunchPolicyMode.BanOneOfPeriods4And5, clonedData.SchedulePolicy.LunchMode);
        Assert.Equal(ProjectInputState.Unavailable,
            Assert.Single(repository.LoadProfessorTimePreferences(clone.Id, "P1")).State);
        var sourceTimetable = Assert.Single(repository.LoadSavedTimetables(ProjectScope.LegacyProjectId));
        var clonedTimetable = Assert.Single(repository.LoadSavedTimetables(clone.Id));
        Assert.NotEqual(sourceTimetable.Id, clonedTimetable.Id);
        Assert.Equal(sourceTimetable.Name, clonedTimetable.Name);
        Assert.Equal(sourceTimetable.Assignments, clonedTimetable.Assignments);

        clonedData.Courses[0].Name = "복제본 과목명";
        repository.SaveAll(clonedData, clone.Id);

        Assert.Equal("원본 과목명", Assert.Single(repository.LoadAll(ProjectScope.LegacyProjectId).Courses).Name);
        Assert.Equal("복제본 과목명", Assert.Single(repository.LoadAll(clone.Id).Courses).Name);
        var projects = repository.LoadProjects();
        Assert.Equal(3, projects.Count);
        Assert.Contains(projects, project => project.Id == blank.Id
            && project.Name == "빈 프로젝트"
            && project.AcademicYear == 2027
            && project.SemesterName == "1학기");
        Assert.Contains(projects, project => project.Id == clone.Id
            && project.Name == "복제 프로젝트"
            && project.AcademicYear == 2027
            && project.SemesterName == "2학기");
    }

    [Fact]
    public void LoadProjectTimetables_ReturnsEachProjectsSavedTimetablesWithoutSwitchingTheWorkspace()
    {
        var repository = new SqliteRepository(_dbPath);
        var workspace = new WorkspaceService(repository);
        var legacyTimetable = workspace.SaveTimetable("기존 학기 시간표", Array.Empty<SolutionAssignment>());
        var newProject = workspace.CreateEmptyProject("새 학기 프로젝트");
        var newTimetable = workspace.SaveTimetable("새 학기 시간표", Array.Empty<SolutionAssignment>());

        var legacyRows = workspace.LoadProjectTimetables(ProjectScope.LegacyProjectId);
        var newRows = workspace.LoadProjectTimetables(newProject.Id);

        Assert.Equal(newProject.Id, workspace.ActiveProjectId);
        Assert.Equal(legacyTimetable.Id, Assert.Single(legacyRows).Id);
        Assert.Equal(newTimetable.Id, Assert.Single(newRows).Id);
    }

    [Fact]
    public void CloneProject_CopiesSavedTimetableHistoryAndSchedulingRunWithNewIds()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        repository.SaveAll(BuildSourceData());
        var run = new SchedulingRunRecord("source-run", ProjectScope.LegacyProjectId, DateTime.UtcNow, null,
            "RUNNING", 1, 30, 1, 1234, 0, 1, "{}");
        var candidate = new SchedulingCandidateRecord("source-candidate", run.Id, 1, 10, 1, 2, 3, 4, "{}");
        repository.CreateSchedulingRun(run);
        repository.AddSchedulingRunLog(new SchedulingRunLogRecord("source-log", run.Id, DateTime.UtcNow, "INFO", "완료", 1));
        repository.CompleteSchedulingRun(run.Id, "COMPLETED", new[] { candidate }, new[]
        {
            new SchedulingCandidateAssignmentRecord(candidate.Id, 0, "C1", 0, 1, "R1", "A1"),
        });
        var sourceTimetable = repository.PromoteSchedulingCandidate(ProjectScope.LegacyProjectId, run.Id, candidate.Id, "원본 시간표");
        repository.UpsertSavedTimetable(sourceTimetable with
        {
            ManualCrossLinks = new[]
            {
                new SavedManualCrossLinkRow("C1", 2, "1", 0, 1, "R1", "C1", 2, "1", 0, 1, "R1", "HC11_ONLY_EXCEPTION", "A1", "A1"),
            },
        });
        repository.AddSavedTimetableActivity(new SavedTimetableActivityRecord("source-activity", sourceTimetable.Id, DateTime.UtcNow, "저장", "저장 완료"));

        var clone = repository.CloneProject(ProjectScope.LegacyProjectId, "전체 복제 프로젝트", 2027, "2학기");

        var clonedTimetable = Assert.Single(repository.LoadSavedTimetables(clone.Id));
        var clonedRun = Assert.IsType<SchedulingRunBundle>(repository.LoadLatestSchedulingRun(clone.Id));
        Assert.NotEqual(sourceTimetable.Id, clonedTimetable.Id);
        Assert.Equal(sourceTimetable.Assignments, clonedTimetable.Assignments);
        Assert.Single(clonedTimetable.ManualCrossLinks!);
        Assert.Equal("저장 완료", Assert.Single(repository.LoadSavedTimetableActivities(clonedTimetable.Id)).Description);
        Assert.NotEqual(run.Id, clonedRun.Run.Id);
        Assert.NotEqual(candidate.Id, Assert.Single(clonedRun.Candidates).Id);
        Assert.Equal("A1", Assert.Single(clonedRun.Assignments).AssignmentId);
        Assert.Equal(clonedTimetable.Id, clonedRun.Run.SavedTimetableId);
        Assert.Equal(2, repository.LoadTimetableVersions(clonedTimetable.Id).Count);
        Assert.DoesNotContain(repository.LoadTimetableVersions(clonedTimetable.Id), version => version.SourceCandidateId == candidate.Id);
    }

    [Fact]
    public void CreateAndCloneProject_RejectDuplicateNamesCaseInsensitively()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        repository.CreateProject("2027년 1학기", 2027, "1학기");

        var createError = Assert.Throws<InvalidOperationException>(() =>
            repository.CreateProject(" 2027년 1학기 ", 2027, "2학기"));
        var cloneError = Assert.Throws<InvalidOperationException>(() =>
            repository.CloneProject(ProjectScope.LegacyProjectId, "2027년 1학기", 2028, "1학기"));

        Assert.Contains("같은 프로젝트명", createError.Message);
        Assert.Contains("같은 프로젝트명", cloneError.Message);
    }

    [Fact]
    public void WorkspaceCloneProject_PreservesUserEditedName()
    {
        var workspace = new WorkspaceService(new SqliteRepository(_dbPath));
        var source = workspace.CreateEmptyProject("복제 원본", 2027, "1학기");

        var clone = workspace.CloneProject(source.Id, "사용자가 바꾼 프로젝트명", 2028, "2학기");

        Assert.Equal("사용자가 바꾼 프로젝트명", clone.Name);
        Assert.Equal(clone.Id, workspace.ActiveProjectId);
        Assert.Equal("사용자가 바꾼 프로젝트명",
            workspace.LoadProjects().Single(project => project.Id == clone.Id).Name);
    }

    [Fact]
    public void WorkspaceSuggestsNumericSuffixBeforeProjectCreation()
    {
        var workspace = new WorkspaceService(new SqliteRepository(_dbPath));

        var first = workspace.CreateEmptyProject("2027년 1학기", 2027, "1학기");
        var secondName = workspace.SuggestAvailableProjectName("2027년 1학기");
        var second = workspace.CreateEmptyProject(secondName, 2027, "1학기");
        var thirdName = workspace.SuggestAvailableProjectName("2027년 1학기");

        Assert.Equal("2027년 1학기", first.Name);
        Assert.Equal("2027년 1학기 (2)", secondName);
        Assert.Equal(secondName, second.Name);
        Assert.Equal("2027년 1학기 (3)", thirdName);
        Assert.Throws<InvalidOperationException>(() => workspace.CreateEmptyProject("2027년 1학기", 2027, "1학기"));
    }

    [Fact]
    public void DeleteProject_RemovesOnlyItsProjectScopedTimetables()
    {
        var repository = new SqliteRepository(_dbPath);
        repository.EnsureCreated();
        var deleted = repository.CreateProject("삭제 대상", 2027, "1학기");
        var retained = repository.CreateProject("유지 대상", 2027, "2학기");
        repository.UpsertSavedTimetable(new SavedTimetableRecord("delete-timetable", "삭제 시간표", DateTime.UtcNow, Array.Empty<TimetableAssignmentRow>()), deleted.Id);
        repository.UpsertSavedTimetable(new SavedTimetableRecord("retain-timetable", "유지 시간표", DateTime.UtcNow, Array.Empty<TimetableAssignmentRow>()), retained.Id);

        repository.DeleteProject(deleted.Id);

        Assert.False(repository.ProjectExists(deleted.Id));
        Assert.Empty(repository.LoadSavedTimetables(deleted.Id));
        Assert.True(repository.ProjectExists(retained.Id));
        Assert.Equal("유지 시간표", Assert.Single(repository.LoadSavedTimetables(retained.Id)).Name);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private static AppData BuildSourceData() => new(
        new List<Course>
        {
            new()
            {
                Id = "C1",
                Name = "원본 과목명",
                Grade = 2,
                HoursPerWeek = 2,
                CourseType = "전필",
                ProfessorId = "P1",
                Section = 1,
                BlockStructure = new List<int> { 2 },
            },
        },
        new List<Professor>
        {
            new() { Id = "P1", Name = "원본 교수" },
        },
        new List<Room>
        {
            new() { Id = "R1", Name = "원본 강의실", Capacity = 40 },
        },
        new List<CrossGroup>
        {
            new() { Id = "cross-1", BaseIds = new List<string> { "C1", "C1" } },
        },
        new List<RetakeScenario>
        {
            new() { CurrentGrade = 3, RetakeBaseId = "C1" },
        })
    {
        SchedulePolicy = new SchedulePolicy { LunchMode = LunchPolicyMode.BanOneOfPeriods4And5 },
    };
}
