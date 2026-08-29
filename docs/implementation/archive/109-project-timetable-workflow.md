# Project and Timetable Workflow

1. Inspect startup, project selection, timetable list, creation, and workflow route transitions. Verify: each transition uses the selected project and saved timetable IDs.
2. Add a shared route-based workflow step header and connect only workflow pages. Verify: general pages hide it and all four steps map correctly.
3. Reconnect project and timetable workflow transitions without changing solver, validation, or persistence rules. Verify: generation completion waits for an explicit next action.
4. Add navigation/service regression coverage and run the existing test suite plus the WinUI build. Verify: all tests pass and the app compiles without warnings.
