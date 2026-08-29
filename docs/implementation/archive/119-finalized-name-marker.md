# Finalized Timetable Name Marker

1. Replace finalized-row background coloring with a name prefix marker.  
   Verify: only the finalized row shows `✅` before its name while every row keeps its normal surface color.
2. Reject emoji characters from timetable names at both the name-entry control and the workspace save boundary.  
   Verify: pasted emoji text is rejected and direct save requests cannot persist emoji names.
3. Add focused tests, run the data tests, build the WinUI project, then archive this plan.  
   Verify: all tests pass with no build warnings or errors.
