# Final Timetable Validation and Confirmation

1. Trace the saved-timetable validation path and make the report use the selected saved timetable explicitly.  
   Verify: the report receives `TimetableValidator` results for that timetable.
2. Persist one finalized timetable identifier per project and expose it through the existing workspace/context boundary.  
   Verify: confirming a second timetable replaces the first only within the same project.
3. Add the confirmation action to the validation report and a finalized visual state to the saved-timetable list.  
   Verify: validation errors block confirmation and a confirmed timetable is visibly distinct.
4. Remove the project-list last-modified-time label.  
   Verify: timetable count and project selection remain intact.
5. Add focused regression tests, run the data test suite, build the WinUI project, then archive this plan.  
   Verify: all tests pass and build has no warnings or errors.
