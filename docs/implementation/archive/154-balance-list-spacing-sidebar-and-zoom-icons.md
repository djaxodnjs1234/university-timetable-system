# Balance List Spacing, Sidebar, and Zoom Icons

1. Keep the project filter close to its panel heading while increasing the gap below the filter.
   - Verify: the filter retains its raised position and adds bottom spacing before result content.
2. Preserve the compact sidebar's vertical menu position while hiding the brand visuals, and shift expanded text eight pixels right.
   - Verify: the brand panel keeps a fixed transparent compact footprint and expanded text uses 28-pixel left insets.
3. Center the saved-timetable list heading against its search field and raise the result count.
   - Verify: only the saved-timetable list requests centered header text and its content has a negative top margin.
4. Replace viewer and manual-editor zoom text with consistent system icons.
   - Verify: all four zoom buttons contain matching 20-pixel FontIcon elements.
5. Run focused UI regression tests and build the WinUI application.
   - Verify: tests pass and the app builds without errors.
