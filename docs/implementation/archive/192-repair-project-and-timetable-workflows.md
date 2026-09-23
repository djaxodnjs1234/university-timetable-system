# Repair project and timetable workflows

1. Clarify saved-timetable status and standardize list rows and action icons.  
   Verified: only finalized rows show a green check status, and saved-timetable rows match the project-list structure.
2. Repair scoped timetable filters and constrain validation-report selection to the active timetable.  
   Verified: grade, professor, room, section, and text filtering are evaluated together from the source assignments; unrelated validation rows are excluded.
3. Repair project term synchronization and professor availability persistence from timetable context.  
   Verified: duplicate-project setup no longer overwrites the academic-year/semester name suggestion, and the management page returns from a session workspace to the active project workspace before saving unavailable time.
4. Build x64 and run relevant tests.  
   Verified: x64 build succeeded with 0 warnings and 0 errors. Data tests: 188 passed, 7 known stale UI-regression expectations failed.
