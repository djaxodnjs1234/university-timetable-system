# Show Drag Candidate Overlays Immediately

1. Preserve the drag-time render deferral that prevents grid rebuild lag.
   Verify: dragging still does not rebuild the timetable for every pointer movement.
2. Draw the already-computed move states as a lightweight overlay as soon as an internal block drag begins.
   Verify: valid cells are green and invalid cells are red before hovering a target cell.
3. Remove the candidate overlay on drop, cancellation, and external drag completion.
   Verify: no drag preview marks remain after the operation.
4. Build and run the application smoke test.
   Verify: the solution builds and the WinUI app starts successfully.

## Verification

- `dotnet build TimetableScheduler/TimetableScheduler.sln --no-restore`
- `dotnet test TimetableScheduler/TimetableScheduler.sln --no-build --no-restore`
- `./scripts/run-startup-smoke-test.ps1`
