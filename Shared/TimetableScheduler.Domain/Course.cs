namespace TimetableScheduler.Domain;

public enum CourseUnavailableRoomRule
{
    Manual = 0,
    Lab = 1,
    NonLab = 2,
}

public class Course
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Grade { get; set; }
    public int HoursPerWeek { get; set; }

    public string CourseType { get; set; } = "전필";

    public string ProfessorId { get; set; } = "";
    private int? expectedEnrollment;
    public int? ExpectedEnrollment
    {
        get => expectedEnrollment;
        set => expectedEnrollment = value is < 0 ? null : value;
    }
    public int Section { get; set; } = 1;
    public string SectionLabel =>
        Section > 0 && Section <= 26
            ? ((char)('A' + Section - 1)).ToString()
            : Section.ToString();
    public string Department { get; set; } = "";

    public List<string> FixedRooms { get; set; } = new();

    public List<string> UnavailableRooms { get; set; } = new();

    public CourseUnavailableRoomRule UnavailableRoomRule { get; set; }

    public void RefreshUnavailableRooms(IEnumerable<Room> rooms)
    {
        if (FixedRooms.Count > 0)
        {
            UnavailableRooms.Clear();
            UnavailableRoomRule = CourseUnavailableRoomRule.Manual;
            return;
        }

        if (UnavailableRoomRule == CourseUnavailableRoomRule.Manual)
            return;

        var matchingRoomIds = rooms
            .Where(room => UnavailableRoomRule == CourseUnavailableRoomRule.Lab ? room.IsLab : !room.IsLab)
            .Select(room => room.Id)
            .ToList();
        UnavailableRooms.Clear();
        UnavailableRooms.AddRange(matchingRoomIds);
    }

    public List<int> BlockStructure { get; set; } = new();

    public bool IsFixed { get; set; }

    public List<TimeSlot> FixedSlots { get; set; } = new();

    public bool IsSchoolFixed { get; set; }

    public int SchoolFixedTargetGrade { get; set; }

    public List<string> CoteachProfs { get; set; } = new();
}
