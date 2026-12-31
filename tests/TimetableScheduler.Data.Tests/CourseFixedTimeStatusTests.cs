using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Data.Tests;

public sealed class CourseFixedTimeStatusTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void CorrectedFixedTimeSaveClearsPreviousError(int sectionCount)
    {
        var input = CreateInput(sectionCount);
        var item = Assert.Single(input.CourseGroups);
        item.IsEditing = true;
        item.Sections[0].FixedSlots.Clear();

        Save(input, item);
        Assert.Contains("IE-010", input.StatusMessage);
        Assert.True(item.IsEditing);

        item.Sections[0].FixedSlots = new List<TimeSlot> { new(0, 1), new(0, 2) };
        Save(input, item);

        Assert.Equal("", input.StatusMessage);
        Assert.False(item.IsEditing);
    }

    [Fact]
    public void CancelingInvalidFixedTimeEditClearsPreviousError()
    {
        var input = CreateInput(1);
        var item = Assert.Single(input.CourseGroups);
        item.IsEditing = true;
        item.Sections[0].FixedSlots.Clear();

        input.SaveSectionCommand.Execute(item);
        Assert.Contains("IE-010", input.StatusMessage);

        input.CancelGroupCommand.Execute(item);

        Assert.Equal("", input.StatusMessage);
        Assert.False(item.IsEditing);
        Assert.Equal(2, item.Sections[0].FixedSlots.Count);
    }

    private static DataInputViewModel CreateInput(int sectionCount)
    {
        var courses = Enumerable.Range(1, sectionCount).Select(section => new Course
        {
            Id = $"C1-{section:00}",
            Name = "고정 수업",
            Grade = 1,
            Section = section,
            HoursPerWeek = 2,
            BlockStructure = new List<int> { 2 },
            IsFixed = true,
            FixedSlots = new List<TimeSlot> { new(section - 1, 1), new(section - 1, 2) },
        }).ToList();
        var data = new AppData(courses, new List<Professor>(), new List<Room>(),
            new List<CrossGroup>(), new List<RetakeScenario>());
        return new DataInputViewModel(WorkspaceService.CreateSession(data), new SolverService());
    }

    private static void Save(DataInputViewModel input, CourseGroupItem item)
    {
        if (item.IsFixedIndividual)
            input.SaveSectionCommand.Execute(item);
        else
            input.SaveGroupCommand.Execute(item);
    }
}
