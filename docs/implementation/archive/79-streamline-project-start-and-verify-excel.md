# Streamline Project Start and Verify Excel Import

1. Make each project-start card navigate immediately from a `선택하기` button.
   - Verify: blank, duplicate, and Excel buttons open setup without a second Next action.
2. Move duplicate-source selection to setup and populate it from all persisted projects.
   - Verify: projects created in the database appear with their term details and the selected source drives the clone summary and operation.
3. Add an end-to-end XLSX import regression test for a newly created project.
   - Verify: courses, professors, rooms, references, and imported-room state persist only in the new project.
4. Build and run the full test suite.
   - Verify: the WinUI project builds without warnings or errors and all automated tests pass.
5. Archive this plan.
   - Verify: the completed plan is stored in `docs/implementation/archive/`.
