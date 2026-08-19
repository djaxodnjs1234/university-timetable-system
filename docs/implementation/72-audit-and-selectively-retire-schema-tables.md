# Audit and Selectively Retire Schema Tables

## Goal

Keep the current working SQLite model as the production baseline. Do not
redesign it to the proposed 16-table model merely to reduce the table count.
First establish which database contract is actually deployed, then retire only
proven-unused legacy or duplicate storage after a per-table approval.

## Current evidence

- `Shared/TimetableScheduler.Data/SqliteSchema.cs` currently declares 25
  application tables. The earlier 41-table figure is a logical target in
  `64-align-data-model-and-winui-design.md`, not the current physical schema.
- Scheduling runs, logs, candidates, candidate assignments, and timetable
  versions have repository APIs and round-trip tests. They are active features,
  not disposable table-count overhead.
- Professor time preferences and room availability are actively edited through
  project-scoped APIs and have project-isolation tests.
- Legacy input tables and `ProjectCourses`/sections/blocks currently coexist.
  The audit must determine whether the normalized rows are an active source,
  a projection, or transitional duplicate data before any deletion is allowed.

## Non-goals

- Do not drop, rename, merge, or migrate a table during the audit.
- Do not remove a user-visible feature to meet a target table count.
- Do not replace the solver or alter timetable scheduling semantics.
- Do not use the 16-table proposal as an implementation mandate; retain it only
  as a documented alternative for a future scope-reduction decision.

## Steps

1. Establish the real schema baseline.
   - Generate a table inventory from a fresh database and a representative
     existing database using `sqlite_master`, including indexes, foreign keys,
     migration versions, row counts, and on-disk size by table where available.
   - Reconcile that inventory with the historical 41-table DBML document.
     Classify every named table as physical-current, physical-legacy,
     logical-only, or absent.
   - Verify: the inventory gives one unambiguous answer to “which tables exist
     in this database version?” and is committed as a test fixture/report.

2. Build a feature-to-table ownership matrix.
   - For every physical table, record the repository read/write methods, UI
     routes or view models, solver/export/manual-edit consumers, tests, and
     recovery/backup responsibilities.
   - Assign each table exactly one classification: `keep`, `migration support`,
     `transitional duplicate`, or `candidate for retirement`.
   - Verify: each candidate for retirement has no live reader or writer, no
     required migration input, and no user-visible feature depending on it.

3. Resolve the legacy/normalized input source of truth.
   - Trace `Courses`, `Professors`, `Rooms`, `CrossGroups`, `RetakeScenarios`,
     and `AppSettings` alongside `ProjectCourses`, `ProjectCourseSections`, and
     `ProjectCourseBlocks` through save, reload, project input pages, and the
     Solver `AppData` adapter.
   - Decide per entity whether the normalized project row is the source of
     truth, a read projection, or temporary migration compatibility data. Do
     not permit both representations to be independently editable.
   - Verify: a create/edit/delete/reload flow updates the selected source once,
     and the solver receives an equivalent `AppData` snapshot without reading
     stale duplicate data.

4. Preserve active optional features unless their product scope is removed.
   - Keep scheduling-run/candidate/version tables while result comparison,
     candidate promotion, or timetable history is supported.
   - Keep professor preference and room-availability tables while their WinUI
     screens, readiness checks, and project-scoped APIs are supported.
   - Verify: the existing persistence and project-isolation tests remain green
     before and after any ownership change.

5. Produce a table-by-table retirement proposal, not a bulk rewrite.
   - For each `candidate for retirement`, state its replacement source, user
     impact, conversion rule, preconditions, data-retention period, backup,
     rollback, and exact schema migration version.
   - Require explicit product approval for every feature loss or data purge.
   - Verify: a dry-run migration proves row counts and saved timetable snapshots
     remain valid; no production database is changed by a proposal alone.

6. Implement approved retirements one at a time.
   - Add a versioned, transactional migration that first copies the database to
     a verified backup, moves data to its approved replacement, validates
     `PRAGMA foreign_key_check` and `PRAGMA integrity_check`, then commits.
   - Keep a read-only compatibility path for the retired format until fixtures
     and a real backup restore prove recovery works.
   - Verify: fresh-install, upgrade, interrupted-upgrade, backup restore,
     project isolation, saved-timetable snapshot/manual-Cross, solver, and
     relevant UI tests pass. A failed migration leaves the original database
     usable.

7. Document the resulting contract.
   - Update the schema inventory, ownership matrix, migration notes, and the
     final table count only after each approved retirement ships.
   - Archive this plan only when every approved retirement is implemented and
     verified; otherwise leave it active as the decision record.

## Initial classification to validate

| Table group | Initial classification | Reason |
|---|---|---|
| `SchemaMigrations`, `MigrationBackups` | keep | Required to upgrade and recover existing local databases. |
| `Departments`, `Semesters`, `Projects` | keep | Project boundary and migration foundation. |
| Legacy input tables and `ProjectCourses`/sections/blocks | transitional duplicate | Both exist; source-of-truth audit is required before consolidation. |
| `ProfessorTimePreferences`, `RoomAvailability` | keep | Active APIs, WinUI screens, readiness checks, and project-isolation tests. |
| `SchedulingRuns` through `TimetableVersionAssignments` | keep | Active candidate/history persistence with round-trip tests. |
| `SavedTimetables`, manual-Cross links, activities | keep | Required for saved timetable display, editing, history, and recovery. |

## Success criteria

- A table is never removed only because its count makes the schema look large.
- The team has an evidence-backed inventory and a single source of truth for
  each input entity.
- No existing user feature, saved timetable, manual Cross link, or recovery
  path is lost without explicit approval and a verified migration.
- Any future simplification reduces duplication or retired functionality, not
  essential working behavior.
