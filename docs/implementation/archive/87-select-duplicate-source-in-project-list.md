# Select a Duplicate Source in the Project List

1. Route the duplicate-project method to the global project list in source-selection mode.
   - Verify: selecting `기존 프로젝트 복제` opens `전체 프로젝트` instead of project setup.
2. Add source selection and a next action to the project list.
   - Verify: a selected project is passed to the duplicate setup page only after `다음` is clicked.
3. Remove the duplicate source selector from the setup page.
   - Verify: project setup displays the selected source information without a second selection list.
4. Build, test, and archive the plan.
   - Verify: the solution builds cleanly and tests pass.
