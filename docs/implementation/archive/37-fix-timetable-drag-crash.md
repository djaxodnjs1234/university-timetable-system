# Fix timetable drag crash

1. Inspect WinUI timetable drag start/over/drop/end paths for exception leaks.
   - Verify: identify likely crash path for internal timetable drags.
2. Patch the drag lifecycle so internal timetable drags cannot throw out of WinUI events.
   - Verify: event handlers catch/report and cleanup remains stable.
3. Build and archive this plan.
   - Verify: `dotnet build TimetableScheduler/TimetableScheduler.sln` succeeds.

Verification:
- `dotnet build TimetableScheduler/TimetableScheduler.sln` succeeded with 0 warnings and 0 errors.
