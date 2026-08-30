# Deep Clone Saved Timetable Validation

1. Trace saved-timetable duplication, selection, and validation-report navigation.
   - Verify: the duplicate receives a distinct persisted identity and is selected after cloning.
2. Correct any shallow references in cloned timetable records or selected-state handling.
   - Verify: validation from the duplicate opens and validates the duplicate, not its source.
3. Add a regression test and run tests plus the WinUI x64 Debug build.
   - Verify: tests pass and the build has no warnings or errors.
