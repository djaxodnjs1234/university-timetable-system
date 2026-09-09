# Fix scheduling, validation, sidebar, and initial entry UI

1. Prevent the auto-schedule settings footer actions from being clipped.
   - Verify: the scrollable content has explicit bottom space after the action row.
2. Restrict the final validation report to the currently selected timetable.
   - Verify: tests confirm issues from other saved timetables are not exposed.
3. Refine sidebar category spacing and navigation button styling.
   - Verify: category groups have vertical separation and buttons stretch edge-to-edge with no shadow or corner radius.
4. Verify the first-entry navigation branches.
   - Verify: tests cover onboarding-first and completed-onboarding routes, and the solution builds successfully.

