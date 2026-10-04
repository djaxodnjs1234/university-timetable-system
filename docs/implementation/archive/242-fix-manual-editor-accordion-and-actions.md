# Fix Manual Editor Action States and Violation Accordion

1. Make edit, save, and delete controls reflect a single active block-editor state. Verify: edit mode shows save without edit/delete; view mode shows edit/delete without save.
2. Confirm whole-course deletion before invoking the existing delete flow. Verify: cancel/close leaves the schedule unchanged; confirm removes the selected course and its blocks.
3. Right-align the change-scope dialog close button across the full title width. Verify: the X appears at the dialog's far upper-right.
4. Preserve expanded violation accordions when selecting the related course triggers a page refresh. Verify: opening remains expanded; closing clears only its related selection.
5. Build the Windows app and run tests. Verify: build succeeds and all tests pass.
