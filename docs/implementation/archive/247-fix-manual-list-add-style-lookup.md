# Fix manual block list add buttons

1. Confirm why adding a co-teacher or shared room fails. Verify that the generated remove button looks up a page-local style from application resources.
2. Resolve the style from the manual edit page when building list rows. Verify both add paths use the corrected lookup.
3. Build the Windows app and run the relevant test suite. Archive this plan after verification.

Verification: Windows x64 Debug build succeeded with 0 warnings and 0 errors. Data test suite passed (219/219). The add-button click itself was not exercised in a running UI.
