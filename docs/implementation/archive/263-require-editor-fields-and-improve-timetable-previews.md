# Require Manual Block Fields and Improve Timetable Previews

1. Require every non-advanced field before enabling or executing new block creation; verify empty and complete input states.
2. Keep the course-name field disabled and muted while editing an existing block; verify create mode remains editable.
3. Hide unused timetable columns in saved timetable previews and show finalized status plus a finalized timetable preview in the project list.
4. Apply rounded corners to all block-inspector input controls.
5. Build the WinUI app to verify the changes compile, then archive this plan.

## Verification

- `dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64 --no-restore` succeeded with 0 warnings and 0 errors.
- `git diff --check` passed; Git reported existing line-ending normalization warnings only.
