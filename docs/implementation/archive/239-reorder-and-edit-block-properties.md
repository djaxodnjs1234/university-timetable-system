# Simplify and Reorder the Manual Block Inspector

1. Remove the selected-block target caption from the inspector and its update logic. Verify: the properties accordion no longer reserves space for the caption.
2. Place section count beside block kind; at the minimum three-column layout, give block kind two columns and section count the remaining column. Keep all other fields in the responsive layout. Verify: the pair shares the first row and wider layouts continue to reflow.
3. Make every displayed property editable after entering block edit mode, including course name, while keeping the inspector read-only until Edit or Create is activated. Verify: selected timetable and staged blocks accept edits to visible fields and save the changed values.
4. Build the Windows app and run the existing tests. Verify: compilation succeeds and tests pass.
