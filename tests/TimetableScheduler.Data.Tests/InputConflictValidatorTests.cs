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

    [Fact]
    public void RoomUnavailableConflict_NamesTheCourseRoomAndFixedTime()
    {
        var course = new Course
        {
            Id = "C101",
            Name = "자료구조",
            Section = 1,
            FixedRooms = new List<string> { "R101" },
            FixedSlots = new List<TimeSlot> { new(2, 4) },
        };
        var room = new Room { Id = "R101", Name = "공학관 101" };
        var availability = new[]
        {
            new RoomAvailabilityRecord("project-a", "R101", 2, 4, false, "시설 점검"),
        };

        var message = InputConflictValidator.FindRoomUnavailableConflict(new[] { course }, room, availability);

        Assert.Equal("'자료구조' 1분반의 고정시간이 수요일 4교시로 설정되어 있지만, 고정 강의실 '공학관 101'이 해당 시간에 사용 불가입니다.", message);
    }
}
