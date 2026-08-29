# Finalized Timetable State Feedback

1. Render finalized-list highlighting from the row data itself rather than virtualized list-container timing.  
   Verify: the finalized row receives the accent background whenever the list is refreshed.
2. Enforce one immutable finalized timetable per project through the repository and workspace.  
   Verify: a second timetable cannot replace it, while a copied timetable remains unfinalized.
3. Disable the validation report's confirmation action whenever the project already has a finalized timetable, and add a return-to-viewer action.  
   Verify: both the finalized timetable and other timetables show a disabled confirmation button.
4. Update regression tests, run tests and build, then archive this plan.  
   Verify: all tests pass with no build warnings or errors.
