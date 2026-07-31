# Remove keyboard shortcuts entry

## Scope and assumptions

- Scope is the WinUI keyboard shortcuts feature entry points.
- Remove the keyboard shortcuts page, route, sidebar item, and related visible shortcut hints.
- Keep general help content that is not a shortcut feature.

## Plan

1. Remove route and navigation entry points.
   - Verify: no route points to `KeyboardShortcutsPage` or `support.shortcuts`.
2. Remove the keyboard shortcuts page and visible shortcut card/hint UI.
   - Verify: searching for user-facing shortcut labels finds no active WinUI entry.
3. Run build/tests and archive this plan.
   - Verify: build/test pass and this file moves to `docs/implementation/archive/`.
