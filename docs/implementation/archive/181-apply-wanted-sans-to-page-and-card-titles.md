# Apply Wanted Sans to Page and Card Titles

1. Obtain the official Wanted Sans static SemiBold font and inspect its embedded family name.  
   Verify: the bundled file is from the specified repository and the WinUI URI uses its real family name.
2. Register the font as an app asset and add a dedicated title-family resource.  
   Verify: the font is copied with Debug and packaged builds.
3. Apply the title family only to display, page-title, and card-title styles.  
   Verify: section, body, table, navigation, button, and timetable styles remain Pretendard-based.
4. Build x64 and inspect the changed style/file list, then archive this plan.  
   Verify: XAML resource resolution succeeds and no protected timetable visual file changes.
