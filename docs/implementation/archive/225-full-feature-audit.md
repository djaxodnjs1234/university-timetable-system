# 225 Full feature audit (owner request 2026-12-12)

Owner asked: test every feature; list confusing or unneeded features and rough user flows; build extra
projects with tricky inputs (team teaching, fixed times, professor unavailable times, …) and find cases where a
timetable is not produced for an unexplained reason, and fix them; after an unexpected error the user must be
able to keep working; stress the manual editor (move, swap, cross, staged/added blocks, fixed ★ blocks,
undo/redo, save/reload). Deliver a report for owner review. UX changes are proposed, not applied, unless they
are plain bugs.

"Unexplained failure" = solve ends with (a) the generic GE-025 fallback (no concrete cause), (b) a time-out
without candidates, (c) an exception, or (d) candidates that fail the app's own validation.

## Steps

1. Solver audit harness (scratch console, references Shared): hand-built tricky projects + seeded random
   projects. Each: readiness diagnostics → solve (short limit) → validate every candidate with
   `ConflictDetector`/`TimetableValidator`. Classify outcomes; shrink each unexplained case to a minimal input.
   - Verify: harness runs N projects and prints a table of outcomes; each unexplained case has a minimal repro.
2. Manual-editor fuzz harness: load saved timetables of the audit projects into `ManualEditViewModel` and run
   random UI-equivalent operations (cell click/move, drag move, swap, cross, delete, staged add + place,
   professor/room edits, undo/redo, save + reload). After each op check invariants (no exception, preview agrees
   with drop, undo/redo restores, save→reload round-trips, fixed ★ blocks never move silently).
   - Verify: thousands of ops on several projects; every failure logged with a replayable op list.
3. Recovery: unexpected exceptions during solve / save / navigation leave the app usable (IsSolving reset,
   retry possible, data kept). Check code paths + one GUI run.
4. GUI walkthrough of every page with UIA screenshots; note confusing/unneeded controls and flow breaks.
5. Fix confirmed bugs, each with an xUnit regression test. Run all tests.
6. Report `docs/reports/2026-12-12-feature-audit.md` (Korean) for owner review.

## Progress log

- Step 1 done. 20 hand-built cases (H01–H20) + 160 seeded random projects (two runs of 80). Unexplained causes
  found and fixed: GE-025 fallbacks now explained by `InfeasibilityExplainer` (GE-035, minimal course set) and
  new pre-solve checks GE-036 (block has no feasible day/start, incl. co-teachers), GE-037 (room capacity),
  GE-038 (professor workload incl. co-teaching), GE-039 (Cross pair shares a professor). Final random run:
  0 GE-025, 0 exceptions, 0 invalid candidates.
- Step 2 done. 25 runs × 620 ops (15,500 ops, 346 save/reloads) on audit and example DBs. Fixed: swap/cross/place
  could stack a block on its own course; save validator ignored manual cross links. Remaining 7 refusals are
  rule types hidden from the live conflict list (lunch, block start, fixed/unavailable room); the save message
  now names them. Live-list change left for the owner.
- Step 3 done. Solver exception → error status, data kept, retry works (test). Save refusal → dialog. Viewer
  rename refusal → dialog instead of crash. Failure page now shows the run's own reason first.
- Step 4 done (failure page, prepare page, manual editor captured with UIA; session locked → no key input).
- Step 5 done. 16 regression tests in `FeatureAuditRegressionTests`; 375/375 pass.
- Step 6: report delivered; review decisions remain proposed. The owner authorized publishing the confirmed bug fixes as 1.2.2 for testing on another PC; release work is tracked in plan 226.
- Follow-up complete: 1.2.2 published as the public latest release from source `26b18bd`. Release tests passed 375/375; installer update/uninstall and anonymous download verified under plan 226. The owner will perform target-PC acceptance; proposed UX decisions remain unchanged. Archive this completed audit plan.
