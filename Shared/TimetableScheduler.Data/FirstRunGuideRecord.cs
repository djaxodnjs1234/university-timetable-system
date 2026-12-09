namespace TimetableScheduler.Data;

/// <summary>First-run state of one user database (AppSettings, schema version 16).</summary>
public sealed record FirstRunGuideRecord(string? ExampleProjectState, string? TutorialState);

public static class FirstRunGuideStates
{
    /// <summary>New database: the bundled example still has to be added.</summary>
    public const string ExamplePending = "PENDING";
    /// <summary>The example was added once; it is never added again, even if the user deletes it.</summary>
    public const string ExampleDone = "DONE";
    /// <summary>Database created before this version: an existing user, who gets no example.</summary>
    public const string ExampleNotNeeded = "NOT_NEEDED";

    public const string TutorialCompleted = "COMPLETED";
    public const string TutorialSkipped = "SKIPPED";
}
