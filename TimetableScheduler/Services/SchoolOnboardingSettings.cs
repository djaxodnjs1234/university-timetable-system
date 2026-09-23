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

    public static string ContactPersonName => Load().ContactPersonName;

    public static SchoolOnboardingRecord Current => Load();

    public static void Complete(string schoolName, string contactPersonName)
    {
        App.GetRequiredService<SqliteRepository>().SaveSchoolOnboarding(schoolName, contactPersonName);
    }

    public static void Reset() => App.GetRequiredService<SqliteRepository>().ResetSchoolOnboarding();

    private static SchoolOnboardingRecord Load()
    {
        var repository = App.GetRequiredService<SqliteRepository>();
        var stored = repository.LoadSchoolOnboarding();
        if (stored.IsCompleted || !repository.ShouldImportLegacySchoolName())
            return stored;

        var legacy = LoadLegacy();
        if (legacy.Completed)
        {
            repository.ImportLegacySchoolName(legacy.SchoolName);
            return repository.LoadSchoolOnboarding();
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
