# Add Saved Timetable Preview

## Goal
Show a compact timetable preview on the right side of the WinUI saved timetable list when the user selects a timetable.

## Steps
1. Inspect the saved timetable list and existing timetable preview rendering code.
   - Verify: identify the selection path and the reusable `RealTimetableGrid` rendering pattern.
2. Update the saved timetable list layout to include a right-side preview area.
   - Verify: the list remains selectable and the preview area has stable compact dimensions.
3. Render the selected saved timetable into the preview grid.
   - Verify: selection changes update the preview; empty states clear the preview.
4. Build and run focused tests.
   - Verify: WinUI solution builds and existing data tests pass.
