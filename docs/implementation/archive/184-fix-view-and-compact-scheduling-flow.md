# Fix timetable viewing and compact the scheduling flow

1. Trace the saved-timetable view action through selection, project switching, and route navigation. Make it surface a specific selection failure instead of silently absorbing exceptions, and verify it navigates only after selecting the requested record.
2. Move the completed school-onboarding state and school name from the local JSON settings file into the SQLite app settings table, including a non-destructive one-time import of existing JSON data. Verify a migrated database retains the state and fresh databases start uncompleted.
3. Restructure the automatic-scheduling progress page to fit its normal desktop layout without page-level vertical scrolling, while keeping run logs bounded. Verify narrow-layout behavior still exposes the status summary.
4. Reduce the title-bar workflow indicator footprint and move the readiness blocking-count tile from the page header into its left issue-list panel. Verify the four steps remain legible and the protected timetable grid is untouched.
5. Build the x64 WinUI app and run focused data/navigation tests. Archive this plan with the results.
