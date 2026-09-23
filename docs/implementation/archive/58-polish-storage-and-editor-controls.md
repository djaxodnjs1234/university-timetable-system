# Polish Storage And Editor Controls

1. Move the selected-block storage action into the block storage view and remove explicit clear-selection buttons.
   Verify: staging is available from the storage view and selection still clears through existing direct interactions.
2. Put team-teaching and shared-room inputs behind an expandable advanced section.
   Verify: the editor opens with those inputs hidden and reveals them on request.
3. Reset editor fields when neither a timetable block nor a stored block is selected.
   Verify: clearing either selection leaves the editor empty and ready for a new block.
4. Build and run the application smoke test.
   Verify: the solution builds and the WinUI app starts successfully.

## Verification

- `dotnet build TimetableScheduler/TimetableScheduler.sln --no-restore`
- `dotnet test TimetableScheduler/TimetableScheduler.sln --no-build --no-restore`
- `./scripts/run-startup-smoke-test.ps1`
