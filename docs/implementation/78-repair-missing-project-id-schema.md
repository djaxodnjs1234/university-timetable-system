# Repair Missing ProjectId Schema

1. Reproduce a database whose migration history is present but whose legacy resource tables lack `ProjectId`.
   - Verify: the regression test fails with the same missing-column condition before the fix.
2. Reconcile required project columns and scoped keys from the actual SQLite schema during startup.
   - Verify: repair runs even when migration versions 1 and 6 are already recorded, while preserving legacy rows.
3. Keep repair transactional and create a pre-migration backup when structural repair is required.
   - Verify: integrity checks pass and the repaired database remains readable by `LoadAll`.
4. Build and run the full test suite.
   - Verify: the solution builds without warnings or errors and all tests pass.
5. Archive this plan.
   - Verify: the completed plan is stored in `docs/implementation/archive/`.
