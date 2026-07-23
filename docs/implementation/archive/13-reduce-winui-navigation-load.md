# Reduce WinUI Navigation Load

1. Identify repeated expensive work during WinUI page navigation.
   - Verify: Pages that reload the workspace or recompute diagnostics on every navigation are listed.
   - Result: Sidebar pages were repeatedly calling workspace reload and readiness issue generation during navigation.
2. Add a lightweight refresh policy so sidebar navigation reuses recent DB state.
   - Verify: Normal page navigation avoids immediate repeated DB reloads, while explicit generation/save flows can still refresh.
   - Result: Added a shared refresh cooldown and readiness issue cache in `SchedulerAppContext`.
3. Update affected WinUI pages to use the shared refresh policy.
   - Verify: Pages still render DB-backed data and tolerate empty saved timetables or inputs.
   - Result: Navigation pages now use `RefreshWorkspace()` and cached readiness rows through the app context.
4. Build the WinUI x64 configuration.
   - Verify: `dotnet build TimetableScheduler\TimetableScheduler.sln -p:Configuration=Debug -p:Platform=x64` passes with 0 errors.
   - Result: Build passed with 0 warnings and 0 errors using `-nr:false -m:1`.
5. Archive this plan after verification.
   - Verify: This file is moved to `docs/implementation/archive/`.
