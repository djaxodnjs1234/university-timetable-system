# Refine manual editor opening state

1. Close advanced fields whenever block editing begins. Verify the advanced section remains available through its existing toggle.
2. Verify the change-range dialog has a functional close button in its title area. Keep it aligned to the right and ensure it closes without saving.
3. Prevent staged cards built for the pre-panel timetable width from appearing while the block-editor panel opens. Reveal them after the preview grid has its final width.
4. Build the Windows app and run the data test suite. Archive this plan after verification.

Verification: Windows x64 Debug build succeeded with 0 warnings and 0 errors. Data tests passed (219/219). The close button is created in the dialog title and calls `Hide`, which returns `ContentDialogResult.None` without saving.
