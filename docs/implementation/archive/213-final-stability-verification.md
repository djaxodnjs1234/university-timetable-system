# Final stability verification

1. Inspect recent changes for broken event wiring, state transitions, and unused paths. Verify with targeted source review and the compiler.
2. Build the x64 Debug solution and run the complete data test suite. Verify that compilation and every test complete without failures.
3. Exercise repository persistence through isolated temporary SQLite databases. Verify project-scoped CRUD, scheduling candidates, saved timetables, backups, and onboarding persistence.
4. Run an isolated copy of the desktop application. Verify onboarding, project creation, navigation, input management, readiness, and cancellation without changing the active application data.
5. Fix confirmed defects, rerun affected checks and the full suite, then report results and remaining risks.
