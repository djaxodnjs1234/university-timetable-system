# Responsive Scale Restoration

## Goal

Ensure text and icon sizes track the current window width in both directions, including controls created after the initial large-window scale is applied.

## Steps

1. Trace how the current scale caches font sizes and enumerate the icon types used by the main WinUI shell. Verify the source of stale values and fixed icon sizing.
2. Preserve authored font and icon dimensions independently of applied scaling, then apply and restore them as the shell width changes and new page content loads.
3. Build the x64 WinUI project and review the focused diff.

## Verification

- Confirm the scale maps to the authored size at the minimum width, grows at large widths, and returns to the same authored size when the window shrinks.
- Confirm newly realized page content uses the same baseline and icon scaling as existing content.
- Run `dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64 --no-restore`.
