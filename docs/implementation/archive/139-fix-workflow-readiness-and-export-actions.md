# Fix Workflow, Readiness, and Export Actions

## Goal

Correct new-project/new-timetable navigation, make deletion impact explicit,
restore readiness diagnostics, improve failed-scheduling recovery, title final
validation rows by timetable, open exported workbooks, and keep rule filters on
one horizontal row.

## Steps

1. Trace Excel-start and new-timetable next-step routes.
   - Verify Excel import proceeds to saved timetables and the new-timetable flow
     proceeds course -> professor -> room -> readiness.
2. Add deletion impact summaries for professors and rooms.
   - Verify confirmation text lists affected course assignments and dependent
     input cleanup.
3. Repair readiness issue sourcing and navigation.
   - Verify current input errors appear, filter correctly, and lead to their
     relevant management pages.
4. Add failed-scheduling issue navigation and correct validation-row titles.
   - Verify the recovery button goes to readiness and a successful validation
     row is titled with the timetable name.
5. Open the workbook after successful Excel export.
   - Verify export remains successful even if opening the local file fails.
6. Return scheduling-rule filters to a single horizontal row with labels.
7. Add regression coverage, build WinUI, test, and archive.
