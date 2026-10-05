# Populate Manual Block Editor Defaults

## Scope

Give the manual block editor usable default values whenever it is initialized or loads an incomplete selected block. Use the smallest available professor and room IDs, and retain `1` for numeric defaults.

## Steps

1. Identify the editor initialization and selected-block loading paths. Verify: both new-block and edit flows reach the same default-value helper.
2. Populate missing professor and room display values from the lowest-ID available options. Verify: existing assignment values remain intact and missing values receive a deterministic default.
3. Build the x64 Debug app and run the data tests. Verify: the app compiles and existing validation behavior remains checked.
