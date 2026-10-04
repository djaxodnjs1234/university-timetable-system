# Refine the manual block editor side panel

1. Make the manual block editor enter and leave from the right edge with a short transition. Verify validation overlay behavior remains separate.
2. Make both editor expanders span the full panel width, rename them to `블럭 보관함` and `속성`, and collapse the storage section by default when empty.
3. Replace fixed staged-card dimensions with values derived from the active timetable grid's rendered zoom and row sizing. Verify staged cards resize when timetable zoom changes.
4. Add focused regression coverage, run the data test suite, build the Windows app, and archive this plan.
