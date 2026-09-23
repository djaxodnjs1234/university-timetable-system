# Fix readiness, rules, professor-time, and preview UI

1. Repair bounded panel scrolling for readiness issues and scheduling rules.  
   Verify: each list receives a finite height and scrolls inside its panel.
2. Remove the auto-schedule data recheck action and fit candidate previews to the available vertical area.  
   Verify: the obsolete button is gone and previews no longer force excessive page height.
3. Track professor-time preference edits and apply distinct state colors.  
   Verify: save remains disabled until a cell changes and each of the four states has the requested background.
4. Normalize blank Excel professor-time data to the available state.  
   Verify: imported blank cells persist as available without changing explicit states.
5. Add regression tests and run the full test suite and Debug x64 build.  
   Verify: no failures, skips, warnings, or compilation errors.
