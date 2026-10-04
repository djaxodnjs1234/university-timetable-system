# Eliminate staged card transition on storage open

1. Trace all active storage render paths and verify whether a legacy storage control is part of the WinUI manual editor.
2. Identify the visual transition caused by staged cards being created with normal timetable styling and then mutated for compact display.
3. Create staged cards directly in their compact form so opening storage has one rendering path. Verify their size remains based on the timetable grid.
4. Build the Windows app and run the data test suite. Archive this plan after verification.

Verification: Windows x64 Debug build succeeded with 0 warnings and 0 errors. Data tests passed (219/219). Active WinUI storage rendering has one direct compact-card creation path; the separate legacy WPF storage view is not used by this page.
