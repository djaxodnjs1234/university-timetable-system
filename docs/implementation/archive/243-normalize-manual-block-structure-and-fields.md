# Normalize Manual Block Structure and Editable Properties

1. Trace block-structure parsing, display, and save paths for new, staged, and scheduled blocks. Verify: identify every comma-separated path and every field currently ignored by save.
2. Normalize block structure input/display to plus-separated values, and keep the structure selector visible without an enable checkbox. Verify: existing comma data loads as plus text and newly edited structures round-trip.
3. Enable every requested selected-block property except course name, and persist supported values for the selected-block and whole-course save scopes. Verify: kind, section count, professor, grade, duration, rooms, and structure are editable and saved.
4. Simplify the advanced-feature toggle label and selected-state styling. Verify: it says “고급 기능” and shows a light-lime selected fill while open.
5. Build the Windows app and run tests. Verify: build succeeds and all tests pass.
