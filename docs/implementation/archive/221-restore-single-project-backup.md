# Restore a single project without replacing the workspace

1. Validate that the selected backup contains exactly one compatible project. Verify multi-project and invalid files are rejected before changing the working database.
2. Restore that project in a transaction, replacing a matching project ID or adding it, while preserving all other projects and app settings. Verify saved timetables, runs, and related project data remain valid.
3. Update the restore confirmation and result copy to state the precise project impact. Verify the restored project becomes active.
4. Run focused and full tests plus an x64 app build, review the diff, then archive this plan.
