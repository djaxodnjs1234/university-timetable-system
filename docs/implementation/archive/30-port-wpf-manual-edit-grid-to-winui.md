# Port WPF Manual Edit Grid To WinUI

## Goal
Make the WinUI manual edit timetable grid behave and look like the WPF manual edit grid, using the WPF implementation as the source of truth for readability, zooming, conflict visuals, red connector lines, team-teaching text sizing, overflow behavior, and multi-room display.

## Plan
1. Compare the WPF manual edit grid/control and view model with the current WinUI equivalents.
   - Verify: identify the WPF code paths that control zoom, cell sizing, text fitting, conflict labels, connectors, and assignment display.
2. Port the missing display behavior into the WinUI timetable grid and restore the WPF conflict visual data flow in the shared view model.
   - Verify: WinUI code contains corresponding logic for red conflict outlines/connectors, text sizing, overflow trimming, and multi-line assignment details.
3. Keep interaction behavior compatible with the existing WinUI manual edit page.
   - Verify: existing click, drag/drop, cross, swap, and selection event paths still compile.
4. Build and run available tests.
   - Verify: `dotnet build TimetableScheduler\TimetableScheduler.sln` succeeds; run relevant test command if available.
5. Archive this plan after verification.
   - Verify: move this file into `docs/implementation/archive/`.
