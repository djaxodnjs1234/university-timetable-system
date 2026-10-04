# Restrict manual advanced options to existing entries

1. Make the co-teaching professor and shared-room controls non-editable dropdowns. Verify they display only existing professor and room options.
2. Make the add action use only the selected dropdown option. Verify blank selections do not change the block.
3. Build the Windows app and run the data test suite. Archive this plan after verification.

Verification: Windows x64 Debug build succeeded with 0 warnings and 0 errors. Data tests passed (219/219). Both advanced selectors are non-editable and the add handler accepts only `ProfessorOption` or `RoomOption` selections.
