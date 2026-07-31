# Add Login Gate

## Assumptions
- The current development build does not need real account verification yet.
- A login screen should appear before the main shell.
- The "Skip" action should enter the existing shell without credentials for development.

## Plan
1. Route app startup through a root frame.
   - Verify: `MainWindow` opens `LoginPage` first and can navigate to `ShellPage`.
2. Add login and development skip actions to `LoginPage`.
   - Verify: login requires non-empty account and password; skip bypasses validation.
3. Preserve the existing shell/navigation behavior after entry.
   - Verify: `ShellPage` still initializes home navigation after it is shown.
4. Build and test the solution.
   - Verify: `dotnet build TimetableScheduler/TimetableScheduler.sln` and `dotnet test TimetableScheduler/TimetableScheduler.sln` complete.
5. Archive this plan.
   - Verify: move this file to `docs/implementation/archive/`.
