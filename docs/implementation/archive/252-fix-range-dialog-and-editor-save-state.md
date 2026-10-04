# Fix range dialog close button and editor save state

1. Put the change-range title and a visible X button together in the dialog content header, outside the custom `ContentDialog.Title` template. Verify X closes without applying changes.
2. Collapse advanced fields when either successful save scope is chosen.
3. Reconfirm the active WinUI storage render path and identify the separate legacy WPF implementation for the report.
4. Build the Windows app to verify the change compiles. Archive this plan after verification.

Verification: Windows x64 Debug build succeeded with 0 warnings and 0 errors. The primary solution targets the WinUI app. The separate WPF solution still contains the older two-step compact-card renderer.
