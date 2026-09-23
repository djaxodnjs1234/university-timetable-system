# Remove Approval Feature

1. Identify Approval-only pages, routes, session state, navigation, commands, and resources.  
   Verify: no Approval execution reference remains after removal.
2. Remove only the Approval implementation and its entry points while retaining timetable, history, and export features.  
   Verify: the application project builds.
3. Run the existing data test suite.  
   Verify: no existing test is removed, skipped, or fails.
