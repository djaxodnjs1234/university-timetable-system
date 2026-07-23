# Fix Navigation, Generation, and DB Data Flow

1. Reproduce and inspect sidebar/button navigation and command handlers that can crash the app.
   - Verify: Each routed sidebar item and page button maps to a valid route or guarded action.
2. Connect the automatic timetable generation page to the real solver and persistence flow.
   - Verify: Starting generation produces saved timetable data that downstream pages can display.
3. Replace timetable-facing mock reads with repository-backed data where the real data layer exists.
   - Verify: Timetable viewer, generation preview/progress, and related selection state use DB-backed records or show an empty/needs-data state.
4. Build and run the relevant test suite, adding or updating focused tests if needed.
   - Verify: Build succeeds and tests covering navigation/generation/data flow pass.
5. Archive this plan after the implementation and verification are complete.
   - Verify: This file is moved to `docs/implementation/archive/`.

## Verification Notes

- `dotnet build TimetableScheduler\TimetableScheduler.sln` passed with 0 warnings and 0 errors.
- Root app source search for `Mock` / `MockDataStore` / mock timetable controls returned no remaining `.cs` or `.xaml` matches outside build output.
- `dotnet test wpf\TimetableScheduler.Tests\TimetableScheduler.Tests.csproj --no-build` still fails in pre-existing ViewModel/manual-edit scenarios outside this UI wiring change.
