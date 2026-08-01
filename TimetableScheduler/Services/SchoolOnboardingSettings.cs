using System;
using System.IO;
using System.Text.Json;

namespace TimetableScheduler.Services;

public static class SchoolOnboardingSettings
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TimetableScheduler",
        "school-onboarding.json");

    public static bool IsCompleted => Load().Completed;

    public static string SchoolName => Load().SchoolName;

    public static void Complete(string schoolName)
    {
        var directory = Path.GetDirectoryName(SettingsPath)!;
        Directory.CreateDirectory(directory);
        File.WriteAllText(
            SettingsPath,
            JsonSerializer.Serialize(new SchoolOnboardingState(true, schoolName.Trim())));
    }

    private static SchoolOnboardingState Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return new SchoolOnboardingState(false, "");

            return JsonSerializer.Deserialize<SchoolOnboardingState>(File.ReadAllText(SettingsPath))
                ?? new SchoolOnboardingState(false, "");
        }
        catch (IOException)
        {
            return new SchoolOnboardingState(false, "");
        }
        catch (JsonException)
        {
            return new SchoolOnboardingState(false, "");
        }
    }

    private sealed record SchoolOnboardingState(bool Completed, string SchoolName);
}
