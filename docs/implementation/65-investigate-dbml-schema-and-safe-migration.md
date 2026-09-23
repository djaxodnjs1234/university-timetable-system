# Investigate DBML Alignment and Plan a Safe SQLite Migration

## Purpose and boundary

This is an investigation and implementation plan only. No application code or
existing database is changed by this work.

The requested DBML source itself is not present in the repository. The target
names below are therefore transcribed from `64-align-data-model-and-winui-design.md`;
the final implementation must compare this list and its columns, keys, enum
values, and delete rules with the supplied DBML before creating a migration.
The last two approval/export/backup detail tables are explicitly marked
**DBML-name-to-confirm**, rather than silently inventing a physical schema.

## Current-state findings

### SQLite schema and persistence

- `Shared/TimetableScheduler.Data/SqliteSchema.cs` creates nine tables:
  `Courses`, `Professors`, `Rooms`, `CrossGroups`, `RetakeScenarios`,
  `AppSettings`, `SavedTimetables`, `SavedTimetableManualCrossLinks`, and
  `SavedTimetableActivities`.
- `SqliteRepository.EnsureCreated()` is an unversioned, additive migration
  sequence. It creates missing tables, adds columns, and recreates `Courses`
  or `Professors` for two legacy shapes. It has no migration ledger,
  pre-migration backup, integrity check, or recovery marker.
- `WorkspaceService` calls `EnsureCreated()` and then `Reload()` at startup.
  Its live collections are one application-wide workspace, not project-scoped.
- Normal input persistence is destructive at the table scope: `SaveAll()`
  deletes every input row from five tables and reinserts the in-memory
  `AppData` snapshot in one transaction. A project-aware repository must not
  retain that behavior for unrelated projects.
- Course, professor, and relation details are partly JSON: room lists, block
  structure, fixed slots, co-teachers, professor unavailable slots, cross
  members, schedule policy, timetable assignments, and saved snapshots.
- A saved timetable is better protected than active input: it has a JSON
  snapshot, assignment JSON, optional lunch settings, child manual-Cross rows,
  and activity rows. It is still not an immutable, versioned relational model.
- Backup/export is a direct file copy; restore overwrites the active file and
  calls `EnsureCreated()`. Pool clearing occurs, but there is no validation or
  automatic rollback copy before overwrite.

### Screen routes and data flow

`TimetableScheduler/Navigation/AppRouteRegistry.cs` registers 28 Shell routes:

| Workflow area | Routes |
|---|---|
| Project | Home, project list, new-project method/setup, readiness, project information |
| Input | Courses, professors, rooms, rules, Excel import, readiness issues |
| Scheduling | Settings, progress, failure, comparison, preview |
| Timetable | Saved list, viewer, manual edit, validation, approval, export, history |
| Settings/support | Semester policy, backup/restore, app settings, help |

All routes currently resolve the singleton `SchedulerAppContext`, which exposes
the same `WorkspaceService`. Project pages are present as UI routes but have no
`project_id` navigation contract or persistent project selection. Scheduling
results are passed through the in-memory input/results/selection view models;
approval state is an in-memory dictionary. Manual editing saves through
`WorkspaceService.SaveTimetable`, which upserts the JSON saved-timetable row.

### Existing test coverage

- `tests/TimetableScheduler.Data.Tests`: saved timetable round-trip and
  backup/replace preservation of snapshots, lunch policy, manual Cross links,
  and activities.
- `wpf/TimetableScheduler.Tests/Data`: schema evolution, `SaveAll`/`LoadAll`
  round trips, JSON fields, composite course key, XLSX round trips, and lunch
  policy/export behavior.
- `wpf/TimetableScheduler.Tests/ViewModel`: workspace persistence, input,
  candidate selection, timetable grids, manual edit/drag/undo, and navigation
  state.
- `wpf/TimetableScheduler.Tests/Solver`, `Scoring`, and `Integration`: solver
  constraints, scoring, and end-to-end solver behavior.
- There are no tests for schema-version ledger behavior, full legacy-to-target
  migration, project isolation, migration rollback, or backup integrity.

## Target-DBML correspondence (41 tables)

`Current source` means the present SQLite table/JSON field or runtime state.
`None` means there is no durable source row; migration creates no historical
record unless the supplied DBML defines a safe default. Names marked
**confirm** must be replaced by their literal DBML identifiers before coding.

