# Lighten sidebar labels and fit timetable height

1. Set sidebar navigation button labels to the regular embedded font weight.
   Verify: the sidebar navigation style no longer specifies semi-bold text.
2. Keep the timetable zoom at 100% while enabling row-height fitting in viewer, manual edit, and candidate preview.
   Verify: the grid uses its available content height and disables its own vertical scrollbar.
3. Give the timetable viewer a finite star-sized timetable region instead of an outer vertical scroll container.
   Verify: header, metrics, toolbar, and timetable share one viewport without page-level vertical scrolling.
4. Build the x64 WinUI application and archive this plan.
   Verify: build completes without warnings or errors.
