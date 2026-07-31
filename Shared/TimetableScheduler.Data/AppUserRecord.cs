namespace TimetableScheduler.Data;

public sealed record AppUserRecord(
    string Id,
    string Password,
    string DisplayName,
    DateTime CreatedAt);
