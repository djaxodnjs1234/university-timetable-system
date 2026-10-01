# Dark theme initial timetable render

1. Add a central resolver for the theme effective at startup, including the Windows system theme. Verify that explicit light and dark preferences resolve without requiring a loaded control.
2. Use the startup theme while a code-built control is not loaded, while retaining its actual theme after loading and on theme changes. Verify that every `RealTimetableGrid` shares this behavior.
3. Build the Windows app and run the test suite. Archive this plan after verification.
