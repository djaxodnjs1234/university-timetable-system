# Simplify WinUI backup and restore

## Scope and assumptions

- Scope is the WinUI backup/restore page under `TimetableScheduler/`.
- The page should not expose backup settings, automatic backup controls, retention controls, notification options, or disabled designer-only actions.
- The only supported user actions are exporting the current DB to a backup file and loading a backup file.

## Plan

1. Replace the backup/restore XAML with a focused two-action layout.
   - Verify: the screen only presents backup file export, backup file import, current DB scope, and a warning about restore replacement.
2. Remove unsupported control references from code-behind.
   - Verify: code-behind only wires export/import buttons and updates the recent file/status text.
3. Run build/tests and archive this plan.
   - Verify: WinUI build and available tests pass, then move this file to `docs/implementation/archive/`.
