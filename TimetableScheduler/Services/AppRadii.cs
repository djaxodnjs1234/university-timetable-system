using Microsoft.UI.Xaml;

namespace TimetableScheduler.Services;

/// <summary>
/// The four corner radii, for UI that is built in code rather than XAML.
/// They live in <c>Styles/Spacing.xaml</c>; XAML reaches them through
/// <c>{StaticResource}</c>, and code-behind that hand-builds a <c>Border</c> should come
/// here rather than writing a literal, which is how the app ended up with eight radii.
/// Unlike the palette these are not theme-dependent, so a flat resource lookup is enough.
/// </summary>
public static class AppRadii
{
    /// <summary>4 - a chip inside a row.</summary>
    public static CornerRadius Chip => Get("RadiusChip", 4);

    /// <summary>8 - a control: badge, marker, segment.</summary>
    public static CornerRadius Small => Get("RadiusSmall", 8);

    /// <summary>12 - inputs and buttons.</summary>
    public static CornerRadius Input => Get("RadiusInput", 12);

    /// <summary>20 - a card.</summary>
    public static CornerRadius Card => Get("RadiusCard", 20);

    private static CornerRadius Get(string key, double fallback) =>
        Application.Current?.Resources is { } resources
        && resources.TryGetValue(key, out var value)
        && value is CornerRadius radius
            ? radius
            : new CornerRadius(fallback);
}
