# Fix onboarding dialog and search icon geometry

1. Restore the dialog open/close event handlers referenced by the onboarding XAML.  
   Verify: `SchoolOnboardingDialog` compiles and continues to update compact action layout.
2. Set the shared AutoSuggestBox icon size used by both the query glyph and clear glyph.  
   Verify: search and X icons render at 16px.
3. Explicitly center the onboarding search text vertically.  
   Verify: placeholder and entered text sit vertically centered in the 64px field.
4. Build x64 WinUI.  
   Verify: build completes without errors.
