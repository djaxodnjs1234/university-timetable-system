# Auto-number Saved Timetables

1. Trace every candidate-promotion path and the existing saved-timetable name rules. Verify: all automatic candidate saves share one project-scoped name source.
2. Add a project-scoped `시간표 N` name allocator that fills the lowest unused positive number. Verify: existing custom names are unchanged and numbered names do not collide.
3. Remove the preview save-name dialog and use the automatic name for both save actions. Verify: saving and saving-then-editing still create and select the correct record.
4. Add focused regression tests and run the WinUI build. Verify: name allocation and UI compilation pass.

## Verification

- `dotnet test tests\\TimetableScheduler.Data.Tests\\TimetableScheduler.Data.Tests.csproj --no-restore --filter FullyQualifiedName~SavedTimetableNamingTests` passed: 1 test.
- `dotnet build TimetableScheduler\\TimetableScheduler.csproj --no-restore -p:BuildProjectReferences=false -v:quiet` passed with 0 warnings and 0 errors.
