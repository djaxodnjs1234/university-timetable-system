using TimetableScheduler.Domain;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel.Grid;

namespace TimetableScheduler.Data.Tests;

public sealed class BreakdownTimetableLayoutTests
{
    [Fact]
    public void BreakdownView_UsesSeparateColumnsForOverlappingConsecutiveClasses()
    {
        var courses = new List<Course>
        {
            new() { Id = "A", Name = "A", Grade = 1, HoursPerWeek = 2 },
            new() { Id = "B", Name = "B", Grade = 1, HoursPerWeek = 1 },
        };
        var assignments = new List<SolutionAssignment>
        {
            new("A", 0, 2, "R1"),
            new("A", 0, 3, "R1"),
            new("B", 0, 3, "R2"),
        };

        var grid = new TimetableGridViewModel();
        grid.Render(assignments, courses);

        var first = Assert.Single(grid.VisualGrid.Cells.Where(cell => cell.Assignment.CourseId == "A"));
        var second = Assert.Single(grid.VisualGrid.Cells.Where(cell => cell.Assignment.CourseId == "B"));
        Assert.Equal(2, first.Assignment.RowSpan);
        Assert.NotEqual(first.SubColumnIdx, second.SubColumnIdx);
    }

    [Fact]
    public void BreakdownView_DoesNotMergeConsecutiveClassesInDifferentRooms()
    {
        var courses = new List<Course>
        {
            new() { Id = "A", Name = "A", Grade = 1, HoursPerWeek = 2 },
        };
        var assignments = new List<SolutionAssignment>
        {
            new("A", 0, 2, "R1"),
            new("A", 0, 3, "R2"),
        };

        var grid = new TimetableGridViewModel();
        grid.Render(assignments, courses, (_, roomId) => roomId == "R1");
        Assert.Single(grid.VisualGrid.Cells);

        grid.Render(assignments, courses);
        Assert.Equal(2, grid.VisualGrid.Cells.Count);
        Assert.All(grid.VisualGrid.Cells, cell => Assert.Equal(1, cell.Assignment.RowSpan));
    }
}
