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
            if (UnavailableRoomRule != CourseUnavailableRoomRule.Manual)
            {
                UnavailableRooms.Clear();
                UnavailableRoomRule = CourseUnavailableRoomRule.Manual;
            }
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

    private List<int> blockStructure = new();
    // Block lengths describe a composition, not a weekday ordering.
    public List<int> BlockStructure
    {
        get => blockStructure;
        set => blockStructure = value.OrderBy(length => length).ToList();
    }

    public bool IsFixed { get; set; }

    public List<TimeSlot> FixedSlots { get; set; } = new();

    public bool IsSchoolFixed { get; set; }

    public int SchoolFixedTargetGrade { get; set; }

    public List<string> CoteachProfs { get; set; } = new();

    /// <summary>Deep copy: every list is a new instance.</summary>
    public Course Clone() => new()
    {
        Id = Id,
        Name = Name,
        Grade = Grade,
        HoursPerWeek = HoursPerWeek,
        CourseType = CourseType,
        ProfessorId = ProfessorId,
        ExpectedEnrollment = ExpectedEnrollment,
        Section = Section,
        Department = Department,
        FixedRooms = new List<string>(FixedRooms),
        UnavailableRooms = new List<string>(UnavailableRooms),
        UnavailableRoomRule = UnavailableRoomRule,
        BlockStructure = new List<int>(BlockStructure),
        IsFixed = IsFixed,
        FixedSlots = new List<TimeSlot>(FixedSlots),
        IsSchoolFixed = IsSchoolFixed,
        SchoolFixedTargetGrade = SchoolFixedTargetGrade,
        CoteachProfs = new List<string>(CoteachProfs),
    };
}
