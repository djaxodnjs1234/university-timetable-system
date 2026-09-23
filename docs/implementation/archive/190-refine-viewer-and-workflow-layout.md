# Refine viewer and workflow layout

1. Trace timetable zoom transforms and adjust their vertical scaling behavior.  
   Verify: zoom controls change the timetable height as well as its width without altering its visual design.
2. Reorder automatic-scheduling panels so manual Cross follows the input summary, and make the professor unavailability matrix fill its detail panel.  
   Verify: desktop and narrow layouts retain hierarchy and full available width.
3. Fix the shared AutoSuggestBox template-facing style, remove requested viewer/validation UI, and suppress project context in the candidate-generation header.  
   Verify: all affected screens compile and contain no removed controls.
4. Audit header circular controls and run x64 build plus regression tests.  
   Verify: circular controls remain equal-sized and unclipped; no new failures are introduced.

## Result

- Disabled vertical row fitting for viewer and manual timetable zoom so each zoom factor changes row height and enables normal vertical scrolling.
- Grouped the automatic-scheduling input summary and Manual Cross panels in the same responsive column, placing Manual Cross immediately after the summary.
- Applied an explicit internal TextBox style to every AutoSuggestBox to carry the 12px corner radius, 16px left inset, and centered text/placeholder to the template's visible input part.
- Removed viewer error/warning count display and removed all final-validation filter controls and filter code.
- Made the professor availability matrix use the full detail-panel width and changed header 40px icon buttons to a true 20px radius circle.
- Hid breadcrumb project context explicitly on the automatic-scheduling progress route.
- x64 build passed with 0 warnings and 0 errors. Tests: 189 passed; the same 6 stale contract assertions already failing before this work remain unrelated.
