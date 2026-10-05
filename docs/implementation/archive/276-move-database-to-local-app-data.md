# Move the application database to LocalAppData

1. Keep one SQLite database for all projects and resolve the active path under `%LocalAppData%/TimetableScheduler`.
   - Verify: Startup passes the resolved path to the repository without changing project records or schema.
2. Migrate an existing database from the executable `data` folder, then the older Documents folder, only when the new path is absent.
   - Verify: Multiple projects survive migration, existing destination data is never overwritten, and migration failure does not create an empty replacement database.
3. Record the confirmed storage location in the policy document.
   - Verify: Add a policy ID and direct user/code/test evidence.
4. Run focused tests and build the app, then archive this plan.
   - Verify: Tests and build pass, and `git diff --check` is clean.

Verification: Four focused migration tests passed. The current x64 Debug app build passed with no warnings or errors. The active LocalAppData database contains five projects, including all four IDs from the previous executable-side database; SQLite quick check and foreign key check passed. The previous database remains as a recovery copy.
