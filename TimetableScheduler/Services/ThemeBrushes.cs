using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace TimetableScheduler.Services;

/// <summary>
/// Resolves a palette brush for UI that is built in code rather than XAML.
/// The palette lives in <c>Styles/Colors.xaml</c> inside
/// <c>ResourceDictionary.ThemeDictionaries</c>; XAML reaches it through
/// <c>{ThemeResource}</c>, but the plain <c>Application.Current.Resources[key]</c> indexer
/// does not search theme dictionaries, so code has to pick the right one itself.
/// </summary>
public static class ThemeBrushes
{
    private const string DarkThemeKey = "Default";
    private const string LightThemeKey = "Light";

    /// <summary>
    /// The brush for <paramref name="key"/> in the theme <paramref name="element"/> is
    /// currently rendered with. Call it again from <c>ActualThemeChanged</c> to follow a switch.
    /// </summary>
    public static Brush Get(FrameworkElement element, string key)
    {
        var effectiveTheme = element.IsLoaded
            ? element.ActualTheme
            : AppAppearanceSettings.ResolveStartupTheme();
        var theme = effectiveTheme == ElementTheme.Dark ? DarkThemeKey : LightThemeKey;
        return Resolve(Application.Current.Resources, key, theme)
            ?? Resolve(Application.Current.Resources, key, LightThemeKey)
            ?? new SolidColorBrush();
    }

    private static Brush? Resolve(ResourceDictionary dictionary, string key, string theme)
    {
        if (dictionary.ThemeDictionaries.TryGetValue(theme, out var themed) &&
            themed is ResourceDictionary themeDictionary &&
            themeDictionary.TryGetValue(key, out var themedValue) &&
            themedValue is Brush themedBrush)
        {
            return themedBrush;
        }

        // Theme dictionaries first, all the way down: a flat lookup on an outer dictionary
        // also searches merged ones and answers with a single theme-agnostic instance, which
        // would pin the brush to whichever theme was active at startup.
        foreach (var merged in dictionary.MergedDictionaries)
        {
            if (Resolve(merged, key, theme) is { } found)
                return found;
        }

        // Brushes that are not theme-dependent sit directly in the dictionary.
        if (dictionary.TryGetValue(key, out var value) && value is Brush brush)
            return brush;

        return null;
    }
}
