# Select school from the bundled list

1. Update onboarding so focusing the school field opens the bundled school list and typing filters it.
   Verify: the dialog offers a browsable, scrollable list and keeps search suggestions.
2. Require a list selection before saving a new school, while preserving previously stored school names.
   Verify: free-form text is rejected and existing saved-school behavior remains intact.
3. Add focused regression coverage, build the WinUI app, and run relevant tests.
   Verify: tests and build pass; archive this plan after verification.

Verified: focused onboarding tests passed (2/2), the WinUI x64 Debug build passed,
and the bundled list contains 418 schools. Four unrelated pre-existing layout
contract assertions failed in the broader test class.
