# Toggle existing soft rules in rule management

## Goal

Let users switch the four existing soft scheduling rules on or off from the
rule-management page, using the same current-run values as auto-scheduling
settings. Keep mandatory rules non-editable.

## Steps

1. Show switches for SC01–SC04 in the rule list and current status in the
   detail panel. Verify the other rules remain informational.
2. Connect switches to the shared automatic-scheduling input so both pages
   display the same values. Verify filtering and selection still work.
3. Build the WinUI app and run the relevant test suite. Verify no regressions,
   then archive this plan.

## Verification

- WinUI build: passed, 0 warnings and 0 errors.
- Navigation regression tests: 52 passed, 0 failed.
- Scheduling-rules XAML XML parse and `git diff --check`: passed.
