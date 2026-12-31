# Audit, integrate and retire all non-main branches

The owner requested ahead/behind review, preservation of worthwhile missing changes, and consolidation to main as the only local and remote branch. Preserve published releases/tags, production databases, backups and concurrent working-tree changes.

1. Capture local/remote branch tips and worktree states, create an independently verified history/source backup, and compare every non-main branch against main and the already integrated working tree.
   - Verify: all branch tips are recoverable; record exact ahead/behind counts and classify unique commits as already present, selected for integration, or intentionally excluded with reasons.
2. Review the successor changes beyond 261006 and any older branch-only changes. Integrate the useful missing behavior without reverting current .NET, data safety, draft/staging, diagnostics or UI improvements.
   - Verify: focused reproductions and regression tests cover each selected behavior; retain existing protections and avoid generated/local artifacts.
3. Reconcile the release history and current combined working tree with main, respecting the concurrent plan 232 if it advances main.
   - Verify: no concurrent edits are overwritten; exact source/content and published 1.2.3 history remain recoverable; reviewed source and documentation are committed on main.
4. Run the complete tests and x64 build, plus isolated real-app checks where affected; record the branch-by-branch decision report.
   - Verify: tests/build pass, current data handling remains safe, and the final report distinguishes merged history from selectively ported behavior.
5. Push verified main without rewriting history, then delete only the audited non-main branch refs using expected-tip guards. Detach auxiliary worktrees while preserving their files and databases.
   - Verify: GitHub default main points to the tested commit, only main remains under local/remote branch refs, release tags/assets are unchanged, and backups/worktree contents remain available.
6. Archive this plan and record final verification.
   - Verify: clean intended main working tree, archived audit/report, exact final remote refs, and explicit remaining limits.

## Verified integration

- Honored the owner's request to wait for the independent main publication task. Began integration only after plan 232 completed at main `0c69052244693ca127c50f429ba0313c3e3fe9ba` and the remote matched.
- Verified all initial branch refs in `artifacts/branch-consolidation-233/all-history.bundle`; also verified file-by-file archives of the main and two auxiliary working trees.
- Eight historical local branches are already ancestors of main. The 261001/261006 remote histories are ancestors of 1006-update_taewon; reviewed its four successor commits and selectively integrated useful missing changes while preserving current storage and draft protections.
- Kept original first-run migration 16, added migrations 17-19, and identified this unpublished development source as 1.2.4. Public 1.2.3 artifacts/tags remain unchanged.
- Full Release suite: 456 passed, 0 failed/skipped. Debug/x64 app build with SDK 10.0.405: 0 warnings/errors.
- Isolated app checks: first startup/example import, data schema 19 and retained migration 16, management checkboxes/professor status, day/night room availability controls, SC-01–04 toggles, license information and version display. No production database was used.
- Detailed branch comparison and integration decisions: `docs/reports/2026-12-31-branch-consolidation.md`.

## Completion

- Committed the verified source as `cffff5b3ce568a2dc8a8015c167319d4a170c764`, fast-forwarded main, and connected the audited release/successor parent histories as `436fbbe19075b2e8a358fcdd227441fd36c73372` without changing its tree. Pushed main normally.
- Verified every retiring branch tip is an ancestor of main. Created and verified `before-retirement.bundle` in the independent branch-consolidation backup directory.
- Detached both branch-bound auxiliary worktrees at their original HEADs; their before/after source statuses were identical and their files/databases remain present.
- Atomically deleted the four audited remote branches with exact-tip leases; removed ten already-preserved local branches. Local and remote branch lists now contain only main.
- Remote default remains main. The five published release tags retain their original targets; public 1.2.3 assets remain separate from the unpublished 1.2.4 development source.
