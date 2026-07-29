# Fix manual edit runtime crash

1. Inspect recent WinUI manual edit changes for runtime-only crash paths.
   - Verify: identify likely null, layout, dialog, or drag/drop exceptions.
2. Patch the smallest crash-prone areas while preserving WPF-like behavior.
   - Verify: the manual edit page can render and drag/drop code remains wired.
3. Build the WinUI solution.
   - Verify: `dotnet build TimetableScheduler/TimetableScheduler.sln` succeeds.
4. Archive this plan after verification.
   - Verify: move this file to `docs/implementation/archive/`.
