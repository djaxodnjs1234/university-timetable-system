# Align WinUI workflow with WPF and database-backed state

## Scope

Audit the WinUI workflow from the home dashboard through progress, condition input, automatic scheduling settings, and manual editing. Use the WPF implementation as the behavioral reference while keeping WinUI as the target UI. Remove mock or hard-coded display values, bind visible state to the existing database/application context, and remove automatic-scheduling inputs that are not supported by the current domain model.

## Steps and verification

1. Map the WinUI navigation path and compare each target page with its WPF counterpart. Verify every visible value and action has an identified database/domain source or is explicitly a user input.
2. Fix the progress and home-flow state so navigation carries the selected project and generated timetable without mock fallback values. Verify through code inspection and focused tests/build.
3. Align condition-input and automatic-scheduling settings with WPF behavior and the current scheduler contract. Verify unsupported controls are removed and supported values are persisted/consumed.
4. Align manual editing behavior with WPF, including loading, editing, validation, and persistence. Verify no edit path writes only to in-memory/mock state.
5. Build and run the available tests, inspect remaining mock/hard-coded references in the target pages, and archive this plan after all checks pass.
