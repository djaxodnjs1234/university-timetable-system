# Fix Sidebar Lower Page Crashes

1. Inspect the sidebar routes from scheduling rules through the bottom support pages and identify shared initialization patterns.
   - Verify: Each route maps to a registered page and the page constructor can be reasoned about without relying on mock data.
2. Reproduce or isolate the crash source from page initialization code.
   - Verify: The failing control/state access is identified in source or build/runtime output.
3. Apply a small guard or initialization fix for the affected pages.
   - Verify: Sidebar navigation keeps the shell alive even when a page has no DB records or no selected filter.
4. Build the WinUI x64 configuration.
   - Verify: `dotnet build TimetableScheduler\TimetableScheduler.sln -p:Configuration=Debug -p:Platform=x64` passes with 0 errors.
5. Archive this plan after verification.
   - Verify: This file is moved to `docs/implementation/archive/`.

## Verification Notes

- The first crashing sidebar page, scheduling rules, is the first page that binds data-template values into `StatusBadge.Value`.
- `StatusBadge.Value` was a plain CLR property, which is not a safe target for WinUI runtime `{Binding}` inside `DataTemplate`.
- Converted `StatusBadge.Value` to a dependency property and changed the internal text binding to read from the control instance.
- `dotnet build TimetableScheduler\TimetableScheduler.sln -p:Configuration=Debug -p:Platform=x64` initially hit file locks because the WinUI app was still running; after stopping `TimetableScheduler` PID 21932, the same build passed with 0 warnings and 0 errors.
