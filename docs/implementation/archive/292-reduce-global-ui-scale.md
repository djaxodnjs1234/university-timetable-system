# Reduce Global UI Scale and Scale by Monitor Size

## Goal

Text and icon size must depend only on the monitor the app is on (its effective
resolution), never on the window size or maximized state. The default size on the
user's 16" 2560x1600 @150% monitor should be ~75% of the previous 1.22x (≈0.915x).

## Root causes found

1. The scaler multiplied by `XamlRoot.RasterizationScale` (Windows display scale), which
   WinUI already applies. A 16" laptop at 150% therefore got the maximum 1.22x enlargement
   on top of system scaling, and the value does not reflect monitor size.
2. `ResponsiveTypography.Apply` returned early whenever the scale was unchanged, so any
   element created after the last navigation (virtualized list items realized when the
   window grows, timetable cells re-rendered on resize, late-applied templates) kept its
   unscaled authored size. After shrink → maximize those elements appear larger.
3. A late-applied template child whose FontSize derives from an already scaled parent was
   captured with the scaled value as its baseline, so it was scaled twice.

## Steps

1. [x] Compute the scale from the monitor's effective width (DisplayArea bounds / rasterization
   scale), clamped, anchored at ≈0.915x for 1707 effective px.
   - verify: 1707 → ~0.915, 1920 → 0.95, 2560 → ~1.05, clamps 0.85..1.10.
2. [x] Make `Apply` idempotent: always walk, set only values that differ from the target.
   Guard baseline capture against parent-derived scaled values.
   - verify: repeated applies make no changes; new elements get scaled.
3. [x] In `ShellPage`, apply on load/navigation and queue a throttled apply after layout
   updates and window moves (monitor changes). Remove the XamlRoot-only trigger.
   - verify: no window-size input reaches the scale formula.
4. [x] Run tests and x64 Debug build, then archive.

## Verification

- `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj`
- `dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64 --no-restore -m:1`

## Results

- Tests passed (267). x64 Debug build: 0 warnings, 0 errors.
- Launched the app on the 16" 2560x1600 @150% monitor: maximized → restored 1800x1250 →
  maximized again. Text and icon sizes were identical in all three screenshots.
