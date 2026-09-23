# Audit Timetable Actions

## Goal

Identify every timetable action that appears available but does not complete,
and determine the concrete UI, state, persistence, or database cause without
changing application behavior.

## Completed checks

1. Traced timetable detail and manual-edit actions from WinUI event handlers to
   the repository.
   - Verified the viewer edit and export buttons are attached and routed.
2. Compared the manual editor's assignment representation with the normalized
   timetable-version schema.
   - Found that one visual occurrence reuses one `AssignmentId` across multiple
     period/room rows while the database permits only one row per assignment ID.
3. Mapped the failure boundary for all affected actions.
   - Complete/edit save, save-as, and manual-editor export all reach the same
     failing version-assignment insert.
   - Multi-period and multi-room manual blocks are affected; a single-period,
     single-room row is not inherently affected by this collision.
4. Audited error propagation and user feedback.
   - The view model catches the database exception, the Complete handler ignores
     the failed result and navigates away, and the status refresh overwrites the
     exception message with the validation summary.
5. Checked adjacent actions and regression coverage.
   - Direct viewer-to-export routing and the workbook exporter are wired.
   - Relevant persistence/navigation/export tests pass because the persistence
     tests use one row per assignment ID and do not cover a grouped occurrence.

## Verification

- Focused persistence and migration tests: 35 passed.
- Navigation and formatted workbook export tests: 38 passed.
- No application behavior or production code was changed during this audit.
