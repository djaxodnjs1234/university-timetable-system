# Unify staged block drag and harden manual edit

1. Inspect current staged-block drag/drop, swap, cross, and error handling paths.
   - Verify: identify where staged external drags diverge from internal timetable drags.
2. Remove visible Cross/Swap mode buttons from the WinUI manual edit toolbar.
   - Verify: XAML and code-behind no longer require those controls.
3. Make staged-block drag/drop use the same empty/swap/cross decision path as timetable block drag/drop where supported.
   - Verify: staged-to-empty, staged-to-occupied, timetable-to-staging, and timetable-internal drags have explicit handlers.
4. Add drag/drop exception guards so failures show user-facing errors instead of crashing.
   - Verify: drag/drop event handlers catch exceptions and report status.
5. Build/test and archive this plan.
   - Verify: `dotnet build TimetableScheduler/TimetableScheduler.sln` succeeds.

Verification:
- `dotnet build TimetableScheduler/TimetableScheduler.sln` succeeded with 0 warnings and 0 errors.
- Final `dotnet build TimetableScheduler/TimetableScheduler.sln` after staged hover-badge routing also succeeded with 0 warnings and 0 errors.
- `dotnet test wpf/TimetableScheduler.Tests/TimetableScheduler.Tests.csproj` was attempted, but it failed in the separate WPF test project with pre-existing test/data issues including missing `개설강좌 편람.xlsx` and existing WPF ViewModel expectation mismatches.
