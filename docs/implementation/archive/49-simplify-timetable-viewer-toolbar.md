# Simplify Timetable Viewer Toolbar

## Goal
Make the WinUI timetable viewer toolbar more compact and consistent by shrinking the course search box, keeping it left-aligned, and removing the current-view status text.

## Steps
1. Inspect the timetable viewer toolbar and view-mode update code.
   - Verify: locate the course search box and `ViewerModeText` references.
2. Update the toolbar layout.
   - Verify: the course search box has a fixed compact width and no right-side "current view" text remains.
3. Remove unused status text updates from code-behind.
   - Verify: no `ViewerModeText` references remain.
4. Build and run focused tests.
   - Verify: WinUI solution builds and existing data tests pass.
