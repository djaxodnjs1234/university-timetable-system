# Add manual block storage functionality

1. Inspect existing manual edit staged-block commands and current WinUI wiring.
   - Verify: identify which add/storage commands are implemented but not reachable or not refreshing.
2. Compare with WPF block storage behavior where needed.
   - Verify: staged block add, select, update, delete, and drop behavior expectations are clear.
3. Patch the WinUI manual edit page to expose and refresh block storage add functionality.
   - Verify: adding a manual block updates the staged-block card area and status text.
4. Build/test and archive this plan.
   - Verify: `dotnet build TimetableScheduler/TimetableScheduler.sln` succeeds.
