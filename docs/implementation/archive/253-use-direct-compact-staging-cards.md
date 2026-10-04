# Use direct compact staging cards and finalize editor dialogs

1. Add a compact mode to the WPF timetable card factory and create staged cards with compact values immediately. Remove the recursive post-creation style conversion; preserve the separate staging drop target.
2. Render the WinUI change-range dialog with a custom header and explicit top-right X button and action buttons inside its content. Verify X means cancel.
3. Close advanced features when cancelling a newly created block.
4. Build both Windows app projects to verify compilation. Archive this plan after verification.

## Verification

- `dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64 --no-restore` succeeded with 0 warnings and 0 errors.
- `dotnet build wpf/TimetableScheduler.Wpf/TimetableScheduler.Wpf.csproj -c Debug --no-restore` succeeded with 0 warnings and 0 errors.
- `git diff --check` passed; only line-ending warnings were reported for existing modified files.
