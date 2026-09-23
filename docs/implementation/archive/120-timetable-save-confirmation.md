# Timetable Save Confirmation

1. Remove the list grid's inter-column spacing while its list column is collapsed.  
   Verify: the preview fills the available width with no residual gap.
2. Rename the default candidate save name to `시간표 <timestamp>`.  
   Verify: generated candidate names do not include `선택 후보`.
3. Require confirmation of the generated name before a candidate is first saved.  
   Verify: cancel leaves no saved timetable and confirm uses the displayed name.
4. Add regression checks, run tests and build, then archive this plan.  
   Verify: all tests pass with no build warnings or errors.
