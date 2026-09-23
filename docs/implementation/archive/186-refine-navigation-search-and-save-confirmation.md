# Refine navigation, search fields, and save confirmation

1. Inspect the saved-timetable collapse affordance and replace it with an explicit, accessible icon/label that remains available after collapse. Verify the list can always be restored.
2. Trace all circular visual elements and their parent layout constraints. Correct circular containers and centered content without changing protected timetable-grid visuals. Verify equal dimensions and clipping/alignments.
3. Apply a shared search-field treatment with a 12px minimum radius and left-aligned, vertically centered text and placeholder. Verify search controls retain their existing width behavior.
4. Add one confirmation dialog before saving a timetable using the current proposed name. Verify cancel preserves state and confirm proceeds once.
5. Remove filters from readiness issues, place scheduling-rule search and filter on one row, and restore project-info cancel to the saved-timetable list. Verify each route remains scoped to the active project.
6. Build the x64 WinUI app, run focused tests, record results, and archive this plan.
