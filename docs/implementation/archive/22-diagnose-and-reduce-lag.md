# Diagnose And Reduce App Lag

## Goal

Identify likely causes of app-wide lag and prepare a surgical optimization plan before implementation.

## Assumptions

- The reported lag is mostly user-visible UI lag in the WinUI app.
- The initial scope is diagnosis and planning, not broad refactoring.
- Any later implementation should preserve current screens and workflows.

## Success Criteria

- Find concrete performance risks in code paths that run during navigation, data loading, timetable rendering, or schedule generation.
- Prioritize fixes by expected user impact and change risk.
- Define verification checks for each planned change.

## Investigation Steps

1. Inspect startup and navigation paths.
   - Verify: Identify any eager page creation, repeated state rebuilds, or synchronous heavy work.
2. Inspect timetable rendering and manual-edit grids.
   - Verify: Identify expensive UI element generation, binding churn, or repeated full-grid refreshes.
3. Inspect data import, repository, and snapshot loading paths.
   - Verify: Identify blocking I/O or repeated database/file work on UI-facing paths.
4. Inspect solver and progress screens.
   - Verify: Identify CPU-heavy work that can block UI or report progress too frequently.
5. Convert findings into a phased optimization plan.
   - Verify: Each phase has a measurable check such as build, targeted test, timing log, or manual interaction scenario.

## Findings

Static inspection points to several likely lag sources. The most important pattern is
not one single slow line, but repeated full rebuilds that happen on navigation,
selection changes, and progress updates.

1. Startup performs synchronous data work before the first usable screen.
   - `SchedulerAppServices.Configure()` calls `AutoImportIfEmpty(...)` and then
     `RefreshInput()` during launch.
   - `WorkspaceService` construction calls `EnsureCreated()` and `Reload()`.
   - `Reload()` loads all active workspace rows and all saved timetables, then
     clears/adds every observable collection item.
   - Risk: large SQLite data or `.xlsx` auto-import can block app launch and make
     the shell feel frozen.

2. Input data screens rebuild too much.
   - `DataInputViewModel.OnNavigatedTo()` always rebuilds professor, course,
     room, and cross-manager collections.
   - The workspace `Changed` handler repeats the same four rebuilds for any
     workspace change.
   - Course/professor/room pages call `RefreshInput()` on navigation and then
     rebuild their own filtered list and detail panel.
   - Risk: navigation and save/edit actions can trigger duplicate full-list
     churn and many binding notifications.

3. List virtualization is probably weakened by outer `ScrollViewer` layouts.
   - Course, professor, room, saved-timetable, and solution-comparison pages wrap
     large `ListView` controls inside a page-level `ScrollViewer`.
   - Risk: the list can be measured with effectively unbounded height, causing
     many item containers to be created at once instead of virtualizing smoothly.

4. Timetable previews eagerly render too many grids.
   - `ResultsViewModel.RenderCurrent()` renders the unified grid plus every grade,
     room, and professor grid whenever the selected solution changes.
   - `TimetableSelectionViewModel.RenderViews()` does the same for a selected
     saved timetable.
   - `RealTimetableGrid.Render*()` clears all XAML children and recreates the
     entire visual tree every time the model rebuilds or zoom changes.
   - Risk: selecting a solution/timetable can create dozens of grids and hundreds
     or thousands of XAML elements.

5. Saved-timetable and solution lists do expensive row diagnostics repeatedly.
   - `SavedTimetableDisplayRow` resolves snapshot JSON and runs
     `ConflictDetector.Detect(...)` per row.
   - `SolutionDisplayRow` takes a scheduling snapshot and runs
     `ConflictDetector.Detect(...)` per solution row.
   - The list pages rebuild these rows on navigation and filter changes.
   - Risk: typing in search or changing a filter repeats conflict detection for
     all rows.

6. Back-navigation dirty checks serialize full snapshots.
   - `DataInputViewModel.HasBackBaselineChanges()` builds a fresh workspace
     snapshot and compares two `SnapshotKey(...)` JSON strings.
   - Risk: a simple back action can sort and serialize all courses, professors,
     rooms, cross groups, and retake scenarios.

7. Manual edit updates are broad and frequent.
   - `ManualEditPage.UpdatePage()` refreshes metrics, inspector fields, staging
     options, scope lists, and button styles for many property changes and grid
     rebuilds.
   - `ManualEditViewModel` can rebuild grade, room, and professor views in bulk.
   - Risk: each selection, drag, or edit can update more UI state than changed.

8. Solver progress is mostly safe but can still trigger extra UI work.
   - Solver execution is offloaded with `Task.Run(...)`.
   - Progress reports update multiple properties, and the progress page updates UI
     from property changes and a timer.
   - Risk: progress UI should be throttled and must not repeatedly call
     `SetGrid(...)` unless the preview actually changed.

## Proposed Work Plan

### Phase 0 - Measure Before Changing Behavior

Add lightweight timing logs around navigation and render hotspots.

