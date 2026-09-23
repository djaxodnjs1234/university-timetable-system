# Rebuild Home as Semester Timetable List

1. Replace the existing dashboard with a focused timetable-list layout.
   - Verify: the home page contains only the page header, a new-timetable action, grouped timetable rows, and an empty state.
2. Load saved timetables from every project and group them by academic year and semester.
   - Verify: each saved timetable appears under its owning project's term and retains the project identity needed for opening it.
3. Connect existing and new timetable actions to manual editing.
   - Verify: an existing timetable switches to its owning project before editing, while the new action opens an empty manual timetable in the active project.
4. Build and test the solution.
   - Verify: the WinUI project builds without warnings or errors and the automated test suite passes.
5. Archive this plan.
   - Verify: the completed plan is stored in `docs/implementation/archive/`.
