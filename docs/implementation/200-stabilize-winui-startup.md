# Stabilize WinUI startup

1. Reproduce the launch failure in an isolated data directory and identify the failing exception or lifecycle phase.
   Verify: capture the launch result and diagnostic evidence without modifying the user's database.
2. Fix the confirmed startup fault and add focused regression coverage for the affected initialization path.
   Verify: the failing scenario is covered by a test or an equivalent automated check.
3. Build and launch the WinUI app with fresh and existing settings; check that onboarding and main shell remain usable.
   Verify: no unhandled exception, successful build, and relevant tests pass.
4. Archive this plan after verification.

Status (2026-09-23): Confirmed `ContentDialog.ShowAsync` was called while `RootFrame.XamlRoot` was unavailable. The dialog now opens from `RootFrame.Loaded`; the focused contract test and WinUI x64 build pass. An already-configured app instance launched after the build and reached Manual Edit. A separate fresh-data instance did not expose a UI window while that instance was running, so the fresh-onboarding visual check remains open. Manual-edit drag no longer reproduces for the user; other button exceptions need an exact message/stack and action sequence.
