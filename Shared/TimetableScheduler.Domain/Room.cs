namespace TimetableScheduler.Domain;

public class Room
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsLab { get; set; }
    public int Capacity { get; set; }
    public bool IsImportedFromExcel { get; set; }
    public List<TimeSlot> UnavailableSlots { get; set; } = new();

    public Room Clone() => new()
    {
        Id = Id,
        Name = Name,
        IsLab = IsLab,
        Capacity = Capacity,
        IsImportedFromExcel = IsImportedFromExcel,
        UnavailableSlots = new List<TimeSlot>(UnavailableSlots),
    };
}
