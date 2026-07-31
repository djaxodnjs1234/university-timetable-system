# Fix WinUI timetable zoom clipping

## Scope and assumptions

- Scope is the WinUI timetable rendering path under `TimetableScheduler/`.
- The `wpf/` folder is reference-only and must not be edited.
- The reported issue is that changing timetable size, especially around the displayed 90% zoom level, clips the right side of the timetable.

## Plan

1. Inspect the WinUI timetable grid sizing and page wrappers.
   - Verify: identify whether clipping comes from the shared timetable control or page-level nested scrolling.
2. Fix the shared timetable layout so zoomed content reports its full extent.
   - Verify: changing zoom recalculates a stable width and the horizontal scroll area remains available.
3. Remove or neutralize page-level nested scrolling where it conflicts with the shared control.
   - Verify: timetable viewer and manual edit still render through the same shared control behavior.
4. Run build/tests and archive this plan.
   - Verify: WinUI build and available tests pass, then move this file to `docs/implementation/archive/`.