| # | Target logical table | Current source | Migration disposition |
|---:|---|---|---|
| 1 | `departments` | `Courses.Department` text | Create one deterministic legacy department; retain source text as course-level department/metadata until DBML mapping is confirmed. |
| 2 | `users` | None | Create only the required local migration actor if DBML permits; do not fabricate real users. |
| 3 | `user_roles` | None | Seed no roles unless the DBML requires a system role for the migration actor. |
| 4 | `semesters` | `AppSettings.SchedulePolicyJson` and implicit workspace | Create one legacy semester with documented neutral dates/status. |
| 5 | `semester_days` | implicit day indexes in slots/assignments | Create enabled day rows for every distinct legacy day; preserve index mapping. |
| 6 | `periods` | implicit period indexes in slots/assignments | Create ordered period rows through the maximum referenced period; use DBML defaults for unknown clock times. |
| 7 | `projects` | single workspace | Create exactly one `Migrated legacy workspace` project and make it active. |
| 8 | `project_members` | None | Create only if required for the migration actor; otherwise no rows. |
| 9 | `courses` | `Courses` | Deduplicate course identity from `(Id, Department)` without discarding section-specific data. |
| 10 | `course_sections` | `Courses` composite `(Id, Section)` | One target row per legacy composite key; retain legacy ID/section mapping. |
| 11 | `course_blocks` | `BlockStructureJson`, `HoursPerWeek` | Expand ordered JSON block lengths; flag malformed/nonmatching totals. |
| 12 | `course_professors` | `ProfessorId`, `CoteachProfsJson` | Create primary and co-teaching rows; unresolved professor IDs become migration issues, never dropped. |
| 13 | `course_room_constraints` | `FixedRoomsJson`, `UnavailableRoomsJson` | Expand each list with allowed/blocked semantics and source ordering. |
| 14 | `fixed_course_slots` | `IsFixed`, `FixedSlotsJson`, school-fixed fields | Expand slots; preserve school-fixed flags/target grade in the DBML-designated fields or migration metadata. |
| 15 | `course_relations` | `CrossGroups`, `RetakeScenarios` | Expand group membership and retake rows into typed relations; retain original group ID. |
| 16 | `professors` | `Professors` | One row per legacy professor ID; retain code as a stable external/legacy key. |
| 17 | `professor_time_preferences` | `UnavailableSlotsJson` | Expand unavailable slots as hard-unavailable preferences; do not invent preferred/discouraged values. |
| 18 | `rooms` | `Rooms` | One row per legacy room ID; map `IsLab` to the agreed room type and retain capacity/import flag. |
| 19 | `room_availability` | None | Treat all rooms as available unless a DBML default requires explicit rows. |
| 20 | `scheduling_rules` | solver defaults, no DB table | Seed only canonical system rules supported by the solver and mark their origin. |
| 21 | `project_rule_settings` | `SchedulePolicyJson` | Translate supported lunch/policy settings; preserve original JSON in migration metadata for unsupported values. |
| 22 | `import_jobs` | XLSX import has no durable job | None; optional one historical migration-import record only if DBML supports it. |
| 23 | `import_mappings` | None | None. |
| 24 | `import_issues` | None | Record conversion warnings/errors created during this migration, not fictional import errors. |
| 25 | `scheduling_runs` | in-memory results only | None; legacy generated output without a saved timetable is not recoverable. |
| 26 | `scheduling_run_logs` | in-memory progress/log UI | None. |
| 27 | `schedule_candidates` | in-memory ranked solutions | None unless a candidate was explicitly saved as a timetable. |
| 28 | `candidate_assignments` | in-memory solution assignments | None; covered by migrated saved timetable versions when applicable. |
| 29 | `timetables` | `SavedTimetables` | One target timetable per legacy saved row. |
| 30 | `timetable_versions` | `SavedTimetables.CreatedAt`, `SnapshotJson` | One immutable initial version per saved timetable. |
| 31 | `timetable_assignments` | `AssignmentsJson` | Expand every saved assignment, linked to its version and legacy assignment ID. |
| 32 | `manual_cross_links` | `SavedTimetableManualCrossLinks` | Copy every link and preserve assignment references/policy type. |
| 33 | `validation_runs` | transient validation only | None; validate migrated project/version after import to create a new, clearly post-migration result. |
| 34 | `validation_issues` | transient readiness/validation only | Only migration conversion issues and post-migration validation output. |
| 35 | `approval_requests` **confirm** | in-memory approval dictionary | None; do not claim a legacy approval survived restart. |
| 36 | `approval_decisions` **confirm** | in-memory approval dictionary | None; same reason. |
| 37 | `confirmations` **confirm** | in-memory confirmation state | None; same reason. |
| 38 | `export_jobs` **confirm** | direct file export, no history | None. |
| 39 | `change_logs` | `SavedTimetableActivities` | Convert durable saved-timetable activities with a system/legacy actor. |
| 40 | `backup_records` **confirm** | backup files have no DB history | Create the pre-migration backup record only after its file and checksum succeed. |
| 41 | `migration_legacy_id_map` **confirm** | no current table | Add/use the DBML's designated migration-map facility; otherwise retain legacy keys on target rows and an implementation-owned ledger table. |

## Safe migration design

Use a copy-on-write migration, not an in-place table rewrite. On first target
startup, close pools, take a timestamped copy of the legacy database beside the
original, calculate its checksum, and migrate into a temporary database. Apply
the target schema and a monotonic migration ledger there, then import in
dependency order inside transactions. Run `foreign_key_check`, `integrity_check`,
source/target count checks, saved-timetable assignment/link checks, and a
load-through-the-solver-adapter smoke check. Only then atomically replace the
active database, retaining the original backup and a recovery marker. A failure
leaves the original database untouched; a verified replacement can be reverted
by closing pools and restoring the recorded backup.

