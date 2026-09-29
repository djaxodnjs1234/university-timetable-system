# Redesign the school onboarding dialog

1. Replace the stock dialog header and footer with the reference-style title area and a single form card.  
   Verify: title/subtitle sit above the form card, and both actions appear inside the card.
2. Use Wanted Sans only for the top title and explicitly inherit Pretendard for the description, form, and actions.  
   Verify: the title uses `DisplayTextStyle`; all other dialog content inherits `AppFontRegular`.
3. Preserve the existing optional-school and required-contact validation behavior.  
   Verify: skip closes without saving; completing requires a contact and validates a typed school selection.
4. Build x64 WinUI.  
   Verify: build completes without errors.
