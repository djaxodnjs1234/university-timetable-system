# Simplify Saved And Viewer Pages

1. Simplify the saved timetable page so the saved list is the main content.
   - Verify: remove metric cards and the detail/basic-info panel, rename the list title, and show created date in each row without local-only noise.
2. Simplify the timetable viewer page so the timetable is the main content.
   - Verify: remove top metric cards and selected-class summary panel, keep only useful filters/actions, and default to a smaller zoom for at-a-glance viewing.
3. Remove code-behind references to deleted controls.
   - Verify: the WinUI project compiles.
4. Run focused tests.
   - Verify: existing data tests still pass.
5. Archive this plan.
   - Verify: move this file to `docs/implementation/archive/`.

## Verification

- `dotnet build TimetableScheduler/TimetableScheduler.csproj -p:Platform=x64 -p:OutDir=C:\tmp\uts-saved-viewer-x64\ -clp:ErrorsOnly`
- `dotnet build TimetableScheduler/TimetableScheduler.sln -p:Platform=x86 -clp:ErrorsOnly`
- `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj --logger "console;verbosity=minimal"`
