# Preserve Finalized Collection Export State

1. Trace finalized-timetable collection state through Export navigation.
   - Verify: the collection context survives the route transition.
2. Keep the sidebar hidden and manual-edit action disabled for collection exports.
   - Verify: read-only restrictions remain active on Export.
3. Add a focused regression check and run tests plus the WinUI x64 Debug build.
   - Verify: tests pass and the build has no warnings or errors.
