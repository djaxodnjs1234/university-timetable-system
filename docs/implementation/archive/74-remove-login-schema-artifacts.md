# Remove Login Schema Artifacts

1. Inspect the SQLite schema, migration history, and repository references for login-only tables and columns.
   - Verify: each removal candidate has no remaining runtime dependency.
2. Update schema creation and migration logic to remove login-only structures from new and existing databases.
   - Verify: migration preserves project, input, run, and saved-timetable data.
3. Add focused schema migration tests for a database containing the retired login structures.
   - Verify: the retired structures are removed and active data remains usable.
4. Build and run the full automated test suite.
   - Verify: the application compiles and all tests pass.
5. Archive this plan.
   - Verify: the completed plan is stored in `docs/implementation/archive/`.
