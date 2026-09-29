# Optional school onboarding input

1. Rebuild the operating-information dialog with the shared inset surface, typography, spacing, and global input styles.  
   Verify: the dialog has the same card hierarchy and 12px-rounded inputs as the rest of the app.
2. Make the school field optional while retaining the contact person as the completion requirement.  
   Verify: a blank school and a nonblank contact person can be saved; a blank contact person remains blocked.
3. Update stored completion rules and identity text for a contact-only entry.  
   Verify: the app no longer reopens onboarding after a contact-only save and the sidebar/settings display only the available value.
4. Move initial focus to the required contact field so the optional school list does not open automatically.  
   Verify: opening the dialog leaves the school dropdown closed.
5. Build x64 WinUI.  
   Verify: build completes without errors.
