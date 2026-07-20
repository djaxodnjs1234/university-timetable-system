# WPF to WinUI Migration Plan

## Objective

Move the working WPF timetable scheduler behavior into the WinUI project under
`TimetableScheduler/` while preserving the behavior that already works in the
WPF app. The WinUI designer pages should be kept as the visual target, but mock
data and incomplete page flows must be replaced with the existing domain, data,
solver, scoring, and ViewModel behavior from `wpf/`.

## Current Findings

- The WPF source of truth is split into reusable projects:
  `TimetableScheduler.Domain`, `TimetableScheduler.Data`,
  `TimetableScheduler.Solver`, `TimetableScheduler.Scoring`,
  `TimetableScheduler.ViewModel`, and the WPF UI project.
- The WPF user flow is compact and behavior-heavy:
  saved timetable selection, data input, generated result preview, and manual
  edit.
- The WinUI project already has a broad designer shell with 31 routes, page
  styles, controls, and mock models.
- The WinUI project currently builds successfully by itself:
  `dotnet build TimetableScheduler\TimetableScheduler.sln` completed with
  0 warnings and 0 errors.
- The WinUI shell currently injects `MockDataStore` into navigated pages, so
  real behavior must be introduced deliberately page by page.

## Assumptions

- Existing WPF behavior is the functional baseline.
- Designer XAML in `TimetableScheduler/` is the visual baseline unless it
  blocks functional parity.
- No new scheduling rules should be invented during migration.
- New WinUI-only pages without WPF equivalents should support navigation and
  workflow continuity, but should not silently introduce new business behavior.
- A small compatibility layer over existing WPF ViewModels is safer than
  rewriting scheduling behavior directly into WinUI pages.

## Success Criteria

- The same input data produces the same solver candidates, ranking, diagnostics,
  saved timetable data, manual edit conflicts, and export output as WPF.
- Existing WPF non-UI tests still pass after shared project movement or
  references are added.
- New WinUI build and smoke tests pass after each vertical migration slice.
- Mock data is no longer used in production scheduling pages.
- Saved timetable snapshots and manual cross links round-trip without data loss.
- Back navigation, discard warnings, cancel behavior, and validation dialogs
  behave like WPF.

## Migration Strategy

Prefer staged functional slices over a one-shot rewrite:

1. First make WinUI reference and run the proven shared behavior.
2. Then connect the shell to real app services.
3. Then replace mock pages with adapters over existing WPF ViewModels.
4. Finally rewrite only the WPF-specific controls and dialogs that cannot be
   reused directly in WinUI.

This keeps the solver, persistence, validation, and manual-edit policy stable
while the presentation layer changes.

## Page and Flow Mapping

| WPF source | WinUI target | Migration note |
| --- | --- | --- |
| `MainWindowViewModel` | `ShellPage`, `NavigationService`, app-level coordinator | Keep WPF navigation decisions, adapt them to WinUI routes and back stack. |
| `TimetableSelectionViewModel` | `SavedTimetablePage`, `TimetableViewerPage`, dashboard summaries | Use saved timetable records and previews from the real workspace. |
| `DataInputViewModel` professor category | `ProfessorManagementPage` | Bind professor CRUD, unavailable time editor, delete guards, and save state. |
| `DataInputViewModel` course category | `CourseManagementPage` | Bind course groups, section add/delete, fixed slots, rooms, block structures, and validation messages. |
| `DataInputViewModel` room category | `RoomManagementPage` | Bind room CRUD, lab/capacity/imported flags, delete guards. |
| `DataInputViewModel` solve/rules state | `SchedulingRulesPage`, `ReadinessIssuesPage`, `AutoScheduleSettingsPage` | Move lunch policy, cross groups, retake settings, HC/SC toggles, time limits, readiness errors. |
| `DataInputViewModel.SolveAsync` | `AutoScheduleProgressPage`, `AutoScheduleFailurePage`, `SolutionComparisonPage` | Preserve progress, cancel, diagnostics, and transition to ranked results. |
| `ResultsViewModel` | `SolutionComparisonPage`, `SolutionPreviewPage` | Bind solution cards, score details, grade/room/professor views, keep/edit actions. |
| `ManualEditViewModel` | `ManualEditPage`, `ValidationReportPage`, `ExportPage` | Highest-risk slice. Preserve move/swap/cross/staging/save/export/full validation behavior. |
| `WorkspaceService.ExportDatabase/ImportDatabase` | `BackupRestorePage` | Add real file picker flow only after core scheduling is stable. |
| WPF global exception handling | `App.xaml.cs`, WinUI dialogs | Preserve recoverable/fatal error messaging in WinUI. |
| No WPF equivalent | project, login, user, notice, help, shortcut pages | Keep as workflow shells or local-only views until explicit requirements exist. |

