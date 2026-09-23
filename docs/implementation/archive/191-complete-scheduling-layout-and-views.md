# Complete scheduling layout and views

1. Reflow automatic-scheduling settings, Manual Cross selection, and progress panels.  
   Verified: form is three columns by two rows, Cross uses one selector in a vertical layout, and processing status receives the remaining height.
2. Replace the normal manual-save name dialog with direct save and save-as actions; remove validation summaries.  
   Verified: normal save is direct; save-as retains its editable, validated name dialog; validation summaries are removed.
3. Make professor availability cells fill their matrix width and repair each scoped timetable viewer mode.  
   Verified by build and code path: grade, professor, and room modes no longer fall back to the unfiltered unified timetable.
4. Add a clear finalized marker to saved timetables and run x64 build plus tests.  
   Verified: separate x64 output build succeeded with 0 warnings and 0 errors. The WPF test suite has 81 existing failures outside these WinUI changes, including 11 tests that require a missing workbook.
