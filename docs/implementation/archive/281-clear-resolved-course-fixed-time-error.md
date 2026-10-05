# Clear resolved course fixed-time errors

1. Reproduce a failed course save caused by fixed-time input, followed by a corrected save.
   - Verify: The failure remains visible until the corrected save succeeds.
2. Clear stale course save errors after successful group/section saves or canceling the edit.
   - Verify: The course detail no longer shows a resolved error, while a new invalid save still shows its error.
3. Run focused tests and build the app, then archive this plan.
   - Verify: Tests and build pass, and `git diff --check` is clean.

Verification: The three focused tests failed before the fix and passed after it. The x64 app build passed with no warnings or errors, and `git diff --check` was clean.
