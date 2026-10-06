# Room exclusion rules and manual edit reset

1. Trace the course room pickers, persisted room exclusions, and saved timetable manual-edit baseline. Verify the current behavior and identify the exact source of each reported issue.
2. When any fixed room is selected for a course, clear all unavailable rooms and disable that picker until all fixed rooms are cleared. Verify the edit form and saved course data stay consistent.
3. Make the unavailable-room lab/non-lab presets follow later room type changes. Verify a course using the non-lab preset reflects both directions of a room type change after save and reload.
4. Reset manual editing to the saved timetable as it was loaded, including assignments, course/room input changes, and staged blocks. Verify reset after multiple edits restores the original saved state, while undo still works.
5. Update the confirmed policy with this request as evidence. Run focused tests and the current app build, then archive this plan.

Assumptions to validate in code: “select a room” means selecting any course fixed room; room type presets are persistent rules rather than a one-time selection of current room IDs; reset refers to the saved timetable loaded at entry, not a later edit checkpoint.

User clarified that changing an individual unavailable-room checkbox after selecting a room type switches to manual selection. Verified with four focused regression tests, 273/273 current Data tests, a zero-warning WinUI build, and `git diff --check`.