## Step-by-Step Plan

### 1. Capture the Functional Baseline

Actions:
- Run and record baseline commands:
  `dotnet test wpf\TimetableScheduler.Tests`
  and `dotnet test wpf\TimetableScheduler.Wpf.Tests`.
- Save representative baseline artifacts from WPF:
  imported Excel counts, generated top solution summaries, saved timetable JSON,
  manual edit validation output, and Excel export output.
- List all current WPF user flows and mark which WinUI route will own each flow.

Verify:
- Both WPF test suites pass or known failures are documented before migration.
- Baseline artifacts are checked into docs or stored in a reproducible test
  fixture location.
- Every WPF command/event has a target WinUI route or adapter owner.

### 2. Add Shared Project References to WinUI

Actions:
- Add references from `TimetableScheduler/TimetableScheduler.csproj` to the
  existing reusable WPF projects first:
  Domain, Data, Solver, Scoring, and ViewModel.
- Add required packages used by those projects only when transitive references
  are not enough.
- Do not move files physically until the WinUI app can compile against the
  existing shared code.
- Keep WPF UI project out of the WinUI project references.

Verify:
- `dotnet build TimetableScheduler\TimetableScheduler.sln` passes.
- `dotnet test wpf\TimetableScheduler.Tests` still passes.
- No scheduling, persistence, or ViewModel code is duplicated in WinUI.

### 3. Introduce WinUI App Services

Actions:
- Add a WinUI service registration path equivalent to
  `ServiceCollectionExtensions.AddTimetableScheduler`.
- In `App.xaml.cs`, create a root service provider, resolve the real workspace,
  solver service, and page ViewModels.
- Implement WinUI replacements for WPF-only services:
  file picker service, dialog service, app data directory resolver, and global
  exception handling.
- Keep `MockDataStore` available only for design-time or explicitly mock-only
  pages.

Verify:
- WinUI launches with a real `WorkspaceService`.
- Empty DB creation and existing DB loading work without touching mock data.
- Recoverable startup errors show a WinUI dialog instead of crashing.

### 4. Replace Shell-Level Mock Injection

Actions:
- Remove the unconditional `MockDataStore` assignment in `NavigationService`.
- Add a real route-to-ViewModel resolver.
- Add route parameters for selected saved timetable, selected solution, and
  manual-edit handoff state.
- Preserve WPF back behavior:
  unsaved data input warning, unsaved generated results warning, and manual edit
  discard confirmation.

Verify:
- Navigating through the WinUI sidebar does not overwrite real page
  `DataContext`.
- Back navigation calls the same guard logic that WPF uses.
- Routes fail with user-readable messages when a required handoff is missing.

### 5. Create Page Adapters Before Splitting ViewModels

Actions:
- Create thin WinUI page ViewModels/adapters that wrap the existing WPF
  ViewModels:
  course, professor, room, rules, readiness, solve settings, solve progress,
  solution list, saved timetable list, and manual edit.
- Avoid rewriting `DataInputViewModel` immediately; expose page-specific
  properties from it through adapters.
- Keep the existing ViewModel tests as the primary behavior guard.

Verify:
- Course, professor, room, rules, and solve settings pages all read from the
  same `WorkspaceService` instance.
- Editing data on one page is visible on related pages without reload bugs.
- No adapter mutates business data outside existing WorkspaceService methods.

### 6. Migrate Data Management Pages

Actions:
- Bind `CourseManagementPage` to real `CourseGroups`, section commands,
  fixed-time editor state, room options, professor options, and delete guards.
