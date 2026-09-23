# Fix viewer navigation and consolidate compact controls

1. Reproduce and trace the saved-timetable view path through the selected record, viewer initialization, and navigation history. Remove the null dereference by carrying the requested timetable identifier into the viewer and guarding missing controls/data. Verify a requested timetable opens without relying on prior viewer state.
2. Keep the saved-timetable list-collapse command reachable after the list is hidden, and verify collapse and expand retain the list width and preview layout.
3. Replace every MetricTile with lightweight text/status summaries appropriate to each page, then remove the unused component. Verify page code no longer references MetricTile.
4. Correct reusable circular indicators so equal dimensions and centered content are enforced; round search fields further and vertically center their placeholder/content. Verify protected timetable-grid controls are not changed.
5. Remove unnecessary horizontal overflow from professor unavailable-time controls and reposition the manual-cross panel within automatic-scheduling settings so the desktop page does not require vertical scrolling.
6. Build the x64 WinUI app and run focused data/navigation tests. Archive this plan with the results.
