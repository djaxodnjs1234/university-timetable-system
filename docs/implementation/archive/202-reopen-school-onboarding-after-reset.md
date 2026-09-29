# Reopen school onboarding after reset

1. Reset the school/contact identity from App Settings and immediately show the existing onboarding dialog.  
   Verify: canceling the dialog leaves the identity empty; completing it refreshes the shell identity.
2. Update the reset help text so it describes the immediate behavior.  
   Verify: the App Settings page no longer says the information is collected only at the next launch.
3. Build the x64 WinUI app.  
   Verify: the build completes without errors.
