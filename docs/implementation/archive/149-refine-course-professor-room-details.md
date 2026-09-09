# Refine course professor and room details

1. Make the A-section professor the representative professor.
   - Verify: the representative professor editor updates section A, and section A is read-only in advanced per-section controls.
2. Move per-section professor assignment into an advanced section and remove enrollment inputs.
   - Verify: only professor controls remain in the advanced section rows.
3. Replace the room type dropdown with a lab toggle and remove equipment information.
   - Verify: room save state and persistence use the toggle value, with no equipment UI or code-behind references.
4. Remove only the requested Excel helper text from course and room lists.
   - Verify: the two list descriptions are absent.
5. Run focused tests and build the WinUI application.
   - Verify: tests pass and the x64 build succeeds.

