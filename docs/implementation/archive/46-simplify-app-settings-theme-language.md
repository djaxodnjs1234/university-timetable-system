# Simplify app settings to theme and language

## Scope and assumptions

- Scope is the WinUI app settings page and minimal app-level preference support under `TimetableScheduler/`.
- Existing DB metrics, workspace status, and manual edit-specific options should be removed from app settings.
- Theme should be an actual app setting. Language should remain visible but only Korean is currently available.
- Add no extra settings unless they are truly app-level and already meaningful in this codebase.

## Plan

1. Inspect existing app/window theme hooks.
   - Verify: identify the smallest place to apply a selected WinUI theme.
2. Replace app settings UI with theme and language controls only.
   - Verify: no DB metrics, workspace status, or manual edit toggles remain.
3. Persist and apply the selected theme.
   - Verify: changing theme updates the main window and saved value is read on startup.
4. Run build/tests and archive this plan.
   - Verify: build/test pass and this file moves to `docs/implementation/archive/`.
