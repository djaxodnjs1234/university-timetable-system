# Fix Project List x64 XAML Cache

## Goal

Restore successful x64 WinUI compilation after the project-list layout changed
and stale generated XAML code still references the removed grouping type.

## Completed work

1. Confirmed that the source project list no longer references
   `SemesterProjectGroup`, while the stale x64 generated `.g.cs` did.
2. Rebuilt the x64 WinUI runtime target, which regenerated
   `ProjectListPage.g.cs` from the current master-detail XAML.
3. Confirmed the regenerated file contains no `SemesterProjectGroup` or
   `SemesterGroups` reference.

## Verification

- x64 / win-x64 WinUI build: passed with 0 warnings and 0 errors.
- No compatibility source type was added; the project list remains on the new
  searchable master-detail implementation.
