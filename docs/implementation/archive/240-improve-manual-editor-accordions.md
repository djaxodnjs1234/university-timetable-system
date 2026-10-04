# Improve Manual Editor Selection and Accordion Rendering

1. Trace conflict expansion to grid selection and staged-storage expansion to identify why the first display briefly shows a different state. Verify: find the exact event/state transition that causes the flash.
2. Focus the conflict's course when its accordion opens, and expand block storage when opening the editor with a selected block. Verify: the relevant timetable course is selected and the storage panel is open.
3. Show all block property fields for selected blocks while preserving valid edit/save behavior. Verify: course, grade, duration, room, kind, structure, and section count are visible for the applicable block type and save changes supported by the editor.
4. Use the grade color palette from the opposite theme for course details in violation text. Verify: configured level colors are darker in light mode and brighter in dark mode.
5. Remove the storage accordion's initial placeholder/transition flash and document its source. Verify: first opening renders final storage content directly.
6. Build the Windows app and run existing tests. Verify: compilation succeeds and tests pass.
