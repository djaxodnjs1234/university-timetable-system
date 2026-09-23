using System;
using System.IO;
using System.Text.Json;
using TimetableScheduler.Data;

namespace TimetableScheduler.Services;

public static class SchoolOnboardingSettings
{
    private static readonly string LegacySettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TimetableScheduler",
        "school-onboarding.json");

    public static bool IsCompleted => Load().IsCompleted;

    public static string SchoolName => Load().SchoolName;

    public static void Complete(string schoolName)
    {
        App.GetRequiredService<SqliteRepository>().SaveSchoolOnboarding(schoolName);
    }

    private static SchoolOnboardingRecord Load()
    {
        var repository = App.GetRequiredService<SqliteRepository>();
        var stored = repository.LoadSchoolOnboarding();
        if (stored.IsCompleted)
            return stored;

        var legacy = LoadLegacy();
        if (legacy.Completed)
        {
            repository.SaveSchoolOnboarding(legacy.SchoolName);
            return new SchoolOnboardingRecord(true, legacy.SchoolName);
        }

        return stored;
    }

    private static LegacySchoolOnboardingState LoadLegacy()
    {
        try
        {
            if (!File.Exists(LegacySettingsPath))
                return new LegacySchoolOnboardingState(false, "");

            return JsonSerializer.Deserialize<LegacySchoolOnboardingState>(File.ReadAllText(LegacySettingsPath))
                ?? new LegacySchoolOnboardingState(false, "");
        }
        catch (IOException)
        {
            return new LegacySchoolOnboardingState(false, "");
        }
        catch (JsonException)
        {
            return new LegacySchoolOnboardingState(false, "");
        }
    }

    private sealed record LegacySchoolOnboardingState(bool Completed, string SchoolName);
}
