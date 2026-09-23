# Fix timetable viewing, editing, and list alignment

1. Trace the saved-timetable selection path used by viewing and manual editing, then make a missing selected timetable fail explicitly rather than selecting an unrelated record. Verify that a stale or deleted record does not open another timetable.
2. Separate the saved-timetable actions into view and edit, resolve the selected record before navigation, and show a local error when it no longer exists. Verify both routes use the correct selected timetable.
3. Give the finalized-timetable entry a distinct non-page-background button treatment and align shared horizontal list rows with the saved-timetable list inset. Verify the shared styles build without changing timetable-grid styling.
4. Build the x64 WinUI app and run the focused navigation regression tests. Archive this plan after recording the results.
