# Scroll to readiness issue targets

1. Defer target-list scrolling until the destination list has loaded and layout work can finish.
   - Verify: readiness links still select the intended course, professor, or room, and the selected row is scrolled into view.
2. Build the WinUI app and run the relevant test suite.
   - Verify: the build and tests pass, and `git diff --check` is clean.
3. Archive this plan after verification.
   - Verify: the plan exists in `docs/implementation/archive/`.

Verification: The WinUI x64 Debug build passed with no warnings or errors. The data test suite passed all 276 tests. `git diff --check` was clean. The destination-list scroll is deferred until the list is loaded; visual interaction was not automated in this environment.
