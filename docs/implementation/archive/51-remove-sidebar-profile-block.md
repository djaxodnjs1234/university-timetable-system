# Remove Sidebar Profile Block

## Goal
Remove the bottom-left profile/user block from the WinUI sidebar.

## Steps
1. Inspect sidebar XAML and code-behind references.
   - Verify: locate the bottom profile block and compact visual state references.
2. Remove the sidebar footer profile UI.
   - Verify: no `SidebarUserText`, `SidebarMoreButton`, or `SidebarProfileButton` references remain.
3. Build and run focused tests.
   - Verify: WinUI solution builds and existing data tests pass.
