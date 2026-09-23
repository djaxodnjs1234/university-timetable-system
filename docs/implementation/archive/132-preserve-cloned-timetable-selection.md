# Preserve Cloned Timetable Selection

1. Reproduce the clone-to-viewer reload path and identify where the clone ID is lost.
   - Verify: the selected clone ID changes only when the workspace collection is reloaded.
2. Preserve a valid selected timetable identity across workspace reloads.
   - Verify: opening and validating a clone continues to target the clone after SQLite reload.
3. Add regression coverage and run the full test suite plus the WinUI x64 Debug build.
   - Verify: all tests pass and the build has no warnings or errors.
