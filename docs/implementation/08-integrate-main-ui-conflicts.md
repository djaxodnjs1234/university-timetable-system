# Integrate Main and UI Work Conflicts

1. Inspect the active merge, all unmerged index stages, rename/delete cases, ignored files, and commit intent.
   - Verify: Record every source conflict and distinguish generated `bin`/`obj` artifacts.
2. Resolve each source conflict by comparing base, `HEAD`, and `MERGE_HEAD`, preserving compatible behavior and the current project structure.
   - Verify: No source file remains unmerged and related XAML/code-behind/navigation/resource references are consistent.
3. Resolve generated-artifact conflicts without editing generated content, following the updated ignore policy.
   - Verify: No tracked `bin`/`obj` unmerged paths remain and source/project files remain intact.
4. Run static consistency checks, build the solution, and run the test suite; fix integration defects at their source.
   - Verify: No conflict markers or broken references remain, build succeeds, and tests pass.
5. Stage the integrated result, review the final diff/status, complete the merge commit, and archive this plan.
   - Verify: Zero unmerged paths, clean post-commit status, and the plan is under `docs/implementation/archive/`.