The new repository must read the target model through a project-scoped adapter.
Keep the existing `AppData` solver snapshot as a read-only adapter until solver
tests prove equivalent behavior. Do not call legacy `SaveAll()` after project
data exists; replace it with per-project transactional writes.

## Implementation steps

1. Confirm the physical target contract before editing persistence.
   - Files: supplied DBML artifact; `docs/implementation/65-investigate-dbml-schema-and-safe-migration.md`; future `Shared/TimetableScheduler.Data/TargetSchema.cs`.
   - Data migration: reconcile all 41 literal names, columns, PK/FK/delete rules, nullable/default policy, and enum values; update the correspondence table before any SQL is authored.
   - Test: add a schema-contract test that reads/compares expected table names and required indexes; review the DBML diff explicitly.
   - Rollback: no database mutation; discard the unmerged schema draft.

2. Add migration infrastructure and recovery before adding target business tables.
   - Files: `Shared/TimetableScheduler.Data/SqliteRepository.cs`, new migration/backup/checksum services, `SqliteSchema.cs`, data test project.
   - Data migration: introduce `schema_migrations` and a migration-run/recovery marker; copy legacy DB to a timestamped backup and migrate a temporary copy, never the only live file.
   - Test: fixtures for fresh DB, every currently supported legacy schema shape, interrupted migration, corrupt temp DB, and checksum mismatch.
   - Rollback: delete only the temporary target file; on post-swap failure restore the recorded checksum-verified backup through a dedicated recovery operation.

3. Create project, calendar, and normalized input tables; import the single workspace.
   - Files: `Shared/TimetableScheduler.Data/SqliteSchema.cs`, new project/input repositories and records, `SqliteRepository.cs`, `WorkspaceService.cs`.
   - Data migration: create one legacy department/semester/project and expand courses, sections, blocks, professor links/preferences, rooms, constraints, slots, relations, and policy JSON according to rows 1-21.
   - Test: fixture count/key comparison, JSON expansion tests, duplicate-ID/section cases, malformed JSON issue capture, `foreign_key_check`, and solver-input equivalence against the legacy fixture.
   - Rollback: retain legacy file unchanged until all checks pass; restore backup if the new active file was selected.

4. Migrate saved timetables as immutable first versions and activity history.
   - Files: new timetable/version repositories, `SavedTimetableRecord.cs`, `WorkspaceService.cs`, manual/viewer selection adapters, data tests.
   - Data migration: create one timetable and initial version per `SavedTimetables` row; expand assignments and manual Cross links; import activities as change logs. Preserve snapshot JSON until a complete normalized snapshot mapping is verified.
   - Test: saved timetable fixture round trips with assignments, lunch periods, snapshot, Cross assignment IDs, activity order, and historical rendering after restart.
   - Rollback: switch repository back to the pre-migration backup; legacy rows remain available there without loss.

5. Introduce active-project context and route parameters without changing solver semantics.
   - Files: `SchedulerAppContext.cs`, `NavigationService.cs`, `AppRoute.cs`, `AppRouteRegistry.cs`, project/input/timetable page code-behind and view models.
   - Data migration: no additional row rewrite; bind all repository queries and writes to selected `project_id` created or selected in step 3.
   - Test: two-project isolation (same IDs/names allowed), route parameter propagation, selected project survives restart, and all 28 existing route registration tests remain valid or are deliberately updated.
   - Rollback: feature-gate target repository use; reopen the verified legacy backup with the old workspace implementation.

6. Persist future runs, candidates, validation, import, approval, export, audit, and backup only after the DBML contract is confirmed.
   - Files: new repositories/services plus `AutoSchedule*`, `ExcelImportPage`, `ValidationReportPage`, `ApprovalPage`, `ExportPage`, `ChangeHistoryPage`, and `BackupRestorePage`.
   - Data migration: create no fabricated historical runs, approvals, exports, or logs; preserve only durable legacy activities and record conversion issues.
   - Test: create-to-export flow, cancelled import/run, candidate-to-version flow, approval restart behavior, backup/restore into a clean location, and failed restore preservation.
   - Rollback: retain schema migration backups; disable new workflow routes/actions if their migration has not completed.

7. Remove the legacy whole-workspace write path only after full verification.
   - Files: `WorkspaceService.cs`, `SqliteRepository.cs`, affected tests and obsolete migration compatibility code.
   - Data migration: none; this is a behavior cutover after all legacy databases have a verified target migration path.
   - Test: full data, view-model, solver, WPF, and WinUI build/test suites; migration fixtures must pass before and after removal.
   - Rollback: ship the previous compatible build plus the retained backup/recovery procedure; never delete the backup during this milestone.

## Acceptance criteria

- Existing input rows, saved timetable assignments, manual Cross links, snapshots,
  lunch policy, and durable activities survive migration with documented counts
  and stable legacy identifiers.
- No migration failure overwrites the only usable user database.
- Target queries never leak rows between projects.
- Existing solver output for a representative legacy fixture remains equivalent
  through the adapter, and current tests plus new migration/isolation/recovery
  tests pass.
- The plan is archived only after all agreed implementation milestones are
  completed and verified.
