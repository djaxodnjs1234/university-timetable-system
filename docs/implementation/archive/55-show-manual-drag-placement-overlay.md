# Show Manual Drag Placement Overlay

1. Inspect the manual timetable drag path and identify why the placement overlay is not shown while a block is dragged.
   Verify: distinguish the drag-hover visual from deferred full-grid renders.
2. Render a lightweight, full-block placement overlay directly on the timetable grid while dragging.
   Verify: the overlay follows the adjusted drop position, covers the block duration, and shows available/blocked feedback without rebuilding the grid.
3. Clean up the overlay on leave, drop, and cancellation.
   Verify: no overlay remains after the drag ends and normal drag/drop behavior remains unchanged.
4. Build and execute the startup smoke test.
   Verify: the WinUI app builds and starts successfully.

## Verification

- `dotnet build TimetableScheduler/TimetableScheduler.sln --no-restore`
- `./scripts/run-startup-smoke-test.ps1`
- `dotnet test TimetableScheduler/TimetableScheduler.sln --no-build --no-restore`
