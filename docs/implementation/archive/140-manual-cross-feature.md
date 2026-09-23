# Manual Cross Feature

## Assumptions

- The existing manual-edit Cross behavior is already implemented and covered by current tests.
- This task focuses on the pre-scheduling manual Cross flow in the WinUI auto-schedule settings page.
- Project Cross groups should keep using the existing `CrossGroup` domain model and project-scoped persistence tables.

## Plan

1. Add a shared pre-scheduling Cross helper for course grouping, candidate filtering, validation, sequential IDs, add, and delete.
   - Verify with focused unit tests for valid registration and rejection cases.
2. Connect the WinUI auto-schedule settings page to the helper with grade, first-course, second-course, registered-list, add, and delete controls.
   - Verify with a WinUI project build.
3. Ensure summaries, readiness diagnostics, and automatic scheduling input refresh after add/delete.
   - Verify with unit tests for persisted reload and `SchedulerInputBuilder` propagation.
4. Run the requested test and build commands, then archive this plan.
   - Verify `dotnet test tests\TimetableScheduler.Data.Tests\TimetableScheduler.Data.Tests.csproj --no-restore` and `dotnet build TimetableScheduler\TimetableScheduler.csproj --no-restore` complete.
