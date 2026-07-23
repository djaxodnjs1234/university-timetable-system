# Fix Timetable Viewer XAML Parse Failure

## Goal

Fix the remaining XAML parse error when opening the timetable viewer from the sidebar.

## Steps

1. Inspect the timetable viewer page and its custom grid control.
   - Verify: identify runtime-only XAML or binding patterns that can fail during navigation.
2. Patch the failing XAML/control pattern with the smallest change.
   - Verify: the timetable viewer page can be constructed by the XAML loader.
3. Build the WinUI project using a temporary output directory.
   - Verify: `dotnet build` completes with zero errors.
4. Clean generated cache files and archive this plan.
   - Verify: `git status --short` only shows intentional source/doc changes.
