# Fix manual edit XAML resource crash

1. Check the ManualEditPage XAML resources used at startup.
   - Verify: identify missing `StaticResource` keys that can fail `InitializeComponent`.
2. Patch missing resources or replace invalid references with existing design tokens.
   - Verify: ManualEditPage no longer references undefined spacing keys.
3. Add constructor/navigation error handling where it can actually catch page-entry failures.
   - Verify: parse errors are reported by navigation instead of silently closing the app.
4. Build the WinUI solution and archive this plan.
   - Verify: `dotnet build TimetableScheduler/TimetableScheduler.sln` succeeds.
