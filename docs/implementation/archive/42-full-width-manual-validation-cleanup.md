# Full Width Manual Validation Cleanup

1. Make the shell content area use the available screen width by default.
   - Verify: remove the centered max-width shell constraint so pages can stretch.
2. Simplify manual edit for timetable-first editing.
   - Verify: remove nonessential top metric text, keep the timetable wide, and hide the three right-side tool panels until opened.
3. Convert manual edit side tools into temporary overlays above the timetable.
   - Verify: inspector, block storage, and validation status are collapsed by default and can be opened from compact buttons.
4. Simplify the validation report page.
   - Verify: remove the four top metric boxes and keep the report list/detail content.
5. Run build and focused tests.
   - Verify: WinUI project compiles and data tests pass.
6. Archive this plan.
   - Verify: move this file to `docs/implementation/archive/`.

## Verification

- Removed all remaining `DesktopContentMaxWidth` constraints from `TimetableScheduler/Views` and `TimetableScheduler/Controls`; `rg "DesktopContentMaxWidth" TimetableScheduler/Views TimetableScheduler/Controls -n` returned no matches.
- `dotnet build TimetableScheduler/TimetableScheduler.csproj -p:Platform=x64 -p:OutDir=C:\tmp\uts-full-width-manual-validation-x64\ -clp:ErrorsOnly` passed with 0 errors and 0 warnings.
- `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj --logger "console;verbosity=minimal"` passed: 5 passed, 0 failed.
