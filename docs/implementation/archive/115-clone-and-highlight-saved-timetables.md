# Clone And Highlight Saved Timetables

1. Reuse the saved-timetable persistence boundary to clone a timetable within the active project. Verify: the new copy has a unique ID and preserves assignments and manual Cross links.
2. Add icon-only clone and delete actions to each saved-timetable row. Verify: both actions retain accessible names and tooltips.
3. Correct the sidebar timetable-list route tag. Verify: selecting the page uses the existing selected-route highlight.
4. Run regression tests and build the WinUI project. Verify: no failures, warnings, or errors.
