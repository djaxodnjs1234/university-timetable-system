# Refine Saved Timetable List and Edit Time

1. Carry the saved timetable's persisted update time through the repository and display model, and update it only when a timetable snapshot changes.
   Verify: unchanged saves keep the same version and update time; edited snapshots create a new version and update the time.
2. Refine the saved timetable list to sort by the persisted update time, keep the edit time out of the list, and place the search and sort controls in the list panel.
   Verify: source-level regression coverage confirms the intended controls and collapsed preview layout.
3. Return to the saved timetable list after a successful manual "Save As" operation.
   Verify: build the WinUI application and run the data test project.
