namespace TimetableScheduler.Domain;

public class RetakeScenario
{
    public int CurrentGrade { get; set; }
    public string RetakeBaseId { get; set; } = "";

    public RetakeScenario Clone() => new() { CurrentGrade = CurrentGrade, RetakeBaseId = RetakeBaseId };
}
