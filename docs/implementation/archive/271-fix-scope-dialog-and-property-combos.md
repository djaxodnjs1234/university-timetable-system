# Fix Scope Dialog Clipping and Property Combo Boxes

## Scope

Fix the clipped change-scope dialog and make the professor and room combo boxes in the property editor use rounded input styling that aligns exactly with their drop-downs.

## Steps

1. Locate the dialog layout and property-editor combo box styles. Verify: identify the width constraint and the template elements responsible for square input and menu alignment.
2. Update only the affected layouts and styles. Verify: the scope options fit in the dialog and professor/room controls have rounded input surfaces aligned to their menus.
3. Build the x64 Debug app. Verify: the project compiles without errors.
