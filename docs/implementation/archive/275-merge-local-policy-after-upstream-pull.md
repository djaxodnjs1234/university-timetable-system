# Merge local policy decisions after upstream pull

1. Compare the preserved local policy backup with the current policy document.
   - Verify: Identify exactly five changed policy IDs and preserve the current heading format.
2. Reapply the five approved policy changes to `docs/policies/current-policy.md`.
   - Verify: Check each section against the backup and confirm no unrelated policy changed.
3. Run focused project tests and check the document diff.
   - Verify: Tests pass and `git diff --check` reports no errors.
4. Remove the redundant backup and archive this plan.
   - Verify: The working tree contains only the intended policy edit and archived plan.
