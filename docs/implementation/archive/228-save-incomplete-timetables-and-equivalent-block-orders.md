# Save incomplete timetables and accept equivalent block orders

Owner approved review items 1, 3 and 4: allow resumable saves with scheduling-rule errors and staged blocks while blocking finalization until resolved; treat 1+2 and 2+1 as equivalent. The owner explicitly excluded item 2 from this change; retain its live-display filtering. Preserve all existing user data and saved placement times.

1. Trace saved-timetable storage, editor save/load, cloning, transfer, validation and block-structure comparisons.
   - Verify: choose the smallest backward-compatible representation that preserves staged blocks and metadata through reload, copy, history and project transfer; distinguish structural invalid data from resumable scheduling errors.
2. Add failing regression coverage for saving/resuming rule violations and staged blocks, finalization refusal, and equivalent 1+2/2+1 inputs including Cross groups.
   - Verify: tests fail against the current behavior and cover real persisted round trips, not only in-memory objects.
3. Implement draft persistence and editor restoration; retain strict finalization and clear incomplete-status feedback. If approved, expose the four missing live violation categories.
   - Verify: save, reopen, staged placement, undo/redo and a subsequent valid finalization work; invalid references still refuse; existing saved files remain readable.
4. Normalize equivalent block orders in input handling and comparisons without moving existing saved assignments.
   - Verify: imported/legacy and newly entered equivalent forms work consistently; Cross compatibility remains enforced for genuinely different block structures.
5. Update current behavior documentation, run focused and complete tests plus the actual app build, and prepare the next patch release through the established publishing workflow.
   - Verify: tests and build pass; isolated data is used for app checks; release contents/source are recorded accurately and physical-PC acceptance is not claimed.
   - Owner follow-up: create a Korean PDF for the program contact containing only the actual scheduling constraints, incorporating the completed changes. Exclude source paths, implementation details, proposed policies, diagnostics/report material and developer requirements.
   - Verify: PDF includes time bands, block structures, hard constraints and soft preferences; inspect every rendered page for Korean font rendering, clipped tables and page breaks.
6. Record results and archive this plan when the authorized implementation and release work are complete.

## Constraint handout verification

- Created `output/pdf/TIMETABLE_AI_제약조건_안내.pdf` with `scripts/build-constraints-pdf.py` for the owner's contact-facing follow-up.
- Contains four A4 pages covering automatic-scheduling time bands, block compositions, mandatory constraints, exceptions, and optional preferences. Excludes code references, review proposals, installation instructions, and test/report material.
- Compared the values and exceptions with the current scheduling rules, including equivalent block orders. Re-rendered the final PDF and visually inspected all four pages; Korean glyphs, table bounds, page numbers, and page breaks are clear.
- Verified page count, A4 dimensions, required Korean text, and absence of development/report content with `pypdf`.
- This PDF follow-up is complete and included in the published 1.2.3 assets.

## Completion

- Implemented the approved items 1, 3 and 4; retained item 2's existing live-error filtering.
- Full focused release tests: 384 passed. Actual installed-app checks verified incomplete saves, staged-card restoration after restart, blocked finalization and blocked export while staged work remains.
- Published version 1.2.3 from source `48df041dc57635547522ac7c2d9fc1e2ec027dbb` through an isolated release checkout, preserving unrelated concurrent changes in main.
- Verified install/upgrade/reinstall/uninstall with preserved isolated databases, all public asset hashes and anonymous download access. See `docs/reports/2026-12-31-release-1.2.3-verification.md` for evidence and target-PC limits.
