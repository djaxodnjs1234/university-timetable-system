# Fix WinUI Build

1. Reproduce the WinUI-only build using `TimetableScheduler\TimetableScheduler.sln` and Visual Studio-style platform configurations.
   - Verify: The failing configuration and exact error output are identified.
2. Apply the smallest fix needed for the WinUI build failure.
   - Verify: The fix only touches files required by the reported error.
3. Rebuild the WinUI solution for the relevant configuration.
   - Verify: The WinUI build exits with 0 errors.
4. Archive this plan after verification.
   - Verify: This file is moved to `docs/implementation/archive/`.

## Verification Notes

- `dotnet build TimetableScheduler\TimetableScheduler.sln -p:Configuration=Debug -p:Platform=x64` reproduced WinUI errors from stale generated XAML files under `TimetableScheduler\obj\x64`.
- Source search for `Mock` / `TimetableScheduler.Mock` / `mock:` in WinUI `.cs` and `.xaml` returned no matches, confirming the errors were from generated artifacts.
- `dotnet clean TimetableScheduler\TimetableScheduler.sln -p:Configuration=Debug -p:Platform=x64` removed stale generated `MockDataTable` / `MockTimetableGrid` artifacts.
- Rebuilding `dotnet build TimetableScheduler\TimetableScheduler.sln -p:Configuration=Debug -p:Platform=x64` passed with 0 warnings and 0 errors.
