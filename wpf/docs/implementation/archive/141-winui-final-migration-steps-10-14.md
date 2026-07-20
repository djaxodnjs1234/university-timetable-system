# WinUI Final Migration Steps 10-14

## Objective

Complete the remaining WPF-to-WinUI migration slices without changing accepted
WPF scheduling behavior.

## Scope

Included:
- Complete the WinUI manual edit flow after the initial read-only binding slice.
- Wire export, backup, and restore to existing shared services.
- Replace production-route mock scheduling data with real `WorkspaceService`
  data or truthful unavailable states.
- Run focused verification after each high-risk slice and record remaining
  gaps honestly.

Not included:
- Inventing new scheduling policies not present in WPF.
- Enabling WinUI-only pages to mutate scheduling data unless they map to an
  existing WPF operation.
- Rewriting shared WPF ViewModels solely for WinUI style preferences.

## Steps

1. Complete the WinUI manual edit command and dialog surface.
   Verify: WinUI build passes; safe commands call the real
   `ManualEditViewModel`; save/validation/discard confirmations use a WinUI
   `IConflictDialogService`.

2. Add manual edit grid interactions.
   Verify: selecting cells, moving to empty cells, swap, cross creation,
   staging, delete, undo, redo, reset, and clear selection invoke the same
   ViewModel methods as WPF and preserve assignment identities.

3. Wire export, backup, and restore.
   Verify: WinUI export produces an `.xlsx`; backup creates a database copy;
   restore reloads workspace data and saved manual metadata.

4. Replace or isolate mock data on production scheduling routes.
   Verify: core scheduling pages no longer depend on mock stores; placeholder
   pages show unavailable or read-only states instead of fake scheduling
   writes.

5. Run final regression checks.
   Verify: `dotnet build TimetableScheduler\TimetableScheduler.csproj` passes,
   focused WPF manual edit freedom tests pass, and full test/build status is
   recorded with any pre-existing failures separated from new failures.

## Stop/Ask Conditions

- Ask before changing the documented manual-edit freedom policy.
- Ask before deleting designer-only pages or large UI regions.
- Ask before enabling a WinUI-only data-writing workflow that has no WPF
  equivalent.
- Ask before destructive file operations, database replacement, or cleanup of
  unrelated generated output.

## Progress

- Step 10 interaction slice started.
- `ManualEditPage` now routes unified grid cell taps to the existing
  `ManualEditViewModel` selection, move, staged-placement, cross, and swap
  methods.
- Selected blocks can be moved to temporary storage and immediately placed
  back into the grid by clicking a target cell.
- Undo, redo, reset, full validation, clear selection, cross removal, swap, and
  delete buttons are wired to existing ViewModel commands where the designer UI
  already has enough information.
- Save, save-as-copy, validation confirmation, conflict summaries, and Excel
  export are wired through WinUI dialogs/file pickers while still calling the
  existing `ManualEditViewModel` commands.
- `BackupRestorePage` now uses `WorkspaceService.ExportDatabase` and
  `WorkspaceService.ImportDatabase` through WinUI file pickers. Unsupported
  designer-only automatic backup controls are disabled and the static sample
  metrics were changed to truthful manual-backup wording.
- `ExcelImportPage`, `ExportPage`, and `HomeDashboardPage` no longer show mock
  table/timetable samples on production routes. They now use real
  `WorkspaceService`, `ManualEditViewModel`, WinUI file pickers, and truthful
  unavailable states for unsupported options.
- Shell-level mock integrity checks and mock-backed status/profile/notification
  bindings were removed. The status bar now reports real workspace counts and
  saved timetable state; profile and notification controls show unavailable
  states instead of fake users or alerts.
- Mock-backed project, validation report, user, history, project metadata,
  login, approval, and new-project screens were converted to real-data previews
  where possible or truthful unavailable states where no WPF-backed data source
  exists. Unused mock timetable/table controls were removed.
- Production views/controls/flyouts no longer reference `MockDataStore`,
  `TimetableScheduler.Mock`, `MockTimetableGrid`, or `MockDataTable`; the
  remaining mock code is isolated under the `TimetableScheduler/Mock` folder.
- Verification: `dotnet build TimetableScheduler\TimetableScheduler.csproj`
  passes with 0 warnings and 0 errors after the interaction, save/export, and
  backup/restore, import/export page, and dashboard slices.
- Final verification:
  - `rg` found no production view/control/flyout references to `MockDataStore`,
    `TimetableScheduler.Mock`, `MockTimetableGrid`, or `MockDataTable`.
  - `rg` found no remaining designer sample/mock Korean placeholders in
    production views, controls, or flyouts.
  - `dotnet build TimetableScheduler\TimetableScheduler.csproj --nologo
    -v:minimal` passed with 0 warnings and 0 errors.
  - `dotnet test wpf\TimetableScheduler.Tests\TimetableScheduler.Tests.csproj
    --filter FullyQualifiedName~ManualEditFreedomTests --nologo -v:minimal`
    passed 28/28 tests.
  - Full `dotnet test wpf\TimetableScheduler.Tests\TimetableScheduler.Tests.csproj
    --nologo -v:minimal` did not pass: 703 passed, 73 failed, 0 skipped,
    776 total. The failures are concentrated in WPF ViewModel tests and were
    recorded separately from the WinUI build and focused manual-edit freedom
    regression result.
