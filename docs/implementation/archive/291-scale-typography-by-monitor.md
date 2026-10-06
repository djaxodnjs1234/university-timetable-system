# Scale Typography by Monitor Display Scale

## Goal

Make application text and icons follow the monitor's Windows display scale, independent of the app window's size or maximized state.

## Steps

1. [x] Trace the current typography scaler and confirm the WinUI per-monitor scale value and change notification to use.
   - Microsoft's WinUI guidance identifies `XamlRoot.RasterizationScale` and `XamlRoot.Changed` for per-monitor DPI updates.
2. [x] Replace window-width scaling with monitor display-scale scaling.
   - The authored size is retained at 100% display scale; display scaling above 122% is capped to preserve the existing maximum enlargement.
3. [x] Verify the code paths and run the test suite and app build.
   - Window size changes no longer call the typography scaler; the current monitor's scale is applied at load, navigation, and XamlRoot changes.
4. [x] Archive this plan after verification.

## Verification

- `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj` — passed, 267 tests.
- `dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64 --no-restore -m:1` — succeeded with zero warnings and errors.
- Source review confirmed no window width controls font/icon scaling.
