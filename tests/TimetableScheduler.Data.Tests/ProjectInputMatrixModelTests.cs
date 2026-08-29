using TimetableScheduler.Data;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class ProjectInputMatrixModelTests
{
    [Fact]
    public void ProfessorMatrix_CyclesFourStatesAndCreatesCompleteProjectScopedRecords()
    {
        var model = new ProfessorPreferenceMatrixModel();
        var cell = model.Rows[0].Cells[0];

        cell.ToggleUnavailable();
        Assert.Equal(ProjectInputState.Preferred, cell.State);
        cell.ToggleUnavailable();
        Assert.Equal(ProjectInputState.Discouraged, cell.State);
        cell.ToggleUnavailable();
        Assert.Equal(ProjectInputState.Unavailable, cell.State);
        cell.ToggleUnavailable();
        Assert.Equal(ProjectInputState.Available, cell.State);

        var rows = model.ToRecords("project-a", "professor-a");
        Assert.Equal(45, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.Equal("project-a", row.ProjectId);
            Assert.Equal("professor-a", row.ProfessorId);
        });
    }

    [Fact]
    public void ProfessorMatrix_LoadPreservesEveryPersistedState()
    {
        var model = new ProfessorPreferenceMatrixModel();
        model.Load(new[]
        {
            new ProfessorTimePreferenceRecord("project-a", "professor-a", 0, 1, ProjectInputState.Available),
            new ProfessorTimePreferenceRecord("project-a", "professor-a", 1, 1, ProjectInputState.Preferred),
            new ProfessorTimePreferenceRecord("project-a", "professor-a", 2, 1, ProjectInputState.Discouraged),
            new ProfessorTimePreferenceRecord("project-a", "professor-a", 3, 1, ProjectInputState.Unavailable),
        });

        Assert.Equal(ProjectInputState.Available, model.Rows[0].Cells[0].State);
        Assert.Equal(ProjectInputState.Preferred, model.Rows[0].Cells[1].State);
        Assert.Equal(ProjectInputState.Discouraged, model.Rows[0].Cells[2].State);
        Assert.Equal(ProjectInputState.Unavailable, model.Rows[0].Cells[3].State);
    }

    [Fact]
    public void RoomMatrix_RoundTripsUnavailableReasonAndClearsItWhenAvailable()
    {
        var model = new RoomAvailabilityMatrixModel();
        model.Load(new[] { new RoomAvailabilityRecord("project-a", "room-a", 2, 4, false, "시설 점검") });
        var cell = model.Rows.Single(row => row.Period == 4).Cells.Single(value => value.Day == 2);

        Assert.False(cell.IsAvailable);
        Assert.Equal("시설 점검", cell.UnavailableReason);
        cell.Toggle();

        var saved = model.ToRecords("project-a", "room-a").Single(row => row.Day == 2 && row.Period == 4);
        Assert.True(saved.IsAvailable);
        Assert.Null(saved.UnavailableReason);
    }
}
