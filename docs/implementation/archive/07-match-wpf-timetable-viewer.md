# Match WPF Timetable Viewer

## Goal

Make the WinUI timetable viewer match the WPF timetable screen as closely as possible, including visual density, at-a-glance readability, zoom/resize behavior, and feature-level mapping.

## Steps

1. Inspect the WPF timetable screen and related view models.
   - Verify: list the timetable control features and visual states used by WPF.
2. Capture or generate a reference screenshot of the WPF timetable screen when possible.
   - Verify: save a screenshot artifact or document why GUI capture is unavailable.
3. Compare WPF behavior to the current WinUI timetable viewer.
   - Verify: identify gaps for layout, zoom/size, labels, selection, conflict markers, and actions.
4. Implement the missing WinUI behavior with minimal scoped changes.
   - Verify: the WinUI timetable keeps the WPF row/column structure and exposes matching controls.
5. Build and run focused tests.
   - Verify: WinUI build succeeds and relevant timetable tests pass.
6. Archive this plan.
   - Verify: plan file is moved to `docs/implementation/archive/`.
