# Refine Manual Tool Resizing and Property Columns

1. Add the standard horizontal resize cursor to the shared panel grip. Verify: the cursor changes over the grip in both block editor and validation modes.
2. Recalculate inspector columns after the overlay finishes resizing and constrain each row to three through five columns. Verify: the count changes at width breakpoints and never falls outside the requested range.
3. Apply the same explicit header text style to validation accordions as the block storage and inspector accordions. Verify: all three headers use the same font size.
4. Build the Windows app and run the existing tests. Verify: compilation succeeds and the test suite passes.
