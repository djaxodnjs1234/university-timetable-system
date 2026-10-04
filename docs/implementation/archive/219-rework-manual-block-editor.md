# Rework the manual timetable block editor

1. Inspect the manual editor's block storage, selection inspector, block creation, and update paths. Verify the current model can distinguish a selected occurrence from the related course without changing timetable persistence.
2. Move the block editor into the manual timetable region as a collapsible side panel. Add independently collapsible vertical sections for block storage and the inspector.
3. Make the inspector read-only by default. Show selected block properties when a block is selected; otherwise show empty properties. Enable editing only after the appropriate action: `수정` for selection and `새로운 블럭 만들기` for no selection.
4. When saving an edited selected block, show a dialog offering occurrence-only or whole-course changes, plus the standard close button. Preserve the current data and validation behavior for each scope.
5. Add focused regression coverage, run the data test suite, build the Windows app, and archive this plan.
