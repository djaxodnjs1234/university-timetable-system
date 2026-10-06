# Validate generated candidates before preview

1. Correct professor overlap detection for one course occupying multiple fixed rooms. Verify: a multi-room class has no false professor conflict, while two separate classes and distinct sections still conflict.
2. Validate every generated candidate with the save-time validator before marking generation complete. Verify: only error-free candidates reach preview or persistence, and rejected candidates yield issue code, target, day, and period in the generation log.
3. Run focused regression tests and the relevant project test suites. Verify: the reported multi-room case succeeds and genuine invalid candidates cannot be presented as successful solutions.

## Completed

- Professor overlap now counts each resolved course once per professor and slot, so multiple fixed rooms for one course do not become separate classes. Separate courses and separate sections with the same course code remain distinct.
- Generation validates ranked candidates with `TimetableValidator` before accepting them. Rejected candidates produce per-issue log lines containing candidate number, issue code, course, day, and period. Only valid candidates are exposed to preview and persisted as successful candidates. If all are rejected, generation follows the failure route.
- The progress page persists rejected-candidate logs. The failure page shows these logs, and failed-run completion reloads the same run by ID so an older completed run cannot hide the failure.
- Verification: five focused candidate/conflict tests passed; all 254 shared data tests passed; WinUI app built with zero warnings and zero errors; `git diff --check` passed.
