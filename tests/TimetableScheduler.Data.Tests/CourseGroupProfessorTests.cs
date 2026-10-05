using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;
using TimetableScheduler.ViewModel.Pages;

namespace TimetableScheduler.Data.Tests;

public sealed class CourseGroupProfessorTests
{
    [Fact]
    public void RepresentativeSelection_FillsUnassignedSecondSection()
    {
        var group = new CourseGroupItem
        {
            Sections =
            [
                new Course { Section = 1 },
                new Course { Section = 2 },
            ],
        };

        group.SetRepresentativeProfessor("professor-a");

        Assert.Equal("professor-a", group.Sections[0].ProfessorId);
        Assert.Equal("professor-a", group.Sections[1].ProfessorId);
    }

    [Fact]
    public void RepresentativeChange_UpdatesInheritedSectionsButPreservesExplicitChoice()
    {
        var group = new CourseGroupItem
        {
            Sections =
            [
                new Course { Section = 1, ProfessorId = "professor-a" },
                new Course { Section = 2, ProfessorId = "professor-a" },
                new Course { Section = 3, ProfessorId = "professor-c" },
            ],
        };

        group.SetRepresentativeProfessor("professor-b");

        Assert.Equal("professor-b", group.Sections[0].ProfessorId);
        Assert.Equal("professor-b", group.Sections[1].ProfessorId);
        Assert.Equal("professor-c", group.Sections[2].ProfessorId);
    }

    [Fact]
    public void SaveGroup_FillsPreviouslyUnassignedSecondSection()
    {
        var workspace = WorkspaceService.CreateSession(AppData.Empty());
        workspace.AddCourse(new Course { Id = "C1-01", Name = "과목", Section = 1, HoursPerWeek = 1 });
        workspace.AddCourse(new Course { Id = "C1-02", Name = "과목", Section = 2, HoursPerWeek = 1 });
        var input = new DataInputViewModel(workspace, new SolverService());
        var group = Assert.Single(input.CourseGroups);
        group.Sections[0].ProfessorId = "professor-a";

        input.SaveGroupCommand.Execute(group);

        Assert.Equal("professor-a", workspace.Courses.Single(course => course.Section == 2).ProfessorId);
    }
}
