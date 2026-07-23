# Fix Current Build Errors

1. Reproduce the current build failure and capture the exact compiler or XAML errors.
   - Verify: The failing project and file/line are identified from build output.
2. Apply the smallest code or project-file fix needed for the reported errors.
   - Verify: The changed lines map directly to the build failure.
3. Rebuild the affected solution.
   - Verify: The target build completes with 0 errors.
4. Run a focused smoke check for the touched area when available.
   - Verify: Either a relevant test/build check passes, or any unrelated existing test failures are documented.
5. Archive this plan after verification.
   - Verify: This file is moved to `docs/implementation/archive/`.

## Verification Notes

- `dotnet build TimetableScheduler\TimetableScheduler.sln` passed with 0 warnings and 0 errors.
- `dotnet build wpf\TimetableScheduler.slnx` initially failed because stale `testhost` process `11708` locked `TimetableScheduler.Wpf.Tests` output DLLs.
- Stopped the stale `testhost` process and reran `dotnet build wpf\TimetableScheduler.slnx`; it passed with 0 warnings and 0 errors.
