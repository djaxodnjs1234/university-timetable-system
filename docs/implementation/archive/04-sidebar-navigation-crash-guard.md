# Prevent Sidebar Navigation Crashes

1. Reproduce or identify the crash boundary around sidebar navigation.
   - Verify: inspect sidebar click handling, route navigation, and app-level exception handling.
2. Add navigation-level guards so page load failures do not terminate the app.
   - Verify: failed navigation reports an error and keeps the shell alive.
3. Add app-level UI exception handling for uncaught page/loading errors.
   - Verify: unhandled UI exceptions are marked handled and surfaced to the shell.
4. Run build verification.
   - Verify: `dotnet build` succeeds, or any remaining failure is an environmental file lock.
5. Archive this plan after completion.
   - Verify: move this file to `docs/implementation/archive/`.
