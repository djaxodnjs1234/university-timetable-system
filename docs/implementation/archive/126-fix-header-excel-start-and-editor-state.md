# Fix Header, Excel Start, and Editor State

1. Inspect the shared header layout and reduce only excess vertical spacing.
   - Verify: navigation, breadcrumb, and workflow indicators remain visible.
2. Trace the Excel project-start request from method selection through import preview and apply.
   - Verify: the selected file reaches the new project and is applied through the existing transaction path.
3. Bind undo/redo enabled state to command availability.
   - Verify: unavailable actions are visibly disabled without changing edit behavior.
4. Restore default-name updates when the academic year or term changes before a user edits the name.
   - Verify: a user-entered name is never overwritten.
5. Run focused tests and WinUI x64 Debug build.
   - Verify: all tests pass and the build has zero errors and warnings.
