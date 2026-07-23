# Clean Generated Files and Ignore Rules

1. Inventory all ignore files, tracked generated directories, ignored paths, and the pre-build Git status.
   - Verify: Separate build/IDE artifacts from source, configuration, assets, test fixtures, and data.
2. Replace broad or duplicate ignore entries with the minimum repository-appropriate rules.
   - Verify: WPF/WinUI source and required project files are not ignored while build and IDE artifacts are ignored.
3. Remove only confirmed generated directories from the Git index while preserving local files.
   - Verify: No source, project, asset, mock data, fixture, or required database file is staged for removal.
4. Rebuild and recheck status, ignore provenance, conflict artifacts, and required-file visibility.
   - Verify: Build succeeds, generated changes stay absent from status, and required files remain visible to Git.
5. Archive this plan after verification.
   - Verify: The archived plan and `.gitignore` are the only source-level additions for this task.