- Measure `SchedulerAppServices.Configure`, `WorkspaceService.Reload`,
  `DataInputViewModel.OnNavigatedTo`, page `RefreshList` methods,
  `ResultsViewModel.RenderCurrent`, `TimetableSelectionViewModel.RenderViews`,
  `RealTimetableGrid.RenderSimple/RenderUnified`, and row diagnostics constructors.
- Verify: run the app with a representative DB and record slow paths over 50 ms.

### Phase 1 - Stop Duplicate Rebuilds On Navigation

Make input/view-model refresh idempotent and dirty-aware.

- Add a cheap workspace revision/version counter that increments on real data
  changes.
- Store the last rendered revision in `DataInputViewModel`; skip list rebuilds
  when revision and selected category state did not change.
- In course/professor/room pages, avoid calling `RefreshInput()` if the input
  view-model is already current.
- Verify: navigate between the three management pages repeatedly; list rebuild
  timing should drop to near zero when data is unchanged.

### Phase 2 - Restore List Virtualization

Remove or constrain page-level scroll layouts around large `ListView` controls.

- Replace the outer `ScrollViewer + StackPanel` pattern on large-list pages with
  a root `Grid` that gives the list a finite height.
- Keep detail panels scrollable, but let the list own its own scrolling.
- Verify: with hundreds of courses/professors/rooms/saved timetables, initial
  page entry should create only visible list containers and scroll smoothly.

### Phase 3 - Lazy Render Timetable Views

Render only the visible timetable grid first.

- In results and saved-timetable selection, render the unified preview
  immediately.
- Build grade/room/professor grids only when the user switches to that scope, and
  cache by selected solution/timetable id plus scope key.
- Avoid calling `RealTimetableGrid.SetGrid(...)` if the same model/title is
  already attached.
- Verify: selecting a saved timetable or solution should render one grid first;
  switching scopes should render only the requested scope.

### Phase 4 - Cache Expensive Diagnostics

Memoize diagnostics used by list rows.

- Cache saved-timetable snapshot resolution and conflict counts by timetable id,
  updated timestamp, assignment count, and snapshot hash.
- Cache solution conflict counts by solution identity and workspace revision.
- Reuse the current scheduling snapshot once per page `Apply()` instead of once
  per row.
- Verify: typing in saved-timetable and solution search boxes should not rerun
  conflict detection for unchanged rows.

### Phase 5 - Replace Full Snapshot JSON Dirty Checks

Track dirty state incrementally for input pages.

- When entering edit/session mode, store a baseline revision or compact hash.
- Mark dirty on actual edit commands instead of serializing the whole snapshot
  during back navigation.
- Keep a fallback deep comparison only for rare uncertain paths.
- Verify: back warning remains correct, and back-click latency is not tied to
  total data size.

### Phase 6 - Reduce Manual Edit UI Churn

Throttle and narrow manual-edit UI updates.

- Split `UpdatePage()` into smaller update methods keyed by property name.
- Avoid resetting combo box `ItemsSource` when the same option list is already
  present.
- Rebuild scope lists only after the underlying grid collection changes, not on
  every property change.
- Verify: selecting and dragging timetable cells should update inspector text
  without rebuilding all combo boxes and scope lists.

### Phase 7 - Defer Or Batch Blocking Persistence

Reduce synchronous DB churn where safe.

- Avoid `SaveAll(Snapshot())` for every tiny edit when multiple fields are being
  applied together.
- Prefer explicit save/commit points or batch operations for grouped edits.
- Keep immediate persistence for destructive single actions if required by the
  current workflow.
- Verify: editing a course group or room does not issue repeated full-table
  delete/insert cycles for one logical operation.

### Verification Checklist

- `dotnet build TimetableScheduler/TimetableScheduler.sln`
- Manual app smoke test:
  - Launch with existing DB.
  - Navigate Home -> Course -> Professor -> Room -> Saved Timetable.
  - Search/filter saved timetables and solutions.
  - Select a solution/timetable preview.
  - Open manual edit and select/drag several cells.
- Compare timing logs before and after each phase.

## Implemented In This Pass

- Added a `WorkspaceService.Revision` counter and used it to skip unchanged
  `DataInputViewModel` rebuilds.
- Added same-query/same-revision list refresh guards on course, professor, and
  room management pages.
- Constrained large WinUI `ListView` controls with finite heights so their own
  scrolling and virtualization can work.
- Stopped results and saved-timetable selection view-models from eagerly building
  grade, room, and professor breakdown grids when only the unified preview is
  shown.
- Avoided duplicate `RealTimetableGrid.SetGrid(...)` renders for the same model
  and title.
- Reused solution snapshots and cached saved-timetable/solution display rows to
  reduce repeated conflict diagnostics.
- Added a revision short-circuit before the expensive full-snapshot JSON dirty
  check.
- Made manual-edit breakdown grids render lazily when a breakdown view is
  selected instead of during every unified grid render.

## Verification Result

- `dotnet build TimetableScheduler/TimetableScheduler.sln` passed with 0 warnings
  and 0 errors.
- `dotnet test TimetableScheduler/TimetableScheduler.sln` completed successfully;
  the solution currently has no separate test output beyond restore/up-to-date
  checks.
