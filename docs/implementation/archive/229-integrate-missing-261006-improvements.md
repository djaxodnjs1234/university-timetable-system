# Integrate missing 261006 improvements while preserving main

## Scope and safeguards

- Source: `origin/261006-update` at `4ec54739af35533f3092c4ed588d9fa2fa53aff5`.
- Baseline: `main` at `9e276e17110cadeb4213570d68edf9d8e8c1fc01`.
- Preserve .NET 10, project transfer and safe storage, migration safeguards, example provisioning, guided tours, failure explanations, architecture boundaries, and all main regression coverage.
- Preserve the existing untracked plan 228 and any concurrent user changes. Do not modify production databases, generated example databases, release artifacts, or published releases.
- Keep main's non-destructive project import behavior and publishing configuration. Port missing improvements selectively rather than replacing main with the old branch.

## Steps and verification

1. Back up the baseline source and Git history, plus pre-existing uncommitted files; identify the supported .NET 10 SDK and run baseline tests.
   - Verify: archive contents and bundle verification, recorded baseline SHA, preserved user files, and baseline test results.
2. Integrate project-specific academic levels and colors with rendering and Excel output, preserving legacy defaults and main's data transfer rules.
   - Verify: academic-level persistence, old-file compatibility, project transfer, lunch labels, and A4 print-area tests.
3. Integrate manual editor layouts, fixed-time unlock, placement guidance, and the requested warning policies while preserving main's save/finalization and manual-cross protections.
   - Verify: persisted edits and undo/redo, correct warning/error distinctions, retained main regression tests, and editor compilation.
4. Integrate candidate validation, professor inheritance, input/navigation improvements, presentation changes, and monitor-based scaling without removing main features.
   - Verify: valid/invalid candidate routing, failure explanations, project drafts and import paths, architecture tests, and UI checks with isolated data.
5. Run the complete test suite and x64 application build, inspect preservation of main-only code, and fix integration regressions.
   - Verify: tests/build pass, whitespace checks pass, and startup/navigation use a temporary database only.
6. Record the exact changes, verification, backup/restore locations, and any manual-test limits; archive this plan after completion.
   - Verify: only authorized source/test/docs changes remain and original user files are preserved.

## Implementation and preservation notes

- Integrated academic-level names/colors, timetable legends, custom-level Excel loading/export, lunch labels, and A4 landscape one-page output.
- Integrated the resizable manual editor, block properties and selectors, fixed-time unlock, placement overlays, candidate validation/logs, professor inheritance, project-creation drafts, Excel drag/drop, simplified scheduling screens, theme icons, and monitor-based size resources.
- Kept main's .NET 10 configuration, safe database path/migration, schema version and first-run behavior, non-destructive project import, guided tour, diagnostics, solver failure explanations, domain clone conventions, existing preference-scoring compatibility, and publish/release scripts.
- Combined the concurrent main changes for resumable draft saves, persisted staged blocks, strict finalization, and equivalent 1+2/2+1 blocks. Manual editor prechecks reject structural/reference damage while allowing resumable scheduling errors. Existing live-violation filtering is retained.
- Retained manual-cross exceptions in every new editor save/export precheck. Added an integration regression for saving/export-validating an existing manual cross.
- Academic levels introduce a mutable list inside the policy; copied that list in `AppData.DeepCopy` and verified session/copy independence.
- Omitted old-branch database replacement, duplicate backup/storage implementations, generated build artifacts, old project/package targets, and machine-specific publishing paths.

## Backup and verification

- Baseline backup directory: `artifacts/backups/main-before-261006-20261230-172505/`.
- `main-source.zip`: verified 578 entries, including the main solution and safe storage implementation.
- `main-history.bundle`: verified complete history of main at `9e276e17110cadeb4213570d68edf9d8e8c1fc01`.
- Preserved the pre-existing plan 228 and captured concurrent source changes before combining them in the isolated worktree.
- Used Microsoft .NET SDK 10.0.404 from a verified official archive, kept under gitignored `artifacts/tools/dotnet10`; system SDKs were unchanged.
- Baseline tests: 375 passed. Initial integration tests: 427 passed. Final combined tests including concurrent main work and the additional cross-preservation regression: 437 passed, 0 failed, 0 skipped.
- Final x64 Debug app build: 0 warnings and 0 errors. Whitespace validation passed.
- Computer Use checks on a separate example database: startup, project list, saved timetable preview, academic-level dialog and persisted addition, manual editing navigation, resizable tool panel, and property selectors rendered successfully. Production databases were not opened for these checks.
- Manual-test limits: did not exhaustively exercise every editing gesture, multi-monitor movement, file drag/drop, printer preview, or installer/release distribution.
- Apply to main only when every affected current file still matches the captured main snapshot; verify applied bytes match the tested worktree, then archive this plan.

## Completion

- Applied the verified integration to the local `main` working tree after checking every affected file against the captured concurrent-main state. All 119 source/test/asset files match the tested worktree byte for byte.
- Captured `pre-integration-working-tree.patch` and pre-existing untracked files in the backup directory immediately before applying.
- Final main whitespace validation passed. Existing user plans, release documentation work, databases, backups, package targets, and release scripts were preserved.
- No remote Git references or published releases were changed by this integration task.
