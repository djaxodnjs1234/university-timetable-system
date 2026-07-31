# Fix manual edit page entry crash

1. Inspect the WinUI manual edit page constructor, navigation entry, and first timetable render.
   - Verify: identify code that can throw before the page becomes visible.
2. Add entry-time guards and defer nonessential side-panel rendering.
   - Verify: manual edit can navigate even if a side panel or validation display fails.
3. Build the WinUI solution.
   - Verify: `dotnet build TimetableScheduler/TimetableScheduler.sln` succeeds.
4. Archive this plan.
   - Verify: move this file to `docs/implementation/archive/`.
