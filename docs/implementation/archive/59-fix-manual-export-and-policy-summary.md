# Fix Manual Export and Policy Summary

1. Stop the manual editor's full-validation action from triggering report-page navigation.
   - Verify: the button remains bound to validation only and is absent from generic navigation routes.
2. Route manual-editor export through the export page after saving/selecting the timetable being edited.
   - Verify: the selected saved timetable ID matches the manual editor's saved ID before navigation.
3. Remove the four database-count metric cards from the scheduling-policy page and their unused code-behind updates.
   - Verify: the policy page retains only policy controls and current database scope text.
4. Build the WinUI solution and run the available automated tests.
   - Verify: build and tests complete without errors.
