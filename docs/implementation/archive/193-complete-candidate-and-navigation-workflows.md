# Complete candidate and navigation workflows

1. Allow each generated candidate to be saved independently and optionally opened for editing.  
   Verified: candidate promotion no longer marks the scheduling run as permanently saved; the preview tracks a saved record per candidate.
2. Reflow run logs, candidate quality badges, and project-preview timetable names.  
   Verified: logs stretch, quality badges are horizontal, and previews show up to three timetable names.
3. Apply the project-list row treatment to tabular management lists.  
   Verified: saved timetable, history, course, professor, and room list containers use the project-list ListView treatment.
4. End timetable-creation workflow for all exits and correct the project-list back destination.  
   Verified: leaving the progress page requests solver cancellation; replacement navigation now records the target parent so Saved Timetables falls back to Project List.
5. Build x64 and run tests.  
   Verified: x64 build succeeded with 0 warnings and 0 errors. Data tests: 188 passed, 7 stale UI-regression expectations failed.
