# Fix build and add unit tests

1. Reproduce the current build failure.
   - Verify: run the WinUI solution build and capture concrete compiler/XAML errors.
2. Fix build errors with the smallest changes that preserve the requested behavior.
   - Verify: the WinUI solution builds successfully.
3. Add focused unit tests for the non-UI logic changed recently, especially login/account/profile-supporting state and manual edit staged-block operations where practical.
   - Verify: tests compile and assert the intended behavior without relying on WinUI runtime.
4. Run available build and test commands.
   - Verify: report successful commands and any unrelated/pre-existing failures clearly.
5. Archive this plan.
   - Verify: move this file to `docs/implementation/archive/`.

## Verification

- `dotnet build TimetableScheduler/TimetableScheduler.sln -p:Platform=x64 -clp:ErrorsOnly`
- `dotnet build TimetableScheduler/TimetableScheduler.sln -p:Platform=x86 -clp:ErrorsOnly`
- `dotnet build TimetableScheduler/TimetableScheduler.sln -p:Platform=ARM64 -clp:ErrorsOnly`
- `dotnet test TimetableScheduler/TimetableScheduler.sln --no-build --logger "console;verbosity=minimal"`
