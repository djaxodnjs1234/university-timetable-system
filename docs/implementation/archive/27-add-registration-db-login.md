# Add Registration And DB Login

## Assumptions
- This is a development-stage account flow, so passwords can be stored as plain text for now.
- Registration should create a row in the existing SQLite database.
- Login should succeed only when the entered account id and password match the saved row.
- The development skip button must remain and bypass DB validation.

## Plan
1. Add a user account table and repository methods.
   - Verify: the table is created by `EnsureCreated`, duplicate ids are rejected, and credentials can be checked.
2. Add app-level login/register methods.
   - Verify: `SchedulerAppContext` can sign in from matching DB credentials and can register a new account.
3. Update `LoginPage` to support login and registration.
   - Verify: login requires matching id/password, registration stores the account and enters the shell, skip still enters directly.
4. Build and test the solution.
   - Verify: `dotnet build TimetableScheduler/TimetableScheduler.sln` and `dotnet test TimetableScheduler/TimetableScheduler.sln` complete.
5. Archive this plan.
   - Verify: move this file to `docs/implementation/archive/`.
