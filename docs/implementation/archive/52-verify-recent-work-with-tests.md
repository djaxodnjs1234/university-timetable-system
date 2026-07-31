# Verify Recent WinUI Work With Tests

## Goal
Add automated tests that protect the data flows used by the recent WinUI changes and rerun validation for the full current work.

## Steps
1. Review the current test project and recent changed areas.
   - Verify: identify testable data/export paths behind the UI changes.
2. Add focused tests for saved timetable persistence and export behavior.
   - Verify: tests cover saved timetable snapshot/lunch-period backup restore and formatted export lunch rendering.
3. Run the solution build and data test suite.
   - Verify: build passes and all tests pass.
4. Archive this plan.
   - Verify: plan file is moved to `docs/implementation/archive/`.
