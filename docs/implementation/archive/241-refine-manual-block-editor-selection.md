# Refine Manual Editor Selection and Block Properties

1. Move the change-scope dialog close button to the upper-right and remove its border. Verify: the X is aligned at the top-right and shows no outline.
2. Keep course names read-only and muted for selected blocks, while permitting block-structure edits and preserving those edits on save. Verify: selected course names cannot be typed into; valid structure edits update the selected course block structure.
3. Make create-new and stage-new-block actions mutually exclusive, and position the structure toggle across two columns with vertical centering. Verify: only the action for the current editor state is visible and the toggle spans two columns.
4. Clear a violation-focused timetable selection when its accordion closes, without clearing unrelated selections. Verify: expansion selects the related course and collapse clears only that selection.
5. Build the Windows app and run tests. Verify: build succeeds and all tests pass.
