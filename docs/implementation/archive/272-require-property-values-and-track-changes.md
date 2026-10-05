# Require Course and Professor Values and Track Property Changes

## Scope

Prevent saving manual-edit property changes when the course or professor name is empty. Enable the change-save action only after an actual valid property change.

## Steps

1. Trace property-editor state, save commands, and current enablement rules. Verify: identify the original values and the actions that can persist a property change.
2. Add minimal validation and change tracking for the selected block. Verify: empty course/professor values keep save disabled; unchanged valid values keep it disabled; a valid edit enables it.
3. Build the x64 Debug app. Verify: the project compiles without errors.
