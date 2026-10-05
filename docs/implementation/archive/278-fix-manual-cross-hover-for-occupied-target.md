# Fix manual Cross hover for an occupied target

1. Trace the selected Computer Network A to Web Programming B hover path and reproduce the missing Cross action in a focused test. Verify: the test identifies the exact rejected condition.
2. Make the smallest change that allows this valid Cross while retaining real conflict checks. Verify: the action appears and creates the intended Cross; invalid cases stay blocked.
3. Run the focused tests and relevant project test suite, then archive this plan. Verify: tests pass and the plan is moved to `docs/implementation/archive/`.

## Result

- A read-only copy of the active saved timetable showed Computer Network A already linked to C++ Programming B. The model allowed a Cross to Web Programming B, but adding it retained both links. A generated regression fixture reproduced that duplicate.
- Manual Cross now replaces the selected block's existing partner and rejects a target that is already linked elsewhere. The grid also reevaluates hover on the first pointer movement after a rerender, covering a missed entry event.
- Verification: 243 shared data tests passed, the two new focused regression tests passed after the final assertions, and the WinUI app built with zero warnings and errors. `git diff --check` passed. Interactive hover behavior was not exercised in a running app.
