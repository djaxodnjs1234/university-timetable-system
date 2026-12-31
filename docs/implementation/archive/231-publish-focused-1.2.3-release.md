# Publish the focused 1.2.3 release

The owner requested distribution of review items 1, 3, and 4 for testing on another PC. Preserve the unrelated, concurrently integrated main working-tree changes. Item 2 remains unchanged.

1. Reconstruct the already implemented focused changes in an isolated checkout from the recorded pre-integration patch and preserved new files.
   - Verify: the checkout is based on the published main baseline, contains only the authorized draft/staging/block-order changes and their documentation, and leaves the shared main working tree untouched.
2. Review the focused persistence and editor behavior, address any release-blocking defects, and run the full release tests and example verification.
   - Verify: scheduling errors can resume, staged metadata survives save/load/copy/transfer, incomplete work cannot finalize, equivalent block orders preserve saved placement times, and invalid references still refuse.
3. Commit the exact release source, build the self-contained x64 application, package the installer and compute its checksum.
   - Verify: application version and source revision, bundled example/manual/licenses and .NET runtime version match the documented release.
4. Exercise install, upgrade, repeated setup, startup and uninstall using isolated folders and databases.
   - Verify: one uninstall entry, correct files/version, working startup, and unchanged isolated data after setup/uninstall. Do not open or alter production data.
5. Publish version 1.2.3 and its installer, checksum, and constraints handout to GitHub.
   - Verify: public release/download access and asset digests. Record concrete cross-PC acceptance checks and remaining limitations, then archive completed plans.

## Source and pre-package verification

- Used isolated branch `release/v1.2.3` at `artifacts/r123`, based on main `9e276e17110cadeb4213570d68edf9d8e8c1fc01`. Applied the captured pre-integration patch and preserved new draft/staging files, then copied the completed constraints handout and release documentation.
- Excluded the concurrent 261006 integration and toolchain-verification work from this release; preserved both in the main working tree.
- Added a regression assertion for changed course/professor metadata when returning from constraint editing with staged work. Reproduced the failure, fixed staged restoration to resolve the current course, and preserved school-fixed display metadata.
- Focused release suite: 384 passed, 0 failed, 0 skipped; `artifacts/231-test-results/release-1.2.3.trx` in the primary workspace.
- Generated the bundled manual with the existing manual script. No production database was used.

## Completion

- Final source `48df041dc57635547522ac7c2d9fc1e2ec027dbb` adds the viewer's staged-work export guard; verified the rebuilt installed app after restarting its saved draft.
- Generated the final self-contained installer (117530897 bytes; SHA-256 `07bcd2daccf2bef49b2d5b9c7f630e1707e2bd81a1322f90b77f3a96d79529f2`).
- Install 1.2.2 -> upgrade 1.2.3 -> repeat setup -> uninstall passed in isolated folders, including exact version/source and unchanged canary data. Verified the actual saved staged lesson, restored card, draft summary, blocked export and blocked finalization through the installed app.
- Published the latest stable GitHub release with installer, checksum and constraints PDF. All three remote asset hashes/sizes match local files; anonymous API, download and tagged README checks passed.
- Detailed evidence and remaining physical-PC acceptance: `docs/reports/2026-12-31-release-1.2.3-verification.md`.
