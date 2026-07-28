# Normalize WinUI Back Navigation

## Goal

Make the global back button follow route-level navigation history instead of
raw page-visit history. In particular, after navigating `1 -> 2 -> 3 -> 2`,
pressing Back from `2` should go to `1`, not back to `3`.

## Current Behavior

- `NavigationService.Navigate(...)` calls WinUI `Frame.Navigate(...)` directly.
- WinUI `Frame` appends the current page to `BackStack` on every navigation.
- Therefore revisiting an existing route creates duplicate route entries:
  `1 -> 2 -> 3 -> 2` produces a stack that still contains `3` behind the new
  `2`.
- `NavigationService.GoBack()` calls `_frame.GoBack()`, so it follows that raw
  visit stack and can bounce between recently revisited pages.

## Desired Policy

Use single-instance route history for shell pages:

- If the target route is already in the back stack, navigate back to that
  existing route and discard pages that were above it.
- If the target route is not in the back stack, navigate normally.
- If the target route is the current route, do nothing.
- `NavigateReplacingCurrent(...)` should still replace the current transition
  and must not leave an intermediate progress/failure page behind.
- Workflow pages that intentionally need special behavior should use explicit
  replace/clear APIs, not accidental duplicate stack entries.

## Implementation Plan

1. Add route lookup helpers in `NavigationService`.
   - Map `PageStackEntry.SourcePageType` to `AppRouteDefinition` through
     `AppRouteRegistry.TryGetByPageType(...)`.
   - Verify: route lookup handles all registered shell pages.

2. Normalize `Navigate(...)` when the target route already exists in the stack.
   - Find the last matching entry in `_frame.BackStack`.
   - Remove entries above that match.
   - Call `_frame.GoBack()` to return to the existing route instead of creating a
     duplicate page.
   - Verify: `Home -> Course -> Professor -> Course -> Back` lands on `Home`.

3. Keep normal navigation unchanged for unseen routes.
   - If the route is not in the stack, call `_frame.Navigate(...)` as today.
   - Verify: `Home -> Course -> Professor -> Back` still lands on `Course`.

4. Review `NavigateReplacingCurrent(...)`.
   - Ensure it works after the normalized `Navigate(...)` path.
   - If needed, split internal helpers so replace navigation can force a new
     navigation and remove the previous entry deterministically.
   - Verify: auto-schedule progress still transitions to solution comparison
     without leaving progress behind.

5. Add a small debug/test surface if practical.
   - Prefer a focused helper method test if route-stack logic can be extracted
     without depending on WinUI `Frame`.
   - Otherwise validate through manual app smoke tests.
   - Verify: build passes and the scenarios below behave correctly.

## Manual Verification Scenarios

- `Home -> Course -> Professor -> Course -> Back` should land on `Home`.
- `Home -> Course -> Professor -> Room -> Professor -> Back` should land on
  `Course`.
- `Home -> Saved Timetable -> Timetable Viewer -> Saved Timetable -> Back`
  should land on `Home`.
- `Home -> Auto Schedule Settings -> Auto Schedule Progress -> Solution
  Comparison -> Back` should not return to progress.
- Home button should still navigate Home and leave a sensible back state.

## Success Criteria

- No more route ping-pong from duplicate shell pages.
- Back button remains enabled/disabled correctly through `NavigationChangedEventArgs`.
- No page-specific back hacks are needed for normal shell pages.
- `dotnet build TimetableScheduler/TimetableScheduler.sln` passes.

## Implemented

- `NavigationService.Navigate(...)` now checks whether the target route already
  exists in the WinUI `Frame.BackStack` before creating a new page entry.
- When the route already exists, entries above that route are removed and the
  frame goes back to the existing route entry. This changes `1 -> 2 -> 3 -> 2`
  into a stack where Back from `2` lands on `1`.
- `NavigateReplacingCurrent(...)` now has its own route-aware flow so progress
  style transitions can still remove the previous page after navigating.
- `NavigationChangedEventArgs` creation is centralized so `CanGoBack` is
  refreshed after back stack edits.

## Verification Result

- `dotnet build TimetableScheduler\TimetableScheduler.sln` passed with 0
  warnings and 0 errors.
- `dotnet test TimetableScheduler\TimetableScheduler.sln` completed
  successfully.
- `git diff --check` passed.
