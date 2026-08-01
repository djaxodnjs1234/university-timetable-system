# Separate Block Storage And Editor

1. Split the manual-edit overlay into a block storage view and a block editor view.
   Verify: storage contains only stored-block selection, drag, and deletion actions.
2. Make selection information read-only and move block information editing controls into the block editor.
   Verify: professor, team-teaching, and room changes are only exposed in the editor.
3. Load the selected timetable or stored block into the editor and apply editor changes to the selected block.
   Verify: selecting a block pre-fills its course, professor, team-teaching, and rooms; applying preserves a valid assignment and undo history.
4. Build and run the application smoke test.
   Verify: solution builds and the WinUI app starts successfully.

## Verification

- `dotnet build TimetableScheduler/TimetableScheduler.sln --no-restore`
- `dotnet test TimetableScheduler/TimetableScheduler.sln --no-build --no-restore`
- `./scripts/run-startup-smoke-test.ps1`
