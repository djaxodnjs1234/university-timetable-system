# Implement New Project Entry Methods

1. Inspect the new-project method page, navigation, project repository APIs, and Excel import flow.
   - Verify: the intended destination and required persisted data for each of the three options are identified.
2. Implement a fresh project creation flow and an existing-project copy flow.
   - Verify: each creates a selectable project without changing the source project's data.
3. Connect the Excel-start option to a newly created project and the existing import workflow.
   - Verify: imported data is stored under the new project rather than the active source project.
4. Add focused tests and run the application build and test suite.
   - Verify: project creation, cloning, and import entry paths remain functional.
5. Archive this plan.
   - Verify: the completed plan is stored in `docs/implementation/archive/`.
