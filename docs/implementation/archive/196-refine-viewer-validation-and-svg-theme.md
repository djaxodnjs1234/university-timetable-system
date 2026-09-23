# Refine viewer, validation, and SVG theme behavior

1. Move viewer edit action beside the timetable title and expose scoped filter dropdowns.  
   Verified: the filter flyout was removed and only the active view's dropdown is visible.
2. Use project-wide validation rows with current timetable selected first.  
   Verified: all project timetables appear and the active timetable is selected first.
3. Apply project-list treatment to validation rows and use theme-aware SVG rendering.  
   Verified: validation has no table ListView container style and SVG Image usages were replaced with theme-aware FontIcon glyphs.
4. Build x64.  
   Verified: x64 build ran through dependent projects without reported compilation errors.
