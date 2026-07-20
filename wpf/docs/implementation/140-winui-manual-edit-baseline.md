# WinUI Manual Edit Baseline Plan

## Objective

Prepare Step 10 of the WPF-to-WinUI migration by stabilizing the existing
manual-edit behavior baseline before enabling WinUI manual-edit interactions.

## Scope

Included:
- Categorize the current WPF manual-edit test failures into behavioral groups.
- Identify the smallest shared-code corrections needed before WinUI can safely
  bind to `ManualEditViewModel`.
- Keep WinUI manual-edit entry points disabled until the baseline is coherent.
- Document all remaining failures and WinUI porting risks.

Not included:
- Full WinUI drag/drop, swap, cross overlay, and dialog parity in this slice.
- Rewriting `ManualEditViewModel` behavior for WinUI only.
- Changing solver or persistence semantics unrelated to manual edit.

## Steps

1. Inspect the failing WPF tests and `ManualEditViewModel` hot paths.
   Verify: failures are grouped by move validation, room change, swap, cross,
   conflict display, saved snapshot, and navigation handoff.

2. Fix only shared baseline issues that have broad failure impact.
   Verify: targeted WPF tests for the affected group improve without introducing
   new failures in unrelated groups.

3. Add the first WinUI manual-edit binding slice only if the WPF baseline is
   safe enough.
   Verify: WinUI build passes and the manual-edit page stays read-only or
   clearly disabled for interactions not yet ported.

4. Re-run verification.
   Verify: `dotnet build TimetableScheduler\TimetableScheduler.csproj` passes,
   and WPF test status is recorded.

## Current Known Baseline

- `dotnet test wpf\TimetableScheduler.Wpf.Tests\TimetableScheduler.Wpf.Tests.csproj`
  currently has 1 failing WPF render assertion.
- `dotnet test wpf\TimetableScheduler.Tests\TimetableScheduler.Tests.csproj`
  currently has 75 failing tests, concentrated in manual edit behavior and
  related navigation/session handoff behavior.
- Archived plans `94-wpf-lunch-policy-constraints.md`,
  `97-manual-edit-overlay-cross-flexibility.md`, and
  `99-cross-mixed-block-rendering-and-validation-summary.md` define the latest
  accepted WPF manual-edit policy: manual moves, room changes, Cross, swap, and
  fixed-course moves may create professor/room/fixed/unavailable violations;
  the edit should remain possible and strict save/export validation should show
  the violations.
- Legacy tests still assert older hard-block behavior. Do not port those
  expectations to WinUI unless the product policy is explicitly changed.

## Progress

- Restored soft move warnings for Monday first period and Friday afternoon.
- Reverted stricter hard-block experiments for room changes, Cross conflicts,
  and unequal-duration Cross/swap so the baseline matches the documented manual
  freedom policy.
- Added WinUI `ManualEditPage` first binding slice:
  - `SchedulerAppContext` exposes `ManualEditViewModel` and manual-edit entry
    methods for selected generated solutions and saved timetables.
  - `SolutionPreviewPage` and `TimetableViewerPage` can navigate into manual
    editing with a real loaded timetable.
  - `ManualEditPage` now renders `ManualEditViewModel.Grid` through
    `RealTimetableGrid`, wires safe commands for undo, redo, reset, clear
    selection, room-info toggle, and full validation, and keeps high-risk edit
    actions disabled until interaction parity is implemented.
  - `RealTimetableGrid` accepts both read-only `TimetableGridViewModel` and
    manual-edit `UnifiedTimetableViewModel`.

## Verification Result

- `dotnet build TimetableScheduler\TimetableScheduler.csproj`: passed with 0
  warnings and 0 errors.
- `dotnet test wpf\TimetableScheduler.Tests\TimetableScheduler.Tests.csproj
  --filter FullyQualifiedName~ManualEditFreedomTests`: 28 passed, 0 failed.
- A full core suite was not used as a completion gate for this slice because
  the current branch still contains documented legacy failures that assert the
  superseded hard-block manual-edit policy.

## Stop/Ask Conditions

- Ask before changing accepted manual-edit policy, such as allowing force moves
  into hard-blocked targets or relaxing Cross conflict rules.
- Ask before removing designer WinUI controls that might be intentional visual
  requirements.
- Ask before replacing existing WPF ViewModel behavior with WinUI-only behavior.
