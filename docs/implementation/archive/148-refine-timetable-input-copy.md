# Refine timetable and input-management copy and navigation

1. Update the saved timetable heading and current-project separator.
   - Verify: the heading says `전체 시간표` and the current-project label uses a colon.
2. Return to the saved timetable list after project information is saved.
   - Verify: successful save navigates to `AppRoute.SavedTimetable`.
3. Preserve timetable-creation state when going back from course, professor, or room management.
   - Verify: shell back uses ordinary back navigation for only those active-workflow routes.
4. Remove only the redundant course preview header content.
   - Verify: section count, basic information, and operation information remain.
5. Reduce professor availability cells to available/unavailable and remove the requested explanatory copy.
   - Verify: toggling is binary and the removed text is absent.
6. Run focused tests and build the WinUI application.
   - Verify: tests pass and the x64 build succeeds.

