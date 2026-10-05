# Unlock fixed-time courses in manual editing

1. Trace every manual placement path and the saved course snapshot. Verify that the unlock changes only the selected timetable's course data.
2. Add an explicit unlock action for a selected fixed-time course and block its placement changes until unlocked. Verify click, drag, swap, Cross, and staging paths cannot bypass it.
3. Update MAN-01 and add the fixed-time unlock policy with the user's decision and code evidence. Verify the saved copy has no fixed-time setting while project inputs remain fixed.
4. Run focused regression tests and the app build. Archive this plan after the checks pass.

Verification: 26 related tests passed; the x64 WinUI build passed with zero warnings and zero errors. The full data test suite passed 234/237 tests. Three unrelated `NavigationRegressionTests` string checks failed for existing UI content outside this change.
