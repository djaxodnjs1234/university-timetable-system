# Export only the selected project in backup

1. Clarify the auto scheduling optimization descriptions. Verify the wording matches each scoring rule and contains no unexplained scoring term.
2. Export a consistent SQLite backup containing only the active project and its related data, without changing the working database schema or contents. Verify the exported database has one project, remains valid, and can be restored.
3. Update backup and restore screen copy to identify the exported project and accurately describe restore scope. Verify UI code uses the project scoped export path.
4. Run the relevant tests and build, inspect the diff, then archive this plan.
