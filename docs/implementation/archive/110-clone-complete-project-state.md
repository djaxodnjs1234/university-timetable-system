# Clone Complete Project State

1. Inspect the existing project clone and project-scoped persistence tables. Verify: identify every record that must use a new global ID.
2. Extend the repository clone transaction to copy saved timetables, manual cross links, versions, activities, solver runs, candidates, assignments, and run logs. Verify: source and destination remain isolated.
3. Add a regression test for a project containing a saved timetable and its history. Verify: the clone contains independent equivalent records.
4. Run the test suite and WinUI build. Verify: no failures or warnings.
