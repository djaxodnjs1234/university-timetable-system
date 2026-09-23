# Finalize Approval Navigation

1. Compare registered routes, Sidebar tags, page navigation calls, and the export entry point.  
   Verify: Approval references are absent and all Sidebar tags resolve through the registry.
2. Restore only the explicit Export entry from a selected timetable and preserve the progress-to-preview flow.  
   Verify: the selected timetable remains the export context.
3. Add focused registry and navigation-metadata regression tests, then run the existing data tests.  
   Verify: all tests pass without skips.
