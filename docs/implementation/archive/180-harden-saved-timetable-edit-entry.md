# Harden Saved Timetable Edit Entry

1. Trace the viewer edit action through saved-record resolution, manual-session initialization, and navigation.  
   Verify: identify uncaught initialization or stale-record paths.
2. Resolve the selected timetable from the current workspace immediately before editing and handle failures locally.  
   Verify: a deleted/stale record cannot initialize manual edit, and the viewer stays usable after failure.
3. Add focused regression coverage for successful and unavailable saved-timetable edit entry.  
   Verify: the action selects the live record and does not navigate after an initialization failure.
4. Build, run relevant tests, and archive the plan.  
   Verify: build/test results are recorded.
