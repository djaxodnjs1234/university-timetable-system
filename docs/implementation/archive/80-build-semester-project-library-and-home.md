# Build Semester Project Library and Focused Home

1. Persist an academic year and semester for every project and expose the fields during project creation.
   - Verify: existing databases migrate safely, and blank, cloned, and Excel projects retain their selected term.
2. Rebuild the project list as fixed-size semester collections containing all saved timetables.
   - Verify: each semester card scrolls internally, includes projects without timetables, and exposes a new-project action.
3. Open a saved timetable in manual edit on double-click.
   - Verify: the owning project becomes active before the selected timetable is loaded.
4. Replace the duplicated timetable home with a focused current-project overview and next-action workflow.
   - Verify: only useful readiness, input summary, and project navigation actions remain.
5. Add migration and project-term tests, then build and run the full suite.
   - Verify: the solution builds without warnings or errors and all automated tests pass.
6. Archive this plan.
   - Verify: the completed plan is stored in `docs/implementation/archive/`.
