# School and Contact Onboarding

1. Extend the global SQLite application settings with an immutable school name and contact-person name, including a migration that preserves existing school onboarding data.  
   Verify: a new or migrated database can load and save both values.
2. Replace the first-run full-screen onboarding route with a startup modal that requires both values, provides Korean-school suggestions, and clearly states that confirmation cannot be edited.  
   Verify: the modal remains visible until valid values are saved; a completed setup opens the shell directly.
3. Show the saved school and contact person beside the upper-left brand icon, and add focused regression tests for persistence and the startup/modal contract.  
   Verify: targeted tests and the WinUI solution build pass.
4. Archive this plan after implementation and verification.  
   Verify: the archived plan documents the completed work.
