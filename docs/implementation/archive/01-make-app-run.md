# Make TimetableScheduler Run

1. Reproduce the current failure by building the solution.
   - Verify: capture the first actionable compiler or restore error.
2. Fix only the code or project configuration required for the app to build.
   - Verify: the same build command progresses past the reproduced failure.
3. Run the available verification command after the fix.
   - Verify: `dotnet build` succeeds, or any remaining failure is environmental and documented.
4. Archive this plan when the task is complete.
   - Verify: the plan file is moved to `docs/implementation/archive/`.
