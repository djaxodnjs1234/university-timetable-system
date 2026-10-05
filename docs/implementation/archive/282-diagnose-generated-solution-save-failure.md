# Diagnose generated solution save failure

1. Trace generation, candidate preview, save, and validation paths. Verify: identify the precise checks and data each stage uses.
2. Reproduce a generated candidate that reports save-blocking errors, or isolate the responsible mismatch with a focused executable check. Verify: record the issue codes, counts, and triggering input.
3. Propose the smallest staged correction, including input-time and generation-time feedback and a regression check. Verify: every recommendation maps to an observed failure path or an existing product policy.

## Findings

- A read-only copy of the local database contained three recent completed runs with three candidates each and no saved timetable. The latest run's three candidates each produced exactly 18 `ProfessorConflict` errors under `TimetableValidator`, using either the current workspace or the run snapshot. No other blocking issue codes were reported. The copy and temporary diagnostic test were removed after inspection.
- All 18 reports per candidate concern one fixed course. It occupies three fixed periods and six fixed rooms, and has six assigned professors. In each period, the solver correctly emits six room rows for the same class occurrence. The diagnostic yields one spurious professor conflict for each professor in each period: 6 professors x 3 periods = 18.
- `DiverseSolver.ExtractAssignments` emits one row per room with no shared occurrence identity. Candidate persistence gives each row a distinct legacy assignment ID. `ConflictDetector` uses that room-specific row ID in its professor occupancy set, so it interprets the six rooms of one class as six concurrent classes. The solver's HC-02 works on a course-level slot indicator and therefore accepts the schedule. This is a validation false positive, not an invalid multi-room input. Policy SCH-02 explicitly requires all fixed rooms to be occupied.
- Candidate completion requires only a ranked solution count. There is no post-solve save-equivalent validation before the run is marked `COMPLETED`. The preview shows an error count but leaves both save actions enabled. `SchedulerAppContext.PromoteSelectedCandidate` silently returns null on validation errors, which the preview presents as a missing candidate. `WorkspaceService.PromoteSchedulingCandidate` would independently reject the same candidate.
- Current policy MAN-01/VAL-08 blocks saving on errors. Confirmed target policy TGT-05 already separates saving from finalization, but it is not implemented. No policy was changed during this investigation.

## Proposed correction

1. **Fix the false positive first.** In the professor-conflict calculation, count a multi-room class occurrence once per professor and time slot, while preserving distinct sections and genuinely separate occurrences. Keep room rows for room occupancy and persistence. Verify with regression cases for a six-room, six-professor, three-period fixed class (zero errors before and after candidate round-trip), two real simultaneous classes taught by the same professor (one real conflict), and duplicate course codes representing different sections (real conflicts preserved).
2. **Validate before declaring generation successful.** Run the same timetable validator over each ranked candidate using the run's input snapshot and selected lunch periods before marking it usable. Log issue code, affected class/professor, day, and period. Count only usable candidates as successful results. If every candidate has a genuine blocking error, show the generation failure explanation at that point. Input errors should remain in input checks; the multi-room case needs no input error because its input is valid.
3. **Preserve work even if a future candidate has errors.** Implement the already confirmed TGT-05 behavior: allow a candidate or manual timetable to be saved as a draft with its validation findings, and require zero blocking errors only for finalization. Keep name and database write failures as save failures. The preview should state the actual validation finding and offer the appropriate draft action instead of saying the candidate is missing.

## Verification performed

- Temporary diagnostic run against a copy of the latest local project: all three candidates reproduced `ProfessorConflict:18`, attributable to one six-room fixed class; no source data was modified.
- Existing persistence and validation tests: 21 passed.
- Existing conflict detector tests: 30 passed. The missing regression is multi-room professor occupancy.