- Bind `ProfessorManagementPage` to professor CRUD and unavailable time editing.
- Bind `RoomManagementPage` to room CRUD, room metadata, and delete guards.
- Bind `SchedulingRulesPage` to cross groups, retake scenarios, lunch policy,
  HC/SC toggles, and block settings.
- Bind `ExcelImportPage` to `WorkspaceService.ImportFromXlsx` through WinUI file
  picker flow.
- Bind `ReadinessIssuesPage` to `TimetableDiagnostics` results instead of mock
  issues.

Verify:
- Add/edit/delete behavior matches WPF, including blocked deletes.
- Excel import produces the same course/professor/room counts as WPF.
- Input diagnostics show the same IDs and blocking messages as WPF.
- WPF ViewModel tests and WinUI build pass after this slice.

### 7. Migrate Auto Scheduling Flow

Actions:
- Bind `AutoScheduleSettingsPage` to total solutions, time limit, retake option,
  lunch policy, and soft-constraint toggles.
- Bind `AutoScheduleProgressPage` to `SolveAsync`, progress updates, cancel, and
  current solver status.
- Route infeasible or invalid-input cases to `AutoScheduleFailurePage` with the
  exact WPF diagnostic messages.
- Route successful ranked results to `SolutionComparisonPage`.

Verify:
- Cancel returns `CANCELLED` and leaves no stale progress state.
- Invalid input, generation errors, infeasible results, unknown status, and
  successful results match WPF messages and transitions.
- Ranked solution count and order match WPF for the same baseline input.

### 8. Migrate Solution Preview and Save Flow

Actions:
- Bind `SolutionComparisonPage` to `ResultsViewModel.SolutionCards`.
- Bind solution details, score, density preview, grade/room/professor tabs, and
  selected solution state.
- Bind keep/save behavior to `WorkspaceService.SaveTimetable`.
- Bind `SolutionPreviewPage` and `TimetableViewerPage` to real timetable grid
  view models.

Verify:
- Selecting a solution renders the same unified, grade, room, and professor
  views as WPF.
- Keeping a solution creates a saved timetable with snapshot JSON,
  lunch periods, and assignments.
- Saved timetable list updates immediately after saving.

### 9. Port Timetable Rendering Controls

Actions:
- Reuse `UnifiedTimetableViewModel`, `TimetableGridViewModel`, `SlotCellViewModel`,
  and `CellAssignment` unchanged where possible.
- Rewrite WPF controls as WinUI controls:
  unified timetable, grade timetable, grade legend, time slot picker, fixed slot
  editor, and checklist picker.
- Replace WPF-only APIs:
  `Adorner`, WPF drag/drop data objects, WPF brushes, layout transforms,
  WPF `DependencyProperty` callbacks, `GridSplitter`, and WPF converters.
- Preserve visual semantics:
  row spans, night separator, grade colors, school-fixed markers, selected cell,
  violation badges, cross connectors, hover badges, drag preview, and zoom.

Verify:
- Existing WPF control tests are ported or replaced with WinUI control tests.
- Manual inspection confirms no blank timetable, broken row spans, or missing
  cross connector overlays.
- Baseline saved timetable renders with the same class grouping and labels.

### 10. Migrate Manual Edit

Actions:
- Bind `ManualEditPage` to the real `ManualEditViewModel`.
- Reconnect selection, move, drag-drop move, swap, cross creation/replacement,
  staged block storage, manual block creation, room changes, co-teaching changes,
  delete, undo, redo, reset, and clear selection.
- Implement WinUI `IConflictDialogService` for discard confirmation, move
  warnings, validation report display, and save blocking messages.
- Keep saved manual cross link restore/suppress behavior unchanged.
- Use the existing `BuildConstraintEditContext` handoff when moving from manual
  edit back to data constraints.

Verify:
- Manual move validation returns the same blocking reasons and warnings as WPF.
- Swap and cross flows preserve assignment IDs and manual cross link rows.
- Staged blocks, manual blocks, whole-course delete, undo/redo/reset, and save
  match WPF tests.
- Full validation blocks save for the same conditions as WPF.

### 11. Migrate Export, Backup, and Restore

Actions:
- Bind `ExportPage` and manual export buttons to `FormattedTimetableExporter`
  and existing export naming behavior.
