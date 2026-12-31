# Commit verified main changes and remove the integration backup

1. Inspect the complete main working tree, current remote main, and existing verification records.
   - Verify: identify the integrated improvements and completed 1.2.3 follow-up changes, preserve their source/docs/assets, and confirm the exact backup directory created by plan 229.
2. Run the current main test suite and x64 app build, then inspect the staged change set.
   - Verify: all tests and the build pass, whitespace validation passes, and only the reviewed project changes and this plan are staged.
3. Commit the changes and push main without rewriting remote history.
   - Verify: the GitHub main ref resolves to the new local commit and its tree contains the expected improvements.
4. Delete only `artifacts/backups/main-before-261006-20261230-172505` after successful remote verification, as explicitly requested by the owner.
   - Verify: resolve the directory under the project backup root, reject reparse points or unexpected targets, confirm deletion, and preserve production databases and all other backup locations.
5. Record the test/build and remote verification results and archive this plan.
   - Verify: the final main commit is present on GitHub, the requested backup directory is absent, and no changes from this task remain uncommitted. Preserve independently started branch-audit work.

## Pre-publication verification

- Fetched remote main and confirmed it matches local baseline `9e276e17110cadeb4213570d68edf9d8e8c1fc01`.
- Current main suite: 437 passed, zero failed or skipped; `artifacts/test-results/main-before-push/main-before-push.trx`.
- SDK 10.0.405; Debug/x64 solution build passed with zero warnings and errors. An initial concurrent test/build attempt shared an output file; sequential execution resolved the file-lock issue without source changes.
- Included completed 1.2.3 persistence, staged-metadata/export follow-up, documentation and generated release-source assets alongside the verified 261006 integration.
- Preserved independent plan 233 outside this commit; no branch-retirement action belongs to this task.
