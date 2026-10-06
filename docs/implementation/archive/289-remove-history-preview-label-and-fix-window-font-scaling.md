# Remove History Preview Label and Fix Window Font Scaling

## Goal

Remove the redundant history preview label and prevent text sizing from changing incorrectly when the window switches between restored and maximized states.

## Steps

1. [x] Trace the responsive typography inputs and window resize handlers to identify why font size changes across window state transitions.
   - The handlers added the sidebar width to `ShellBody` width even though the shell width already includes the sidebar.
2. [x] Remove the redundant `Past timetable preview` label from the project list.
   - Verified the source XAML no longer contains the label.
3. [x] Correct the font scaling input while preserving the existing responsive typography behavior.
   - Both resize and navigation paths now pass the shell's actual width once.
4. [x] Move this plan into the implementation archive after verification.

## Verification

- `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj` — passed, 267 tests.
- `dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64 --no-restore -m:1` — succeeded with zero warnings and errors.
- Source review confirmed both typography calls pass the shell width once and the removed label is absent.
