using System;
using System.IO;
using Microsoft.UI.Xaml;

namespace TimetableScheduler.Services;

public enum AppThemePreference
{
    System,
    Light,
    Dark,
}

public static class AppAppearanceSettings
{
    private const string ThemeFileName = "theme.txt";

    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TimetableScheduler");

    private static string ThemeFilePath => Path.Combine(SettingsDirectory, ThemeFileName);

    public static AppThemePreference LoadTheme()
    {
        try
        {
            if (!File.Exists(ThemeFilePath))
                return AppThemePreference.System;

            var value = File.ReadAllText(ThemeFilePath).Trim();
            return Enum.TryParse(value, ignoreCase: true, out AppThemePreference theme)
                ? theme
                : AppThemePreference.System;
        }
        catch
        {
            return AppThemePreference.System;
        }
    }

    public static void SaveTheme(AppThemePreference theme)
    {
        Directory.CreateDirectory(SettingsDirectory);
        File.WriteAllText(ThemeFilePath, theme.ToString());
    }

    public static void ApplyTheme(Window? window, AppThemePreference theme)
    {
        if (window?.Content is not FrameworkElement root)
            return;

        root.RequestedTheme = theme switch
        {
            AppThemePreference.Light => ElementTheme.Light,
            AppThemePreference.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
    }
}
