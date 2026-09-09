# Fix shell presentation, project cloning, and Excel project creation

1. Remove visible borders from header and sidebar navigation buttons.
   - Verify: dedicated flat button styles set zero border thickness and no shadow.
2. Replace the sidebar's hard-coded project context with the onboarding school name.
   - Verify: the sidebar reads `SchoolOnboardingSettings.SchoolName` and contains no sample term or department.
3. Make duplicate-project source resolution follow the current list selection and report missing selection.
   - Verify: the next action resolves the selected row directly and never fails silently.
4. Apply the selected Excel file during project setup and navigate directly to the timetable list.
   - Verify: Excel setup applies a valid preview and does not navigate to the Excel import page.
5. Run focused data/navigation tests and build the WinUI application.
   - Verify: tests pass and the x64 build completes without warnings or errors.

