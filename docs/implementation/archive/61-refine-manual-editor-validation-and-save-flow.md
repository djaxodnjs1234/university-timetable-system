# Refine Manual Editor Validation and Save Flow

1. Review the current manual-editor validation indicator and save-as behavior.  
   Verify: identify the code that made the indicator run final validation and the code that controls saved timetable names.
2. Restore the validation indicator as a non-popup current-violation view, excluding final-only retake checks; keep final validation on its dedicated button.  
   Verify: the indicator opens the violation overlay and the final-validation button is the only control that opens the final-validation dialog.
3. Remove the inline name and room-view controls, align the scope selector with toolbar buttons, remove the 100% reset button, and prompt for an editable name only when saving a copy.  
   Verify: build succeeds and a save copy uses the dialog-entered name.
4. Run the relevant build and tests, then archive this plan.  
   Verify: all selected checks pass before completion.
