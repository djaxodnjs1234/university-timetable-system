# Preview sizing and database location

1. Keep generated-candidate preview rows at their natural height instead of shrinking them to fill the panel.  
   Verify: candidate preview cells are taller and vertical overflow scrolls when necessary.
2. Reduce the saved-timetable list preview scale without changing the full timetable viewer scale.  
   Verify: the right-side list preview renders at 40%.
3. Store the active database in the user's Documents `TIMETABLE AI` folder and safely copy an existing legacy database there on first use.  
   Verify: an existing legacy database remains usable and new app runs use the shorter user-facing path.
4. Build x64 WinUI.  
   Verify: build completes without errors.
