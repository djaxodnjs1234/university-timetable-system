# Fix Manual Timetable Persistence

## Goal

Make multi-period and multi-room timetable occurrences persist without changing
their shared `AssignmentId`, and make manual save/export failures visible and
actionable.

## Completed work

1. Added migration 13 and `TimetableVersionAssignmentSlots`.
   - Existing assignment rows are backfilled as slots.
   - Assignment identity remains unique per timetable version while one
     assignment can own multiple period/room slots.
2. Updated timetable-version persistence and retrieval.
   - Save/update, candidate promotion, project copy, Cross restoration, and
     timetable loading now preserve assignment parents and all occupied slots.
3. Corrected manual editor completion behavior.
   - Complete navigates away only after a successful save.
   - Save As and manual Excel export use the same explicit save result.
   - The manual status area preserves the actual operation/error message instead
     of replacing it with the validation count.
4. Added regression coverage.
   - A 2-period x 2-room occurrence round-trips as one assignment and four slots.
   - A saved two-period timetable can be loaded, grouped by the editor, and
     saved as a new version.
   - Multi-period Cross links round-trip with all slots intact.
5. Updated the effective SQLite DBML documentation.

## Verification

- WinUI project build: passed with 0 warnings and 0 errors.
- Full shared data test suite: 118 passed, 0 failed.
- Focused grouped-assignment and Cross tests: passed.
- `git diff --check`: passed (line-ending notices only).
