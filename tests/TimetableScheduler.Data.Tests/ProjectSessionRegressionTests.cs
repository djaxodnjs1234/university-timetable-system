using System.Text.Json;
using Microsoft.Data.Sqlite;
using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Services;

namespace TimetableScheduler.Data.Tests;

public sealed class ProjectSessionRegressionTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"session-{Guid.NewGuid():N}.db");

    [Fact]
    public void ProjectSwitchClearsPreviousSession()
    {
        var workspace = CreateWorkspace();
        workspace.SaveTimetable("A", Array.Empty<TimetableScheduler.Solver.SolutionAssignment>());
        var a = workspace.ActiveProjectId;
        var b = workspace.CreateEmptyProject("B");

        Assert.Empty(workspace.SavedTimetables);
        Assert.NotEqual(a, workspace.ActiveProjectId);
        Assert.Single(workspace.LoadProjectTimetables(a));
        Assert.Equal(b.Id, workspace.ActiveProjectId);
    }

    [Fact]
    public void ProjectSwitchClearsManualEditSession()
    {
        var workspace = CreateWorkspace();
        var manual = new TimetableScheduler.ViewModel.Pages.ManualEditViewModel(workspace, new NullConflictDialogService());
        manual.ResetSession();
        workspace.CreateEmptyProject("B");
        manual.ResetSession();

        Assert.Empty(manual.WorkingCrossLinks);
        Assert.Empty(manual.WorkingCrossGroups);
        Assert.False(manual.UndoCommand.CanExecute(null));
        Assert.False(manual.RedoCommand.CanExecute(null));
    }

    [Fact]
    public void ProjectSwitchRestoresProjectState()
    {
        var workspace = CreateWorkspace();
        var a = workspace.ActiveProjectId;
        CompleteRun(workspace, "run-a", "candidate-a", DateTime.UtcNow.AddMinutes(-2));
        var b = workspace.CreateEmptyProject("B");
        CompleteRun(workspace, "run-b", "candidate-b", DateTime.UtcNow.AddMinutes(-1));

        workspace.SelectProject(a);
        Assert.Equal("run-a", workspace.GetLatestSchedulingRun()!.Run.Id);
        workspace.SelectProject(b.Id);
        Assert.Equal("run-b", workspace.GetLatestSchedulingRun()!.Run.Id);
    }

    [Fact]
    public void LastActiveProjectRestored()
    {
        var workspace = CreateWorkspace();
        var project = workspace.CreateEmptyProject("Restored");
        var restored = new WorkspaceService(new SqliteRepository(_db));

        Assert.Equal(project.Id, restored.ActiveProjectId);
    }

    [Fact]
    public void LatestSuccessfulRunRestored()
    {
        var workspace = CreateWorkspace();
        CompleteRun(workspace, "successful", "candidate-success", DateTime.UtcNow.AddMinutes(-2));
        workspace.CreateSchedulingRun(new SchedulingRunRecord("failed", workspace.ActiveProjectId,
            DateTime.UtcNow, DateTime.UtcNow, "FAILED", 1, 1, 1, 0, 0, 0, JsonSerializer.Serialize(AppData.Empty())));

        Assert.Equal("successful", workspace.GetLatestSchedulingRun()!.Run.Id);
    }

    private WorkspaceService CreateWorkspace()
    {
        var repo = new SqliteRepository(_db); repo.EnsureCreated(); return new WorkspaceService(repo);
    }

    private static void CompleteRun(WorkspaceService workspace, string runId, string candidateId, DateTime createdAt)
    {
        workspace.CreateSchedulingRun(new SchedulingRunRecord(runId, workspace.ActiveProjectId, createdAt, null, "RUNNING", 1, 1, 1, 0, 0, 0, JsonSerializer.Serialize(AppData.Empty())));
        workspace.CompleteSchedulingRun(runId, "COMPLETED", new[] { new SchedulingCandidateRecord(candidateId, runId, 1, 1, 1, 1, 1, 1, "{}") }, Array.Empty<SchedulingCandidateAssignmentRecord>());
    }

    public void Dispose() { SqliteConnection.ClearAllPools(); if (File.Exists(_db)) File.Delete(_db); }
}
