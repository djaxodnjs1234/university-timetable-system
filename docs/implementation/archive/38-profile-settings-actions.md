# Implement profile settings actions

1. Inspect the profile flyout buttons and the left sidebar settings/navigation targets.
   - Verify: list which profile actions are already implemented, missing, duplicated, or miswired.
2. Connect useful profile actions to existing settings pages or implement small missing screens/actions.
   - Verify: every visible profile button has a real target or is removed.
3. Fix or remove the alarm settings entry based on existing app capabilities.
   - Verify: profile alarm behavior no longer points to the wrong screen.
4. Build and archive this plan.
   - Verify: `dotnet build TimetableScheduler/TimetableScheduler.sln` succeeds.

Verification:
- `dotnet build TimetableScheduler/TimetableScheduler.sln` succeeded with 0 warnings and 0 errors.
