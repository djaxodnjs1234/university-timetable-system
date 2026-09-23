# Reset school identity and expand school suggestions

1. Add an app settings action that clears the saved school and contact person after confirmation, without changing project data.
   Verify: repository tests show both identity fields are cleared and can be entered again; the next launch detects incomplete setup.
2. Prevent legacy JSON migration from restoring an intentionally reset identity and refresh the displayed identity in the settings and sidebar.
   Verify: reset remains empty even when a legacy JSON school name exists, and the UI shows the empty state.
3. Replace the short hardcoded school suggestions with a reproducible list from the official national university and junior-college dataset, excluding graduate-school rows.
   Verify: source count and representative university/junior-college names, suggestion behavior, and project build/tests.
4. Archive this plan after verification.

Verification: WinUI x64 build succeeded with no warnings or errors. All four school-onboarding persistence tests and the first-entry dialog contract test passed. The packaged resource has 418 distinct school names and includes university and junior-college examples. The full data test suite has 10 unrelated pre-existing failures in project lifecycle, scheduling-run persistence, and navigation contract tests.
