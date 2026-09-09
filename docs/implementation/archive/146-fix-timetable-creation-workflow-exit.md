# Fix timetable creation workflow exit navigation

1. Add navigation operations that end the active timetable-creation workflow.
   - Verify: successful navigation keeps the workflow inactive, while failed navigation restores the previous active state.
2. Use exit navigation for shell back and sidebar actions.
   - Verify: leaving through the shell cannot retain stale workflow UI state.
3. Use exit navigation for the auto-schedule settings cancel action.
   - Verify: explicit cancellation ends the workflow while normal step-to-step navigation remains unchanged.
4. Add focused regression tests and build the WinUI application.
   - Verify: the contract tests pass and the x64 WinUI build completes without errors.

