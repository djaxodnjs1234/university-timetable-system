using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.Scoring;
using TimetableScheduler.Solver;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;
using TimetableScheduler.ViewModel.Services;

namespace TimetableScheduler.Data.Tests;

public sealed class ManualCrossReplacementTests
{
    [Fact]
    public void DismissingDragSelectionPreservesAssignmentsAndCrossLinks()
    {
        var data = TestData();
        var manual = new ManualEditViewModel(WorkspaceService.CreateSession(data), new NullConflictDialogService());
        manual.LoadFromSnapshot(data, Solution(), "selection dismissal", new[]
        {
            Link("NET-1", 1, 8, "R1", "CPP-2", 2, 8, "R2", "NET", "CPP"),
        });
        var originalLink = Assert.Single(manual.WorkingCrossLinks);
        var placements = manual.Grid.Cells.Select(cell => (cell.Day, cell.Period, cell.Assignment.AssignmentId)).ToArray();
        var source = manual.Grid.Cells.Single(cell => cell.Assignment.CourseId == "NET-1");
        manual.BeginDragMovePreview(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        manual.DismissSelection();
        manual.EndDragMovePreview();

        Assert.Null(manual.SelectedAssignment);
        Assert.Null(manual.SelectedDay);
        Assert.Null(manual.SelectedPeriod);
        Assert.Empty(manual.Grid.EditStates);
        Assert.Equal(originalLink, Assert.Single(manual.WorkingCrossLinks));
        Assert.Equal(placements, manual.Grid.Cells.Select(cell => (cell.Day, cell.Period, cell.Assignment.AssignmentId)).ToArray());
        Assert.False(manual.HasUnsavedChanges);
    }

    [Fact]
    public void ExistingSourceCrossIsReplacedWhenCrossingAtAnotherTime()
    {
        var data = TestData();
        var manual = new ManualEditViewModel(WorkspaceService.CreateSession(data), new NullConflictDialogService());
        manual.LoadFromSnapshot(data, Solution(), "cross replacement", new[]
        {
            Link("NET-1", 1, 8, "R1", "CPP-2", 2, 8, "R2", "NET", "CPP"),
        });
        var source = manual.Grid.Cells.Single(c => c.Assignment.CourseId == "NET-1");
        var target = manual.Grid.Cells.Single(c => c.Assignment.CourseId == "WEB-2");
        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        var hover = manual.EvaluateCrossHover(target.Day, target.Period, target.Grade, target.SubColumnIdx, target.Assignment);
        Assert.True(hover.CanCreate, hover.Reason);

        manual.HandleCrossAddRequested(target.Day, target.Period, target.Grade, target.SubColumnIdx, target.Assignment);

        var link = Assert.Single(manual.WorkingCrossLinks);
        Assert.True(link.MatchesPair("NET-1", "WEB-2"));
        Assert.Contains(manual.Grid.Cells, c => c.Assignment.CourseId == "NET-1" && c.Day == 1 && c.Period == 3);
        Assert.Contains(manual.Grid.Cells, c => c.Assignment.CourseId == "CPP-2" && c.Day == 1 && c.Period == 8);

        manual.UndoCommand.Execute(null);
        Assert.True(Assert.Single(manual.WorkingCrossLinks).MatchesPair("NET-1", "CPP-2"));
        Assert.Contains(manual.Grid.Cells, c => c.Assignment.CourseId == "NET-1" && c.Day == 1 && c.Period == 8);
    }

    [Fact]
    public void TargetAlreadyInAnotherCrossCannotGainASecondPartner()
    {
        var data = TestData();
        data.Courses.Add(new Course { Id = "OTHER-1", Name = "다른 수업", Grade = 2, Section = 1,
            HoursPerWeek = 2, BlockStructure = new List<int> { 2 }, ProfessorId = "P4" });
        data.Professors.Add(new Professor { Id = "P4", Name = "교수4" });
        data.Rooms.Add(new Room { Id = "R4", Name = "강의실4" });
        var solution = Solution();
        var assignments = solution.Assignment.Concat(new[]
        {
            new SolutionAssignment("OTHER-1", 1, 3, "R4", "OTHER"),
            new SolutionAssignment("OTHER-1", 1, 4, "R4", "OTHER"),
        }).ToList();
        var manual = new ManualEditViewModel(WorkspaceService.CreateSession(data), new NullConflictDialogService());
        manual.LoadFromSnapshot(data, new RankedSolution(assignments, solution.Score), "occupied target", new[]
        {
            Link("WEB-2", 2, 3, "R3", "OTHER-1", 1, 3, "R4", "WEB", "OTHER"),
        });
        var source = manual.Grid.Cells.Single(c => c.Assignment.CourseId == "NET-1");
        var target = manual.Grid.Cells.Single(c => c.Assignment.CourseId == "WEB-2");
        manual.SelectCell(source.Day, source.Period, source.Grade, source.SubColumnIdx, source.Assignment);

        var hover = manual.EvaluateCrossHover(target.Day, target.Period, target.Grade, target.SubColumnIdx, target.Assignment);
        Assert.False(hover.CanCreate);
        Assert.Contains("이미 다른 교차 과목", hover.Reason);

        manual.HandleCrossAddRequested(target.Day, target.Period, target.Grade, target.SubColumnIdx, target.Assignment);
        Assert.True(Assert.Single(manual.WorkingCrossLinks).MatchesPair("WEB-2", "OTHER-1"));
    }

    private static AppData TestData() => new(
        new List<Course>
        {
            new() { Id = "NET-1", Name = "컴퓨터네트워크", Grade = 2, Section = 1, HoursPerWeek = 2,
                BlockStructure = new List<int> { 2 }, ProfessorId = "P1" },
            new() { Id = "CPP-2", Name = "C++프로그래밍", Grade = 2, Section = 2, HoursPerWeek = 2,
                BlockStructure = new List<int> { 2 }, ProfessorId = "P2" },
            new() { Id = "WEB-2", Name = "웹프로그래밍", Grade = 2, Section = 2, HoursPerWeek = 2,
                BlockStructure = new List<int> { 2 }, ProfessorId = "P3" },
        },
        new List<Professor>
        {
            new() { Id = "P1", Name = "교수1" },
            new() { Id = "P2", Name = "교수2" },
            new() { Id = "P3", Name = "교수3" },
        },
        new List<Room>
        {
            new() { Id = "R1", Name = "강의실1" },
            new() { Id = "R2", Name = "강의실2" },
            new() { Id = "R3", Name = "강의실3" },
        },
        new List<CrossGroup>(), new List<RetakeScenario>())
        { SchedulePolicy = new SchedulePolicy { LunchMode = LunchPolicyMode.None } };

    private static RankedSolution Solution() => new(new[]
    {
        new SolutionAssignment("NET-1", 1, 8, "R1", "NET"),
        new SolutionAssignment("NET-1", 1, 9, "R1", "NET"),
        new SolutionAssignment("CPP-2", 1, 8, "R2", "CPP"),
        new SolutionAssignment("CPP-2", 1, 9, "R2", "CPP"),
        new SolutionAssignment("WEB-2", 1, 3, "R3", "WEB"),
        new SolutionAssignment("WEB-2", 1, 4, "R3", "WEB"),
    }, new SolutionScore(0, 0, 0, 0, 0));

    private static SavedManualCrossLinkRow Link(
        string sourceCourse, int sourceSection, int sourcePeriod, string sourceRoom,
        string targetCourse, int targetSection, int targetPeriod, string targetRoom,
        string sourceId, string targetId) =>
        new(sourceCourse, 2, sourceSection.ToString(), 1, sourcePeriod, sourceRoom,
            targetCourse, 2, targetSection.ToString(), 1, targetPeriod, targetRoom,
            "HC11_ONLY_EXCEPTION", sourceId, targetId);
}
