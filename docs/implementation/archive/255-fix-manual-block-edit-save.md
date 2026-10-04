# Fix manual block edit save

1. Trace block editor apply, timetable save, and reload paths. Verify: reproduce the case where a block edit appears valid but is not persisted, and identify the failing boundary.
2. Make the smallest change that preserves edited block data through save and reload. Verify: a focused regression test fails before the fix and passes after it.
3. Run the relevant tests and app build, check the diff, then archive this plan.
