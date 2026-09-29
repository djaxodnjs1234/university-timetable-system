# Remove onboarding form card and retain responsive behavior

1. Keep the App Settings reset action available even when no school or contact has been saved.  
   Verify: reset opens the onboarding dialog from an empty initial state.
2. Remove the remaining `FormCard` layout reference after the card markup was removed.  
   Verify: the dialog compiles without a `FormCard` reference.
3. Allow the school search field and remaining content to shrink within the responsive dialog frame.  
   Verify: narrow windows do not overflow horizontally.
4. Build x64 WinUI.  
   Verify: build completes without errors.
