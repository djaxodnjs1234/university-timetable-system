# Fresh automatic scheduling inputs and candidates

1. Trace how Cross changes, current project inputs, saved timetable retention, candidate generation, and result display interact. Reproduce the reported stale Cross and identical timetable behavior in a focused test.
2. Ensure a new automatic scheduling run uses the latest project inputs and does not present an incompatible saved timetable as a fresh candidate. Preserve the intended retention option for compatible saved timetables only, if applicable. Verify Cross removal and other input changes affect the generated run.
3. Confirm candidate display and persistence use the new run's results. Run focused and full tests plus the current app build, update any confirmed policy changed by the fix, and archive this plan.

Do not alter or delete existing saved timetables or run history.

Findings: Opening a saved timetable for manual editing calls `Input.LoadForExistingTimetable`, leaving `DataInputViewModel` bound to that saved snapshot. The WinUI creation and settings flow refreshed the persistent project but did not switch `Input` back, so the solver and result snapshot could still use old Cross groups and course data. The hidden retention setting remains at its default 0 and is not used by the solver. The solver's fixed default seed can reproduce a layout when inputs are unchanged, but it does not explain deleted Cross groups remaining in the solver input.

Verified: the new regression test recreates a saved Cross snapshot, removes Cross and adds a course in the project, then confirms the scheduler input uses the current project after switching. Another test checks that a new run clears old candidate and progress data. All 276 data tests passed. The WinUI app built with zero warnings and errors using a separate output directory because the ordinary output DLLs are locked by another process. `git diff --check` passed.
