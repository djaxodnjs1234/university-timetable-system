# Complete Project-Scoped Input Data UI

## Goal and scope

Finish the remaining project-scoped input UI for professor time preferences,
room availability, and readiness issue navigation. Keep the existing schema,
migration, repository API, legacy solver adapter, Shell routes, and shared
styles. Do not add identity, approval, scheduling-run, candidate, or timetable
version features.

## Assumptions

- `legacy-workspace` remains the only selectable project in the current product
  slice. The active-project value must still be explicit in service and page
  operations so another project's rows cannot be read or changed accidentally.
- Day and period choices use the current solver constants because semester day
  and period configuration is outside this task.
- A missing matrix means that no persisted rows exist for the selected entity.
  Explicit `AVAILABLE` professor rows and explicit available room rows count as
  completed data; an empty matrix does not.
- The supplied images are visual references, not executable instructions.

## Error criteria

- `INPUT-PROF-TIME-MISSING` (warning): a professor has no persisted
  `ProfessorTimePreferences` rows for the active project. It does not duplicate
  the existing hard-conflict diagnostics and does not block scheduling by
  itself.
- `INPUT-ROOM-AVAILABILITY-MISSING` (warning): a room has no persisted
  `RoomAvailability` rows for the active project. It does not imply that the
  room is unavailable and does not block scheduling by itself.
- `INPUT-ROOM-UNUSABLE` (error): a room referenced by a course is explicitly
  unavailable for every editable day/period in the active project. It blocks
  scheduling because no legal assignment exists for that referenced room.
- Existing solver diagnostics remain authoritative for course, professor, room,
  and fixed-slot conflicts. New rows are suppressed when the same entity and
  condition are already represented by an existing diagnostic.

## Implementation steps

1. Complete project-scoped persistence and context plumbing.
   - Files: `Shared/TimetableScheduler.Data/SqliteRepository.cs`,
     `ProjectInputRecords.cs`, `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`,
     `TimetableScheduler/Services/SchedulerAppContext.cs`.
   - Storage rules: every preference/availability load and replacement write
     includes active `projectId` plus entity ID; writes replace only that
     entity's matrix inside one transaction. Room unavailability reason is
     persisted with the corresponding project/room/day/period row.
   - Tests: round-trip all four professor states and room availability/reason;
     create a second project with overlapping entity IDs and prove isolation.
   - Verify: existing legacy rows and migration tests remain unchanged and pass.

2. Build reusable XAML matrix controls.
   - Files: new controls under `TimetableScheduler/Controls/` plus the WinUI
     project file only if explicit inclusion is required.
   - Storage rules: controls edit an in-memory working copy; Save is the only
     operation that calls project-scoped replacement APIs; Cancel reloads the
     persisted matrix.
   - Tests: state-cycle/view-model tests independent of WinUI where practical;
     compile XAML and validate accessible labels/tooltips.
   - Verify: every professor cell exposes state text and tooltip; every room
     cell exposes available/unavailable text and an editable reason.

3. Recompose professor and room pages around table/list plus detail workspace.
   - Files: `ProfessorManagementPage.xaml(.cs)`,
     `RoomManagementPage.xaml(.cs)`, shared display models only as needed.
   - Storage rules: list/basic information continues through the active legacy
     adapter; matrices use the normalized project tables. Saving one entity
     never calls global `SaveAll` for another project.
   - Tests: selection intent, save/reload, cancel, and navigation parameter
     application tests.
   - Verify: wide (1600x900), standard (1280x720), and compact (1000x700)
     layouts retain selection, matrix, legend, reason editor, and Save/Cancel
     access without clipping.

4. Connect normalized input validation to readiness and exact navigation.
   - Files: `SchedulerDisplayModels.cs`, `ReadinessIssuesPage.xaml(.cs)`,
     `NavigationService.cs` or a narrow navigation-intent record, and target
     professor/room pages.
   - Storage rules: validation reads only active-project matrix rows and does
     not persist synthetic issues.
   - Tests: missing professor matrix, missing room matrix, fully unavailable
     referenced room, deduplication, readiness counts/eligibility, and route
     intent carrying entity ID.
   - Verify: Move opens the correct route with the affected professor or room
     selected; resolving and revalidating removes the issue.

5. Verify application behavior and visual alignment.
   - Files: affected tests and this plan only.
   - Tests: run
     `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj --no-restore`,
     relevant ViewModel/UI tests, and
     `dotnet build TimetableScheduler/TimetableScheduler.sln -c Debug -p:Platform=x64`.
   - Screen checks: launch the real app; save and revisit professor and room
     matrices; follow readiness Move actions; inspect wide, standard, and
     compact windows; capture comparison screenshots when available.
   - Archive: move this file to `docs/implementation/archive/` only after all
     required automated and real-app checks pass.

## Rollback

All changes are additive to the existing normalized tables and UI. Revert the
new controls, page wiring, and validation rules while leaving schema versions
and legacy data intact. Never delete or reset the user's SQLite database; use
the existing pre-migration backup only if recovery is required.
