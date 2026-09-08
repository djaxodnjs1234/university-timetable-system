# Polish Saved Timetable List Header

1. Add a reusable optional header-content slot to data panels so the saved timetable list can place controls beside its title.
   Verify: existing data panels continue to render their label and value content when no custom header content is supplied.
2. Move the saved timetable search, result count, sort label, and reset action into the list title's right-side header area.
   Verify: source regression coverage confirms the controls are declared in the panel header.
3. Show the recent edit time in the selected timetable preview detail.
   Verify: build the WinUI application and run the data test project.
