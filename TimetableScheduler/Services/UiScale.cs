using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace TimetableScheduler.Services;

/// <summary>
/// One app-wide text/icon scale, chosen from the monitor the window opens on and never from
/// the window size. Applied once at startup by publishing scaled copies of Styles/Sizes.xaml
/// into Application.Resources, so every StaticResource size resolves to the scaled value.
/// </summary>
internal static class UiScale
{
    // Effective monitor width = physical pixels / Windows display scale.
    // 1707 epx (16" 2560x1600 @150%) → 1.0x (authored size), 1920 → ~1.03x, 2560 → ~1.14x.
    // Clamped to 0.85x..1.25x.
    private const double ReferenceMonitorWidth = 1707;
    private const double ReferenceScale = 1.0;
    private const double ScalePerPixel = 0.00016;
    private const double MinScale = 0.85;
    private const double MaxScale = 1.25;

    // Merged after the scaled sizes exist; order matches the former App.xaml order.
    private static readonly string[] SizeDependentDictionaries =
    [
        "Styles/Typography.xaml",
        "Styles/Spacing.xaml",
        "Styles/Buttons.xaml",
        "Styles/Inputs.xaml",
        "Styles/Cards.xaml",
        "Styles/Navigation.xaml",
        "Styles/Tables.xaml",
        "Styles/Timetable.xaml",
        "Styles/Dialogs.xaml",
        "Dialogs/CommonDialogs.xaml",
    ];

    private static bool _initialized;

    public static double Factor { get; private set; } = 1.0;

    /// <summary>Scales an authored font size for text created in code.</summary>
    public static double Font(double authoredSize) => Math.Round(authoredSize * Factor, 1);

    /// <summary>
    /// Must run before any page or style that uses the size resources is created.
    /// </summary>
    public static void Initialize(nint windowHandle)
    {
        if (_initialized)
            return;

        _initialized = true;
        Factor = ScaleForMonitor(GetEffectiveMonitorWidth(windowHandle));

        var resources = Application.Current.Resources;
        var authoredSizes = new ResourceDictionary { Source = new Uri("ms-appx:///Styles/Sizes.xaml") };
        foreach (var (key, value) in authoredSizes)
        {
            if (value is double size)
                resources[key] = Font(size);
        }

        foreach (var path in SizeDependentDictionaries)
            resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"ms-appx:///{path}") });
    }

    private static double ScaleForMonitor(double effectiveMonitorWidth) =>
        Math.Clamp(
            ReferenceScale + (effectiveMonitorWidth - ReferenceMonitorWidth) * ScalePerPixel,
            MinScale,
            MaxScale);

    private static double GetEffectiveMonitorWidth(nint windowHandle)
    {
        var displayArea = DisplayArea.GetFromWindowId(
            Win32Interop.GetWindowIdFromWindow(windowHandle),
            DisplayAreaFallback.Primary);
        var dpi = GetDpiForWindow(windowHandle);
        if (displayArea is null || dpi == 0)
            return ReferenceMonitorWidth;

        return displayArea.OuterBounds.Width * 96.0 / dpi;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
