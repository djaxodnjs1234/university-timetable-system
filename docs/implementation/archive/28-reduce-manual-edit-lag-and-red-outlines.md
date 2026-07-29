# Reduce Manual Edit Lag And Red Outlines

## Assumptions
- The visible lag is mostly caused by repeated full UI refreshes during manual edit interactions.
- Red rectangles refer to conflict/blocking outlines drawn directly around timetable course cells.
- Conflict data can remain in the validation panel, but occupied course cards should not draw red borders.

## Plan
1. Coalesce manual edit page refreshes.
   - Verify: repeated property/grid events schedule one UI refresh instead of running full refresh immediately.
2. Avoid unnecessary scope/list rebuilds during ordinary unified-grid editing.
   - Verify: the currently visible grid still updates, but hidden breakdown scope lists are not rebuilt on every change.
3. Remove red outlines from occupied course cards and conflict connector paths.
   - Verify: course cells keep normal/selected styling without red borders; empty blocked placement cells may still show status.
4. Build and test the solution.
   - Verify: `dotnet build TimetableScheduler/TimetableScheduler.sln` and `dotnet test TimetableScheduler/TimetableScheduler.sln` complete.
5. Archive this plan.
   - Verify: move this file to `docs/implementation/archive/`.
