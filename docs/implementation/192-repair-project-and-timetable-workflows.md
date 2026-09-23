# Repair project and timetable workflows

1. Clarify saved-timetable status and standardize list rows and action icons.  
   Verify: only finalized rows show a green check status, and project-style list rows are used.
2. Repair scoped timetable filters and constrain validation-report selection to the active timetable.  
   Verify: grade, professor, and room each render the selected scope and unrelated report rows cannot be selected.
3. Repair project term synchronization and professor availability persistence from timetable context.  
   Verify: project name follows year/term until edited, and unavailable-time edits save to the project workspace.
4. Build x64 and run relevant tests.  
   Verify: compilation succeeds and failures are classified.