- Bind `BackupRestorePage` to `WorkspaceService.ExportDatabase` and
  `ImportDatabase`.
- Use WinUI file pickers and show clear success/failure dialogs.

Verify:
- Excel export from WinUI matches WPF output structure and key cell values.
- Backup file can be restored and reloads all courses, rooms, professors, rules,
  saved timetables, manual cross links, and schedule policy.

### 12. Handle WinUI-Only Workflow Pages

Actions:
- Keep project, login, user, notice, help, keyboard shortcut, approval, semester,
  and app settings pages from changing scheduling behavior until requirements are
  explicit.
- Connect dashboard and project pages only to real read-only summaries that come
  from `WorkspaceService`.
- If a page is only a placeholder, show truthful empty or unavailable state
  rather than fake operational data.

Verify:
- No WinUI-only page writes scheduling data unless it maps to an existing WPF
  operation.
- Users can navigate through the designer shell without reaching mock scheduling
  data or dead buttons in the core workflow.

### 13. Remove or Isolate Mock Data

Actions:
- Remove mock data from production routes once their real bindings exist.
- Keep mock factories only for design-time previews or test fixtures if needed.
- Add build-time or runtime checks so core scheduling pages cannot accidentally
  bind to `MockDataStore`.

Verify:
- Searching for `MockDataStore` shows no production scheduling page dependency.
- The app still builds and designer-only pages have safe fallback states.

### 14. Final Regression Pass

Actions:
- Run all shared tests:
  `dotnet test wpf\TimetableScheduler.Tests`.
- Run UI-adjacent tests:
  existing WPF tests until replaced, then WinUI equivalents.
- Run `dotnet build TimetableScheduler\TimetableScheduler.sln`.
- Manually test the golden path:
  import Excel, edit data, solve, compare solutions, save, reopen saved
  timetable, manual edit, validate, export, backup, restore.

Verify:
- Functional outputs match the baseline artifacts from Step 1.
- There are no mock-data dependencies in migrated workflow pages.
- No data is lost when opening an old WPF-created DB in the WinUI app.

## High-Risk Areas

- Manual edit is the largest risk because WPF relies on custom controls, drag
  behavior, conflict overlays, cross links, staged blocks, undo/redo, and save
  validation.
- Saved timetable snapshots are high risk because they protect existing saved
  results from later input edits.
- Session editing is high risk because saved timetable edits must not mutate the
  global DB until save.
- Cross and retake constraints are high risk because they affect both generation
  and manual validation.
- Excel import/export is high risk because users will notice small format or
  round-trip differences immediately.
- WinUI route split is high risk because the WPF data input page is now spread
  across several designer pages.

## Testing Matrix

| Area | Required checks |
| --- | --- |
| Build | WinUI solution builds after every slice. |
| Domain/Solver/Data | Existing `TimetableScheduler.Tests` stays green. |
| ViewModel behavior | Existing ViewModel tests stay green or move unchanged to the new solution. |
| Timetable rendering | Unified, grade, room, professor, row-span, night separator, and zoom checks. |
| Manual edit | Move, swap, cross, staged block, manual block, delete, undo, redo, reset, save, validation. |
| Persistence | DB migration, saved timetable snapshot, manual cross links, schedule policy, backup/restore. |
| Import/export | Excel import counts and formatted export output. |
| Navigation | Back guards, route parameters, missing handoff errors, cancel/finish transitions. |

## Rollback Strategy

- Keep WPF source untouched until WinUI reaches parity.
- Use small commits per migration slice.
- If a WinUI page fails, keep the designer page visible but disable the real
  action with a clear message until the corresponding slice is fixed.
- If shared project movement causes regressions, revert physical movement and
  keep project references to the WPF shared projects temporarily.

## Definition of Done

- WinUI is the runnable app for the complete WPF scheduling workflow.
- The WPF app is no longer required for normal scheduling, saving, manual edit,
  validation, export, backup, or restore.
- All functional baselines from Step 1 match or have an explicitly approved
  difference.
- Tests and manual golden-path verification pass.
- Any remaining WinUI-only shell page has a documented status and does not fake
  scheduling behavior.
