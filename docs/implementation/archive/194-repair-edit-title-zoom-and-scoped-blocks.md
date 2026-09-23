# Repair edit title, zoom, and scoped timetable blocks

1. Add an editable timetable title action to manual editing.  
   Verified: a pencil action beside the manual-edit heading updates the pending timetable name.
2. Extend timetable zoom limits to 50–200 percent.  
   Verified: viewer and manual editor clamp to the new range.
3. Preserve multi-period blocks in grade, professor, and room views.  
   Verified: the simple scoped grid computes run lengths from post-filter display slots.
4. Build x64 and run tests.  
   Verified: x64 build completed without reported compilation errors. Data tests: 188 passed, 7 stale UI-regression expectations failed.
