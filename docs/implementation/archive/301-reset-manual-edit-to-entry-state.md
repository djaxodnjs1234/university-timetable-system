# Reset manual editing to its entry state

1. Reproduce resetting after an intermediate save with a focused regression test.
   - Verify: reset restores the state loaded when manual editing began, while undo restores the state just before reset.
2. Keep separate entry and saved checkpoints for reset and unsaved-change handling.
   - Verify: saving clears the unsaved-change indicator; resetting after a save makes the restored entry state an unsaved change until saved again.
3. Update MAN-05 to reflect the requested reset behavior, then build and run tests.
   - Verify: the focused test and project test suite pass, the WinUI app builds, and `git diff --check` is clean.
4. Archive this plan after verification.
   - Verify: the plan exists in `docs/implementation/archive/`.

Verification: The new regression test failed before the fix and passed after it, including a second reset and save. All 279 data tests passed. The WinUI x64 Debug build passed with no warnings or errors, and `git diff --check` was clean.
