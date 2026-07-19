# WinUI Timetable Rendering Implementation Plan

## Objective

Continue the WPF-to-WinUI migration with Step 9: replace the mock timetable
preview surface in migrated WinUI workflow pages with a real timetable renderer
backed by existing WPF timetable grid view models.

## Scope

Included:
- Add a WinUI timetable grid control that renders real assignments from
  `UnifiedTimetableViewModel` / `TimetableGridViewModel` data.
- Use the real grid in solution preview and saved timetable viewer flows.
- Connect `TimetableViewerPage` to the selected saved timetable record.
- Preserve read-only rendering semantics first: day/period layout, row spans,
  course title, professor, rooms, and empty state.

Not included:
- Manual edit drag/drop, swap, cross creation, staged blocks, overlays, and
  force move dialogs. Those belong to Step 10.
- Pixel-perfect replacement for every WPF visual marker. This slice should
  establish functional real rendering and a safe bridge for later polish.

## Steps

1. Inspect WPF timetable grid models and current WinUI mock control.
   Verify: identify the minimal stable properties needed for read-only rendering.
   Status: Done. `TimetableGridViewModel`, `SlotCellViewModel`, and
   `CellAssignment` provide the stable read-only surface.

2. Add a WinUI real timetable grid control.
   Verify: it accepts a `TimetableGridViewModel`, builds columns/rows, and renders
   assignment cards without mock data.
   Status: Done. Added `TimetableScheduler.Controls.RealTimetableGrid`.

3. Replace mock grids on solution preview and timetable viewer pages.
   Verify: selected generated solution and selected saved timetable render real
   assignment content.
   Status: Done. `SolutionPreviewPage`, `SavedTimetablePage`, and
   `TimetableViewerPage` now use the real grid control.

4. Keep saved timetable list behavior intact.
   Verify: selecting a saved timetable updates the viewer source and does not
   mutate workspace data.
   Status: Done. Saved timetable rendering resolves the saved snapshot for display
   and falls back to the current workspace only for old records without a valid
   snapshot.

5. Build and test.
   Verify: `dotnet build TimetableScheduler\TimetableScheduler.csproj` passes,
   and existing WPF test failures are documented without archiving this plan.
   Status: Done with known baseline test failures. WinUI build passes; WPF tests
   still fail in pre-existing manual-edit and WPF render assertions.

## Implementation Notes

- `RealTimetableGrid` is intentionally read-only and does not own scheduling
  calculations. It renders an already-built `TimetableGridViewModel`.
- `SchedulerDisplayText.ResolveSavedSnapshot` mirrors the WPF saved snapshot
  resolver because the WPF resolver is internal to the ViewModel project.
- `TimetableViewerPage` disables the manual edit entry point until Step 10 ports
  the real manual-edit behavior. Validation report and export buttons still route
  to their existing pages.

## Verification

- Passed: `dotnet build TimetableScheduler\TimetableScheduler.csproj`
  - 0 warnings, 0 errors.
- Failed, existing baseline: `dotnet test wpf\TimetableScheduler.Wpf.Tests\TimetableScheduler.Wpf.Tests.csproj`
  - 1 failed, 45 passed.
  - Failing test: `ResultsViewTests.TimetableGridChip_ShowsCourseTypeProfessorAndRoomAfterRender`.
- Failed, existing baseline: `dotnet test wpf\TimetableScheduler.Tests\TimetableScheduler.Tests.csproj`
  - 75 failed, 701 passed.
  - Failures are concentrated in `ManualEditViewModelTests`,
    `MainWindowViewModelTests`, and `CodexUnsavedBackWarningTests`.

## Follow-Up Risk Before Step 10

- Manual edit cannot be safely enabled in WinUI until the WPF manual-edit
  behavior and the current failing manual-edit tests are reconciled.
- Current WinUI read-only grid renders one combined card per occupied cell/run.
  If parity requires exact WPF overlays for Cross links, move candidates, or
  conflict markers, those should be handled as Step 10 sub-slices.

## Questions to Ask If Encountered

- If the WinUI designer expects interactive manual-edit behavior in this step.
- If real cross connector overlays are required before read-only timetable
  rendering is accepted.
- If saved timetable previews must support grade/room/professor tabs immediately.
