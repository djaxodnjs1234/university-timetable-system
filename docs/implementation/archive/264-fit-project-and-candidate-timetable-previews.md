# Fit Project and Candidate Timetable Previews

1. Make `FitToAvailableWidth` scale timetable columns down when needed to fit the available viewport, then re-render on size changes.
2. Enable width and height fitting for the automatic scheduling candidate preview so the full timetable is visible together.
3. Remove the check badge beside the finalized timetable preview heading in the project list.
4. Build the WinUI app and check the diff, then archive this plan.

## Verification

- `dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64 --no-restore` succeeded with 0 warnings and 0 errors.
- `git diff --check` passed; Git reported line-ending normalization warnings only.
