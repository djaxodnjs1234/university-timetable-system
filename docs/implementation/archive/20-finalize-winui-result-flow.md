# Finalize WinUI Result Flow

1. Preserve selected candidate and selected saved timetable across navigation.
   - Verify: pages only choose a fallback when the stored selection no longer exists.
2. Simplify the candidate preview to supported actions and make save state explicit.
   - Verify: no unsupported preview toolbar controls remain and duplicate save is blocked.
3. Align saved timetable list/viewer and home CTAs with current workspace state.
   - Verify: the saved record remains selected and the current primary action reflects readiness/results.
4. Build Debug x64 then Release x64.
   - Verify: both configurations completed without warnings or errors.
