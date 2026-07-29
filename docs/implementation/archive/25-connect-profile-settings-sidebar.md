# Connect Profile Settings To Sidebar Routes

## Assumptions
- Profile and account settings should open the existing user management screen.
- Notification, theme, and language settings should open the existing app settings screen.
- Help should open the existing help screen.
- Logout has no matching sidebar route, so it stays non-navigating.

## Plan
1. Map profile flyout buttons to existing route keys.
   - Verify: each mapped button has an explicit route key and click handler.
2. Raise route requests from the title bar to the shell.
   - Verify: profile flyout navigation uses the same shell navigation path as other title bar actions.
3. Build the WinUI project.
   - Verify: `dotnet build TimetableScheduler/TimetableScheduler.sln` succeeds.
4. Archive this plan after verification.
   - Verify: the plan file is moved to `docs/implementation/archive/`.
