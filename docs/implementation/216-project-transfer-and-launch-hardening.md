# Project Transfer and Launch Hardening

Assumptions: each user installs the Windows app independently. Export contains one complete project. Import always creates a new independent project, preserves existing projects and local school/contact settings, and never replaces the application's database. Keep `.db` files as the portable backup format. Existing full-workspace backups may be inspected to select a project, but are never restored over local data through the UI.

1. Implement consistent single-project backup and transactional import with fresh identifiers.
   - Verify: round-trip input, rules, preferences, runs/candidates, timetable versions, finalization and history; repeat import; existing-project preservation; corrupt/incompatible source rejection.
2. Move backup/import actions into the project list and remove the destructive settings entry.
   - Verify: selected-project backup and import-as-new wiring, clear labels, safe empty selection, and build/UI checks.
3. Fix shared timetable validation for missing hours, invalid references and room capacity while preserving editing snapshot semantics.
   - Verify: focused regressions and the complete test suite, including manual editing and existing saved timetable behavior.
4. Correct Excel teaching-hour import and document a supported sample format.
   - Verify: different credit/contact-hour values and existing workbook fixtures.
5. Harden release publishing, storage migration, error diagnostics and unsaved window closing.
   - Verify: published-component initialization, no overwrite of existing data, close confirmation, and relevant automated checks.
6. Move to supported .NET tooling if compatible with the available environment; document installation/update and support requirements.
   - Verify: restore/build/publish with supported tooling; explicitly report any external installation or real-PC verification still required.
7. Run the full current test suite, Release build/publish and isolated application checks.
   - Verify: no regression, no use of real application data, and record actual evidence and limitations.
8. Archive this plan when implementation and verification are complete.

Additional user request: prepare concise Korean activity application text for the two-person timetable development team (teammate: Ryu Seung-bin), and create a PDF containing cropped actual application screenshots as supporting evidence. Verify the PDF by rendering it. Obtain activity dates, organizer, and the user's name instead of inventing them; do not submit an external form without complete verified details.

Follow-up: use the supplied populated `major-timetable-scheduler/wpf/data/시간표.xlsx` for actual application evidence. Read its assignment data without modifying the workbook, load matching course metadata into an isolated demonstration database, and verify assignment counts before capturing the UI. Names and dates are confirmed as Eom Tae-won / Ryu Seung-bin, 2026-04-02 through 2026-12-08.

Additional compatibility regression found during verification: version-nine backups may contain blank or repeated assignment identifiers. Normalize these before adding unique indexes, retain every historical placement, and verify both timetable versions and solver candidate rows with a regression test and the real legacy backup copy.

## Implementation and verification results

- Added project-only consistent SQLite backup, private-data pruning/compaction, staged source migration/validation and transactional import with fresh project/history identifiers. Import preserves existing projects and local school/contact settings; repeated import creates another independent project. Background import does not switch an active editing workspace.
- Moved project transfer controls to the project list; removed the destructive whole-database replacement UI from settings. Imported older multi-project backups require selecting one source project.
- Added missing-hour/reference/capacity checks, stored-input-aware validation, capacity constraints in automatic scheduling, correct credit/contact-hour Excel import and a generated input template.
- Moved writable data to LocalAppData with non-destructive legacy copying; added startup/error recovery and local logs, close handling for unsaved manual changes, a Korean quick guide and a release-publishing script.
- Updated active projects and tests to .NET 10, disabled reflection-breaking trimming, enabled self-contained Windows App SDK publishing and updated native SQLite to 3.53.3. Package audit reported no vulnerable dependencies.
- Reproduced and fixed two additional real version-nine migration failures: repeated/blank assignment identifiers and duplicate project names. Focused tests failed before the fixes and passed afterwards. A real legacy backup copy imported a populated timetable with all 79 placement rows preserved.
- Final Release verification on 2026-12-08: **219 tests passed, zero failed/skipped**. The final x64 self-contained publish succeeded with no compiler/publish warnings. The release ZIP is `output/release/TIMETABLE-AI-1.1.0-win-x64.zip`; the detailed 15-page PDF is included as `사용설명서.pdf`.
- Isolated published-app checks covered initial startup/new SQLite creation, project selection, populated timetable viewing and grade/professor view switching. The supplied example workbook's 116 placements were copied into a separate demonstration database without changing the original file. Its semester label was corrected to 2026 / semester 1 following the user's correction.
- Full native file-picker completion and unsaved-close interaction could not be completed through the available UI automation. The user stopped further native input with Escape. Data transfer and preservation were verified through the actual repository/workspace implementation and regression suite; do not describe the uncompleted UI interactions as passed.
- Activity evidence and the detailed sequential user manual were completed and visually verified under archived plan 217. No external activity application was submitted; organizer, activity classification and mileage were not invented.

## Remaining pilot acceptance checks

Before giving the app to professors/TAs, run the ZIP on a second Windows PC, complete native project backup/import through both file dialogs, confirm pre-existing receiving projects remain intact, exercise save-and-close after an unsaved manual change, and print representative professor/room Excel sheets. These physical-PC checks remain open; release publishing is not proof of them.

Publisher code signing requires the owner's certificate, and actual support contact details still require the owner's information. No certificate or support identity was fabricated. This plan remains active until the outstanding pilot acceptance checks can be completed.

Follow-up on 2026-12-09: plan 219 adds beginner-first installation instructions, a four-step workflow, a synthetic example project with three populated saved timetables, the verified Microsoft Visual C++ prerequisite installer and missing dependency/font notices. The current PDF is the seven-page image-led guide from plan 218, replacing the earlier fifteen-page manual. Release 1.1.0 is built from commit 094c7cb; local packaging and automated transfer/generation checks pass. The native file-picker checks and second physical PC checks above remain unverified; the desktop was locked during the attempted additional UI verification.
