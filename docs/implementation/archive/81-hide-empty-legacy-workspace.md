# Hide Empty Legacy Workspace

1. Keep the internal legacy project only for compatibility, but exclude it from project lists when it contains no user data.
   - Verify: a new database returns no visible projects.
2. Replace the English legacy labels with Korean labels when legacy data exists.
   - Verify: an existing migrated project receives the new display name without changing its data.
3. Make the empty-state home action create a project instead of opening input management.
   - Verify: users without a visible project are directed to new-project creation.
4. Add tests, build, and run the suite.
   - Verify: all tests pass and the implementation plan is archived.
