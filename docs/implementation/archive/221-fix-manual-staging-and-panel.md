# Refine Manual Block Storage and Panel

1. Derive staged card width and height from the live timetable grid, and rebuild cards after zoom or layout changes. Verify staged cards track the timetable dimensions.
2. Move drag and drop handling onto the block storage content and remove the separate `StagingDropHost` wrapper. Verify stored cards can be dragged directly to timetable cells and timetable cards can be stored.
3. Show a delete action in the inspector when a block is selected and wire it to the appropriate selected block removal command. Verify the action is hidden with no selection.
4. Adjust the editor close button and add a thin separator between the timetable editing area and the right editor panel. Verify the X button aligns with its title and the panel boundary is visible.
5. Build the Windows app and review the final diff; archive this plan after implementation.
