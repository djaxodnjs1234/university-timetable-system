# Polish Manual Editor and Timetable History

1. Inspect the WinUI manual-edit page, sidebar navigation, validation controls, and existing change-history data flow.  
   Verify: identify the affected XAML, code-behind, and persistence files without changing unrelated screens.
2. Simplify the manual-edit layout and controls: remove unused page chrome and selection text, consolidate the timetable toolbar, move saved blocks into the block editor, hide professors with no classes, and make validation a click-to-inspect status indicator.  
   Verify: build succeeds and validation contents remain reachable when violations exist.
3. Remove the global validation-report route and change the history screen to show entries for one timetable, recording supported timetable operations.  
   Verify: automated tests cover the recorded history and the selected timetable filter.
4. Run the relevant test suite and archive this plan.  
   Verify: all selected tests pass before completion.
