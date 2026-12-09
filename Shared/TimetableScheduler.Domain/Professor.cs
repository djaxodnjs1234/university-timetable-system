namespace TimetableScheduler.Domain;

public class Professor
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    public List<TimeSlot> UnavailableSlots { get; set; } = new();

    public List<string> UnavailableRooms { get; set; } = new();

    /// <summary>Deep copy. The deprecated <see cref="UnavailableRooms"/> restriction is intentionally not carried over.</summary>
    public Professor Clone() => new()
    {
        Id = Id,
        Name = Name,
        UnavailableSlots = new List<TimeSlot>(UnavailableSlots),
        UnavailableRooms = new List<string>(),
    };
}
