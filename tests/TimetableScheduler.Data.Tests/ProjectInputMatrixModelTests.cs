using TimetableScheduler.Data;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class ProjectInputMatrixModelTests
{
    [Fact]
    public void ProfessorMatrix_CyclesAllStatesAndCreatesCompleteProjectScopedRecords()
    {
        var model = new ProfessorPreferenceMatrixModel();
        var cell = model.Rows[0].Cells[0];

        cell.Advance();
        Assert.Equal(ProjectInputState.Preferred, cell.State);
        cell.Advance();
        Assert.Equal(ProjectInputState.Discouraged, cell.State);
        cell.Advance();
        Assert.Equal(ProjectInputState.Unavailable, cell.State);
        cell.Advance();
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
