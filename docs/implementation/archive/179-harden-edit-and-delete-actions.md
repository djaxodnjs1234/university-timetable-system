# Harden Edit and Delete Actions

1. Inspect edit and delete handlers on project, timetable, course, professor, and room pages.  
   Verify: identify unhandled asynchronous paths and stale-selection behavior.
2. Guard destructive actions against duplicate execution and convert action failures into one clear local message.  
   Verify: each delete path catches preview, confirmation, command, and refresh failures.
3. Guard edit transitions so unavailable/stale selections do not execute invalid commands.  
   Verify: edit only runs for the current selected item and refreshes its detail state safely.
4. Build and run relevant regression tests, then archive the plan.  
   Verify: no compiler errors and test failures are recorded separately.
