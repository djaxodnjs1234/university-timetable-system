# Sidebar Data Visibility and Navigation Sizing

1. Restrict the sidebar scheduling-data section to the active project's saved-timetable list route.
   - Verify: source contract tests cover hidden state on every other route.
2. Increase only the requested navigation controls and remove sidebar frame padding and breadcrumb button edges.
   - Verify: source contract tests assert the requested dimensions and flat styling.
3. Run focused regression tests and build the WinUI application.
   - Verify: targeted test suites pass and the application project builds successfully.
