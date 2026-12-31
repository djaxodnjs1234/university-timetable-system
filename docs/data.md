# Data

## Location

- User database: `%LOCALAPPDATA%\TimetableScheduler\data\timetable.db` (SQLite, WAL). Outside the install folder, so
  install, update and uninstall never touch it. `TIMETABLE_DATA_DIRECTORY` overrides the folder (tests, QA).
- First start copies a legacy DB (`<app>\data\timetable.db`, then `Documents\TIMETABLE AI\timetable.db`) if the new
  location is empty; originals are never deleted.
- Schema: `Shared/TimetableScheduler.Data/SqliteSchema.cs`; documented in `docs/database/current-sqlite-schema.dbml`.
  Current main version: 19 (unreleased app 1.2.4); published app 1.2.3 uses version 16. Migrations 17-19 add professor active status, course room-type exclusion rules and room unavailable slots. The first-run guide migration remains version 16. Migrations are additive; a backup is written before migrating an existing DB.
  A DB (or backup) newer than the app's version is refused.

- Files upgraded by the 1.2.4 development build require a version supporting schema 19. Keep an original project backup when testing development builds; the published 1.2.3 installer and its data format remain unchanged.

- Saved input snapshot format 2 (app 1.2.3) adds staged-block data and a draft flag inside the existing JSON. Format 1 remains readable; no database-table migration is needed. Version history, timetable copies and project transfers preserve these fields. Apps through 1.2.2 reject new format-2 snapshots instead of silently dropping staged work. Resolve scheduling errors and staged blocks before finalization; structurally invalid references still refuse saves.

## Project transfer

`SqliteRepository.ExportProject` / `ImportProject` (`SqliteProjectTransfer.cs`): import stages a copy of the source
file and runs in one transaction; the source is never modified; a same-name project gets ` (1)`, ` (2)`.

## First-run example and tutorial

`AppSettings.ExampleProjectState`: `PENDING` (DB created by this start) → `DONE` after the bundled example is
imported in the same transaction; `NOT_NEEDED` for every DB that existed before v16. The decision never depends on
project count, and deleting the example does not bring it back. `AppSettings.TutorialState`: `COMPLETED`/`SKIPPED`;
empty means the guided tour (`Tutorial/GuidedTour`) is still due. Bundled file: `Examples\example-project.db` (from
`docs/examples/2026-1학기_예시프로젝트.db`), treated as read-only.
Example content and sources: `docs/example-sources.md`.
