# Audit and align all screen designs

1. Capture the running app at a DPI-aware wide desktop size and inspect every route against the supplied `docs/` images and the shared design system.  
   Verify: a report classifies each reference and auxiliary screen, explicitly marking timetable interiors as protected.
2. Apply only presentation-layer corrections for confirmed mismatches, beginning with shared layout primitives and then individual non-timetable page regions.  
   Verify: navigation, data editing, scheduling, export, and backup entry points keep their existing behavior.
3. Re-capture representative routes and run build and focused test suites.  
   Verify: no timetable-grid/card/toolbar source is changed, required controls remain reachable at wide, normal, and compact sizes, and known unrelated failures are documented.
