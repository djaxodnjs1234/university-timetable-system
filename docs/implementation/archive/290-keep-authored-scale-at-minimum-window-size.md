# Keep Authored Scale at the Minimum Window Size

## Goal

Prevent text and icons from shrinking below their authored sizes at the app's 1200px minimum width while retaining modest responsive growth on wider windows.

## Steps

1. [x] Verify the app's minimum window width and the responsive typography scale formula.
   - The app minimum is 1200px; the previous formula scaled a 1200px shell to 0.9712 of its authored size.
2. [x] Anchor the responsive scale at the minimum window width and preserve approximately the current scale at a 1920px viewport.
   - The scale is now 1.0 at 1200px and 1.0576 at 1920px.
3. [x] Run the project tests and build, then archive this plan.

## Verification

- `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj` — passed, 267 tests.
- `dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64 --no-restore -m:1` — succeeded with zero warnings and errors.
- `git diff --check` — passed.
