# Clarify Manual Cross Selection

1. Inspect the existing WinUI color palette and manual Cross item states. Verify: use established project colors without changing Cross eligibility rules.
2. Style selected, available, and unavailable course rows with soft, distinct backgrounds and text colors. Verify: the first selection visibly disables incompatible choices.
3. Remove the requested two-course-limit label and run the WinUI build. Verify: the app compiles successfully.

## Verification

- `dotnet test tests\\TimetableScheduler.Data.Tests\\TimetableScheduler.Data.Tests.csproj --no-restore --filter FullyQualifiedName~ManualCrossManagerTests` passed: 5 tests.
- `dotnet build TimetableScheduler\\TimetableScheduler.csproj --no-restore -p:BuildProjectReferences=false -v:normal` passed with 0 warnings and 0 errors.
