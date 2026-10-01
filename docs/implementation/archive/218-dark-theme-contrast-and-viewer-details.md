# Improve dark theme contrast and viewer detail toggle

1. Audit theme resources and direct foreground/background assignments used by buttons, text, dialogs, and timetable surfaces. Verify every interactive and text state resolves to a readable theme-aware color.
2. Fix missing or low-contrast dark-theme resources with the smallest shared-style changes possible. Verify light-theme resources remain unchanged unless they share an incorrect state definition.
3. Add a `상세 정보 보기` toggle to the right side of the timetable viewer filters and connect it to the shared timetable grid's assignment-detail mode. Verify it behaves like the manual editor toggle in every viewer mode and after filter changes.
4. Add focused regression coverage, run the full data test suite, and build the Windows app with no warnings or errors.
5. Archive this plan after verification.
