using TimetableScheduler.Data;
using TimetableScheduler.Domain;
using TimetableScheduler.ViewModel;

namespace TimetableScheduler.Data.Tests;

public sealed class InputConflictValidatorTests
{
    [Fact]
    public void ProfessorUnavailableConflict_NamesTheCourseProfessorAndFixedTime()
    {
        var course = new Course
        {
            Id = "C101",
            Name = "자료구조",
            Section = 1,
            ProfessorId = "P001",
            FixedSlots = new List<TimeSlot> { new(0, 1) },
        };
        var professor = new Professor
        {
            Id = "P001",
            Name = "김시관",
            UnavailableSlots = new List<TimeSlot> { new(0, 1) },
        };

        var message = InputConflictValidator.FindProfessorUnavailableConflict(new[] { course }, new[] { professor });

        Assert.Equal("'자료구조' 1분반의 고정시간이 월요일 1교시로 설정되어 있지만, 담당 교수 '김시관'의 불가능 시간과 겹칩니다.", message);
    }

}
