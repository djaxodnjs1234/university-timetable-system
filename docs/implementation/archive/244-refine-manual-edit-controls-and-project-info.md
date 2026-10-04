# Refine Manual Edit Controls and Project Info

1. Replace editable text fields for section count, grade, weekly hours, and block structure with selection-only dropdowns. Verify: the four controls cannot accept typed values and still preserve current selections.
2. Replace free-form co-teaching professor and shared-room strings with add-input rows and removable item lists while keeping their existing persisted string representation. Verify: loaded values render as rows and add/remove operations update the saved value.
3. Make validation accordions mutually exclusive. Verify: opening one closes the previously expanded item and keeps the corresponding selection behavior.
4. Add a 100% zoom reset and room-scoped timetable view to manual editing. Verify: reset returns to 100%; room mode uses the existing room breakdown views and selector.
5. Remove Project ID from the project information screen. Verify: project name, year, semester, department, and creation date remain available.
6. Build the Windows app and run the full test suite, then archive this plan. Verify: app build succeeds and all tests pass.
