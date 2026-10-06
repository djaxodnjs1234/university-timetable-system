# Large-Screen Responsive Readability

## Goal

Improve readability and layout behavior in the primary WinUI 3 application on 24-, 27-, and 32-inch desktop displays, including QHD, without changing timetable or scheduling behavior.

## Steps

1. Audit shared typography, window sizing, and page layouts for fixed or undersized text and clipped content. Verify the primary app and supported display scaling assumptions from project configuration and shared resources.
2. Implement a small, window-width-based typography scale for the WinUI app and make shared page layouts use responsive sizing where the audit identifies clipping or cramped content.
3. Build the x64 WinUI solution and inspect the resulting diff for scope and layout risks. Archive this plan after verification.

## Verification

- Confirm typography responds to the logical window size and remains at its baseline on smaller windows.
- Build `TimetableScheduler/TimetableScheduler.sln` in Debug x64.
- Review changed XAML/C# files and confirm timetable data, scheduling, and export behavior were not changed.
