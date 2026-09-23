# Refine Manual Cross Course List

1. Inspect the current manual Cross row template and eligibility messages. Verify: retain selection and validation rules while changing only presentation.
2. Replace card-style rows with fixed-height list rows and checkbox indicators. Verify: enabled indicators are white, disabled indicators are gray, and selected rows do not grow.
3. Remove the requested detailed hours-mismatch message from the picker. Verify: ineligible choices remain disabled without expanding the row.
4. Build the WinUI project. Verify: the updated XAML compiles without errors.

## Verification

- `dotnet build TimetableScheduler\\TimetableScheduler.csproj --no-restore -p:BuildProjectReferences=false -v:quiet` passed with 0 warnings and 0 errors.
- `dotnet test tests\\TimetableScheduler.Data.Tests\\TimetableScheduler.Data.Tests.csproj --no-restore --filter FullyQualifiedName~ManualCrossManagerTests` passed: 5 tests.
