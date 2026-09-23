# Screen Cleanup, Icons, and Table Navigation

1. Audit the requested pages and identify root-level scrolling pages and the project-info cancel defect.  
   Verify: document the affected pages and route cause before changing UI behavior.
2. Replace visible emoji controls with packaged SVG icons, and use borderless styling for header actions.  
   Verify: no requested UI control renders an emoji text glyph and header actions retain their click behavior.
3. Simplify the project and saved-timetable lists, including project filtering layout, status-chip removal, and list-collapse placement.  
   Verify: the primary rows align as a table and the create action remains reachable.
4. Make timetable-viewer filtering a dismissible modal and reflect active filters on its trigger.  
   Verify: opening, closing, changing filters, and rendering all work without expanding the page.
5. Repair manual-edit validation placement and scoped grade/professor rendering, then add row numbers to input-management tables.  
   Verify: scoped grids have their minimum-column sizing refreshed and tables visibly start with a number column.
6. Build the x64 application and run focused tests; archive this plan when verification is complete.  
   Verify: build/test outcomes and any pre-existing failures are recorded in the final report.
