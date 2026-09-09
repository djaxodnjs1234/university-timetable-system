# Relax Manual Timetable Slots And Height

## Goal
Remove the fixed advisory highlighting for Monday first period and Friday afternoon in manual editing, and make shared timetable rows taller so course-card text is easier to read.

## Plan
1. Remove the hard-coded manual-edit advisory warnings for Monday first period and Friday afternoon.
   - Verify: those slots render as ordinary movable slots and no longer produce advisory text; normal conflict validation remains unchanged.
2. Increase the shared timetable period-row height.
   - Verify: manual editing and other WinUI timetable views render taller course blocks without changing their data or placement behavior.
3. Add or update focused tests for the removed advisory behavior and the shared sizing constant where practical.
   - Verify: the relevant test project passes.
4. Build the WinUI solution.
   - Verify: `dotnet build TimetableScheduler\TimetableScheduler.sln -c Debug -p:Platform=x64` succeeds.
5. Archive this plan after verification.
   - Verify: this file is moved to `docs/implementation/archive/`.

## Verification
- Passed: four focused manual-edit tests confirm that Monday first period and Friday afternoon are ordinary movable targets and moves no longer report an advisory warning.
- Passed: `dotnet build Shared\TimetableScheduler.ViewModel\TimetableScheduler.ViewModel.csproj -c Debug --no-restore` with zero warnings and errors.
- Not completed: the WinUI solution build could not restore the `TimetableScheduler` project's NuGet packages because this environment cannot reach `api.nuget.org` (`NU1301`). The shared project that contains the warning-removal logic compiled successfully.
