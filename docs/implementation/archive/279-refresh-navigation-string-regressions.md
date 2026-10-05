# Refresh navigation source-string regressions

1. Match the three failing source assertions to the current project list, solution preview, and conflict dialog implementations. Verify each replacement still checks the intended UI behavior.
2. Update only the stale assertions in `NavigationRegressionTests.cs`. Verify the three focused tests pass.
3. Run the full data test suite and archive this plan after verification.

Verification: all three focused tests passed; the full data test suite passed 241/241 tests. `git diff --check` passed.
