# Align Data Model and WinUI Design

## Goal

Align the existing WinUI 3 timetable application with the supplied logical DBML model and the supplied desktop wireframes/design rules, while preserving the current solver workflow and existing local SQLite data.

## Evidence and scope

- The application is already a WinUI 3 app with a shared Domain/Data/Solver/ViewModel structure and 28 registered user routes.
- The current SQLite storage is a single workspace model. Courses, professors, rooms and constraints are stored directly, and several relation-like fields are JSON columns.
- The supplied DBML is a target logical model with 41 tables for department/user, semester/project, input data, scheduling runs/candidates, versioned timetables, validation, approval, export, audit, and backup.
- The supplied design metadata is a reference for product styling. Its embedded implementation snippets and prohibitions are not independent product requirements unless adopted below.

## Decisions required before implementation

1. Confirm whether the supplied DBML is the required physical SQLite schema or a longer-term logical target. This changes whether phase 1 is a full migration or a compatibility layer.
2. Confirm the first supported identity scope: local single administrator only, or real department users and roles. Do not expose approval/user-management UI before authentication and authorization are implemented.
3. Confirm the data migration policy for existing local data: migrate in place with a backup, import into a new project, or allow a clean reset in development builds.
4. Confirm whether Excel import/export must retain the current file formats or switch to a defined new template.

## Implementation plan

1. Freeze and characterize the current behavior before structural changes.
   - Map each current SQLite table, JSON field, view model, and route to its nearest target entity/screen.
   - Add baseline tests for loading an existing workspace, generating candidates, saving a timetable, manually editing it, and exporting it.
   - Verify: the current test suite passes and a representative local database can be opened and exported.

2. Establish data-model boundaries and migration safety.
   - Introduce schema versioning, transaction-based migrations, and automatic pre-migration backup/restore verification in `Shared/TimetableScheduler.Data`.
   - Create an explicit migration map: current `Courses` to `courses/course_sections/course_blocks`; professors to `professors/professor_time_preferences`; rooms to `rooms/room_availability`; Cross/retake data to `course_relations`; saved timetables to `timetables/timetable_versions/timetable_assignments/manual_cross_links`.
   - Preserve legacy IDs in a migration mapping table or a documented ID-conversion rule so saved assignments remain referentially valid.
   - Verify: migration is repeatable, rolls back on failure, and preserves counts/assignments from fixture databases.

3. Implement the core project-scoped persistence model.
   - Add repositories and domain records for department, semester, project, enabled days/periods, professors, rooms, courses/sections/blocks, teaching assignments, room constraints, fixed slots, relations, and per-project rule settings.
   - Make all data input, solver input, and saved timetable queries require a selected project context; replace direct application-wide collections incrementally.
   - Keep the current solver-facing snapshot as an adapter until the solver is separately refactored; do not destabilize scheduling while changing persistence.
   - Verify: two projects can contain overlapping codes/names without leakage, and each produces the same solver input expected by existing solver tests.

4. Add scheduling-run, candidate, and versioned-timetable persistence.
   - Persist run settings, logs, candidates, candidate assignments, selected candidate, timetable versions, manual edits, and validation results using the target entities.
   - Replace in-memory approval state and ad-hoc saved-timetable activity records with persisted approval, confirmation, change-log, and history records only after user scope is available.
   - Verify: closing and reopening the app retains run history, selected candidate, manual edits, versions, and validation status.

5. Refine the application shell and shared design system.
   - Keep the existing reusable `Styles`, title bar, sidebar, breadcrumbs, status bar, data panel, badges, and timetable controls; adjust them to the supplied token system rather than duplicating page-local styles.
   - Use light Mica/canvas backgrounds, opaque data surfaces, restrained navy/lime accents, compact task-page spacing, and responsive wide/standard/compact layouts.
   - Ensure every icon action has accessible naming and tooltip text; retain keyboard focus states and avoid color-only status cues.
   - Verify: shell, navigation selection, title bar/profile flyout, dialogs, controls, and compact sidebar render consistently at wide, standard, and compact widths.

6. Align screens to the agreed workflow in value order.
   - Home/project: project dashboard, recent work, readiness summary, create/copy/select project.
   - Data input: course/section, professor availability, room availability, rules, fixed slots, relations, Excel import and issue resolution.
   - Auto scheduling: configuration, progress/logs, candidate comparison, candidate preview, selection.
   - Timetable: viewer, manual editor with command bar/inspector/conflict list, validation report, approval/confirmation, export, and change history.
   - Settings: semesters, users/roles only if identity is in scope, backup/restore, and application preferences.
   - Verify: every screen reads/writes only the selected project and exposes loading, empty, validation-error, and success states.

7. Harden integrity, testing, and delivery.
   - Enforce foreign keys, unique indexes, project ownership checks, optimistic version checks for manual edits, and audit events for destructive or approval actions.
   - Add repository migration tests, project-isolation tests, page/view-model tests, accessibility checks for shared controls, and end-to-end flows for create-to-export and migration-to-restore.
   - Build the WinUI solution for x64 and run the full test suite; perform visual QA against both supplied wireframes at the three responsive widths.
   - Verify: build and tests pass, migration fixtures preserve data, and the visual QA checklist has no blocking deviations.

## Delivery sequence

Deliver in milestones: (A) migration foundation and project context, (B) project-scoped input and solver adapter, (C) run/candidate/version persistence, (D) shared design-system polish and high-value screens, (E) approval/audit/backup after identity scope is approved. Archive this plan only after all agreed milestones are implemented and verified.

## Detailed screen modification specification

The supplied screens define the intended information architecture and interaction density. They are visual/product references, not executable instructions. Existing route names should be retained where possible so bookmarks, navigation tests, and code-behind links do not break.

### Global shell and shared behavior

- Replace the fixed shell proportions with three responsive states: open sidebar for wide windows, compact sidebar for standard windows, and overlay navigation/inspector for compact windows.
- Add a project selector backed by the active `projects` row, a global search entry point, notification count, help action, and user/profile flyout. Do not show fake notification or profile data.
- Consolidate the workflow indicator into four phases: information input, auto scheduling, review/edit, and save/export. Derive the active/completed/blocked state from project readiness, latest scheduling run, selected candidate, and timetable status.
- Keep breadcrumb and selected sidebar state synchronized with `AppRouteRegistry`. Split the current broad sidebar sections into the hierarchy shown in the supplied screens without adding duplicate routes.
- Standardize page states across all screens: initial loading, no selected project, empty result, recoverable error, blocking error, unsaved changes, saved success, and permission denied.
- Verify: every route opens from the shell, active project changes refresh page data, compact navigation does not cover required actions, and no page displays sample-only user/project values.

### 1. Home / semester-project hub (`HomeDashboardPage`)

- Replace the single-workspace readiness card with a greeting and four live metrics: active projects, unresolved errors/warnings, recent generated candidates, and recent saved timetable time.
- Add a recent-project table with project name, year/semester, lifecycle status, issue counts, and last update; add quick actions for new project, Excel import, auto-schedule settings, and saved timetable.
- Add a system-alert panel sourced from unresolved validation/import/run issues, not hard-coded text.
- Preserve the current next-action logic, but make it select the next route for the active project and role.
- Data: `users`, `projects`, `semesters`, latest `validation_runs`, `validation_issues`, `scheduling_runs`, and `timetables`.
- Verify: metrics match repository queries, selecting a recent project changes project context, and each quick action opens the correct route.

### 2. Entire project list (`ProjectListPage`)

- Replace the current synthetic single `ProjectDisplayRow` with a paged project query.
- Implement year, semester, lifecycle status, and text filters plus refresh; display project name, year, term, status badge, error/warning totals, modified time, and row actions.
- Row actions: open, edit metadata, duplicate, archive/delete subject to status and permission, plus an overflow menu for secondary actions.
- Data: `projects`, `semesters`, aggregated unresolved `validation_issues`, and last `change_logs` entry.
- Verify: filters compose correctly, pagination totals are accurate, duplicate links `source_project_id`, and destructive actions require confirmation.

### 3. New project – start method (`NewProjectMethodPage`)

- Present four mutually exclusive cards: blank project, previous-semester copy, Excel start, and template start.
- Route each choice to a distinct setup state; retain the choice when navigating backward.
- Disable previous-semester/template choices only when their repositories return no available source, with a plain explanation.
- Verify: keyboard selection works, only one card is selected, and each choice reaches setup with the correct source mode.

### 4. New project – basic information and copy scope (`NewProjectSetupPage`)

- Replace optional display-only fields with required project name, academic year, semester, department, manager, and memo fields.
- For copy mode, show source project, copied item groups, time-structure option, and policy preset. For Excel/template modes, show only relevant source controls.
- Validate duplicate project names within the department/semester and validate semester dates before enabling Next.
- Save the project in `DRAFT`, then create/copy its scoped records in one transaction.
- Verify: failed creation leaves no partial project; successful creation opens readiness for the new active project.

### 5. Project readiness overview (`ProjectReadinessPage`)

- Replace prose summaries with count cards for course sections, professors, rooms, rules, fixed classes, and Excel import status.
- Show error/warning summaries, a readiness percentage with a documented calculation, automatic-scheduling eligibility, and route-specific next actions.
- Recalculate readiness from persisted issues instead of inferring it only from collection counts.
- Verify: blocking errors prevent scheduling, warnings do not unless their rule says so, and each issue summary opens the filtered destination screen.

### 6. Project information (`ProjectInfoPage`)

- Replace the current “metadata not connected” placeholder with three panels: editable basic information, immutable/audit project information, and live statistics.
- Add actions for saved timetable list, duplicate project, archive/delete project, and metadata edit; enforce lifecycle/permission restrictions.
- Data: `projects`, `semesters`, `departments`, manager `users`, aggregate project entities, and audit timestamps.
- Verify: edits persist after restart and the statistics equal the underlying project-scoped rows.

### 7. Course and section management (`CourseManagementPage`)

- Convert the current grouped card/editor presentation into a dense table with year, section, course type, search, and missing-assignment filters.
- Columns: course code/name, grade, section, type, weekly periods/block structure, enrollment, assigned professor(s), and state.
- Keep an inspector/dialog for course, section, weekly blocks, professor team, room constraints, fixed slot, and relation editing; do not construct core edit forms dynamically in code-behind.
- Data: `courses`, `course_sections`, `course_blocks`, `course_professors`, `course_room_constraints`, `fixed_course_slots`, and `course_relations`.
- Verify: a course can have multiple sections/blocks/professors without duplicated parent data and incomplete rows appear in readiness issues.

### 8. Professor availability and preferences (`ProfessorManagementPage`)

- Use a searchable professor list on the left and a detail workspace on the right.
- Add professor code, name, type, email, phone, daily/consecutive limits, memo, assigned courses, and a day-by-period preference matrix.
- Support unavailable, preferred, discouraged, and neutral states with text/icon legends and accessible keyboard editing.
- Persist preferences as rows rather than a single JSON list; remove the current assumption that only unavailable slots matter.
- Verify: matrix changes survive restart, duplicated state rows are prevented, and the solver adapter receives equivalent unavailable/preference weights.

### 9. Room and availability management (`RoomManagementPage`)

- Replace the current minimal ID/name/lab/capacity editor with a filterable table for building, code, name, room type, capacity, equipment, active state, and availability.
- Add a right inspector/dialog for equipment and day/period availability with reason text.
- Data: `rooms` and `room_availability`; translate the legacy `IsLab` flag to `room_type` during migration.
- Verify: inactive/unavailable rooms are excluded by the solver adapter and capacity/type violations appear in readiness/validation.

### 10. Scheduling rule management (`SchedulingRulesPage`)

- Reorganize rules into hard, soft, special, and relation/cross categories as tabs or filters.
- Display code, name, type, priority/weight, description, project enabled state, and overflow actions; permit editing only project settings for system rules.
- Add custom-rule creation only if the solver supports the rule; never expose a toggle that has no solver behavior.
- Data: `scheduling_rules` and `project_rule_settings`; keep `config_json` behind typed per-rule editors.
- Verify: a setting round-trips, affects the solver adapter, and its validation issue links back to the same rule.

### 11. Excel import (`ExcelImportPage`)

- Replace the current one-click whole-workspace replacement with a five-step wizard: file selection, sheet selection, column mapping, preview/validation, and import result.
- Show saved mappings, required-field validation, row-level errors/warnings, duplicate policy, and counts before committing.
- Import into the active project in a transaction; do not erase unrelated projects or existing rows without an explicit replace choice.
- Data: `import_jobs`, `import_mappings`, and `import_issues`, followed by project-scoped entity writes.
- Verify: cancelling makes no data changes, invalid rows remain reviewable, and a completed job can be audited and retried safely.

### 12. Readiness errors and warnings (`ReadinessIssuesPage`)

- Keep search/filter behavior, but adopt the supplied split layout: readiness gauge and entity completion counts on the left, actionable issue table on the right.
- Add severity tabs/counts, location, affected entity, action button, export report, and automatic-scheduling CTA.
- Route “move” actions with enough navigation parameters to preselect the affected professor/course/room/rule.
- Verify: counts match the latest completed validation run and resolved issues disappear after revalidation.

### 13. Auto-schedule settings (`AutoScheduleSettingsPage`)

- Add Top-K, time limit, diversity, existing-timetable retention, random seed, execution priority, and advanced controls shown in the detailed screen.
- Replace the four generic SC checkboxes with explicit weighted preference sliders whose values sum to 100%, with validation and reset defaults.
- Add project summary, readiness gauge, estimated candidate/time output, recent run, and run-history link.
- Persist a `scheduling_runs` record before starting; include every setting used for reproducibility.
- Verify: invalid totals block Start, generated runs use displayed settings, and rerunning with the same seed/settings is traceable.

### 14. Auto-schedule progress (`AutoScheduleProgressPage`)

- Replace the coarse status panel with overall progress, five solver stages, elapsed/remaining time, structured real-time logs, discovered candidate cards, and solver metrics.
- Persist logs incrementally and discovered candidates; support stop/cancel and safe navigation away. Treat “background” as an in-process continuation only if the app can actually guarantee it.
- Do not automatically save a candidate as a timetable when generation completes; navigate to comparison with persisted candidates.
- Verify: cancellation status persists, app restart shows the last run truthfully, and a completed run opens its own candidates rather than an in-memory list.

### 15. Candidate comparison (`SolutionComparisonPage`)

- Match the supplied table-oriented comparison: sort/filter row, best-score summary cards, candidate metric columns, selectable row, notes, and a right-side detail inspector.
- Provide the weighted score breakdown, strengths, cautions, recommendation, and two compact timetable previews from actual assignment data.
- Persist selected/kept state and candidate notes; calculate score components from the same scoring service used to rank candidates.
- Verify: selected candidate, score breakdown, warning/error counts, and preview all refer to the same `schedule_candidates.id`.

### 16. Candidate detailed preview (`SolutionPreviewPage`)

- Expand the current preview into a full timetable toolbar with previous/next candidate, zoom, time scale, grade legend, print/image export, and unified/grade/professor/room views.
- Add a right candidate summary plus a bottom issue summary grouped by conflict type.
- Change “save” semantics: selecting a candidate marks it selected; creating a saved timetable creates timetable/version/assignments explicitly.
- Verify: every preview block opens correct details, issue counts match validation, and export captures the visible candidate without mutating it.

### 17. Saved timetable list (`SavedTimetablePage`)

- Add year/semester/status filters, search, create/import actions, three summary metrics, a dense timetable list, and row actions for open/duplicate/edit/delete/export.
- Expand the right preview into details, mini timetable, and version history; display actual status (`DRAFT`, `REVIEW`, `APPROVED`, etc.).
- Replace cache keys based on the whole workspace revision with timetable/version-specific invalidation.
- Verify: pagination/filtering is stable, version history selects the requested version, and duplicate creates a new timetable lineage.

### 18. Timetable viewer (`TimetableViewerPage`)

- Match the detailed full-size grid with saved timetable/version selector, unified/grade/professor/room tabs, search/filter/zoom, print/export, and manual-edit entry.
- Add a right inspector for timetable metadata, validation summary, warnings, and attachments; keep the main grid read-only.
- Use the selected `timetable_versions` snapshot rather than falling back silently to current workspace data when a snapshot cannot be resolved.
- Verify: historical versions render deterministically and a missing/corrupt version shows an explicit error rather than mixed current data.

### 19. Manual timetable editor (`ManualEditPage`)

- Recompose the existing capable editor into the supplied command bar + timetable grid + persistent inspector/conflict panel layout.
- Retain drag/drop, block storage, Cross, swap, undo/redo, zoom, validation, save/save-as, and export behavior; move dynamically created form controls into reusable XAML controls where practical.
- Add selected-class metadata, rule conflicts, permitted move locations, saving state, and keyboard shortcuts. Replace code-behind hex colors/margins with timetable resources and visual states.
- Save each completed edit as a new `timetable_versions` row with an optimistic version check and change comment.
- Verify: undo/redo and drag preview tests remain green, conflicts update immediately, and concurrent/stale saves cannot overwrite a newer version.

### 20. Full validation report (`ValidationReportPage`)

- Add summary cards for errors, warnings, information, and elapsed validation time; add severity tabs and a table with code, message, location, related rule, and move action.
- Persist each run and issue against a candidate or timetable version; add rerun and Excel/report export actions.
- Keep readiness validation and timetable validation distinct even if they share controls.
- Verify: rerun creates a new result set, counts match table rows, and navigation selects the precise affected timetable block/entity.

### 21. Approval and confirmation (`ApprovalPage`)

- Replace the current generic form with the four-stage approval process, selected timetable/version summary, approval request, and immutable work history.
- Remove hard-coded approver choices and the in-memory approval dictionary. Populate eligible approvers from active users/roles and persist requests/decisions.
- Separate request, approve/reject, and final confirmation permissions; require comments for rejection and warning overrides.
- Verify: restart preserves status, unauthorized actions are hidden/disabled, duplicate pending requests are prevented, and confirmation locks the approved version.

### 22. Export (`ExportPage`)

- Add timetable-type checkboxes, Excel/PDF/image/print choices only where implemented, view scope, page orientation, color/legend options, filename/location, and preview.
- Persist export jobs and completion/failure status with file metadata; keep operating-system file pickers for destination access.
- Verify: each enabled format produces a readable artifact matching the selected version and disabled formats are not presented as available.

### 23. Semester settings (`SemesterSettingsPage`)

- Replace the current lunch-policy-only screen with year/semester, enabled weekdays, period number/name/start/end, and lunch-period configuration.
- Validate overlapping periods, invalid time order, duplicate period numbers, and semester changes after scheduling data exists.
- Data: `semesters`, `semester_days`, and `periods`; keep solver period conversion in one adapter.
- Verify: edited time structure renders identically in data matrices, solver inputs, timetable grids, and exports.

### 24. Users and roles (new route/page)

- Add the supplied user list and role management entry only when real identity scope is approved.
- Support active/inactive state and defined roles (`SCHOOL_ADMIN`, `DEPARTMENT_ADMIN`, `EDITOR`, `APPROVER`, `VIEWER`) with least-privilege route/action checks.
- Do not store plain passwords or invent local account recovery. Define authentication and credential storage separately.
- Verify: role changes affect access on next authorization refresh and audit events capture actor, target, and change.

### 25. Change history (`ChangeHistoryPage`)

- Replace the current simple activity list with filters for date, target, user, and text plus pagination and a detail view.
- Persist structured before/after changes for project data, timetable versions, approvals, imports, exports, and backups; redact secret or credential fields.
- Verify: every material edit creates one attributable audit entry and linked records open the correct project/version.

### 26. Backup, restore, and application settings (`BackupRestorePage`, `AppSettingsPage`)

- Add current backup summary, backup history, selected restore file validation, retention count, automatic-backup toggles, log level, and app version/install information.
- Before restore, validate schema version and integrity and create a recoverable backup of the current DB; record backup/restore history.
- Keep theme/language controls separate from data safety controls and show only supported options.
- Verify: a backup restores into a clean test location with matching entity counts/checksums, incompatible files are rejected, and failed restore leaves the current DB usable.

## Cross-screen data and navigation contracts

- Every page that reads project data receives `project_id` from the active project context; it must not infer scope from whichever rows happen to be loaded.
- Issue navigation carries entity type, entity ID, day/period, timetable/candidate version, and source validation run where applicable.
- Candidate selection flows `scheduling_run` -> `schedule_candidate` -> candidate validation -> timetable/version creation; it must not mutate a previously saved timetable implicitly.
- Manual edit flows `timetable` -> current version -> working copy -> validation -> new version; approval and export always reference an immutable version.
- Screen metrics use repository aggregate queries or a shared metrics service so the same count is not recalculated differently on each page.
- All long-running import, scheduling, validation, export, backup, and restore operations expose cancel/progress/failure states and write durable job status when the target schema provides one.

## Visual acceptance checklist

- Wide reference: 1600x900 or larger; standard reference: 1280x720; compact reference: 1000x700. No required action is clipped at any reference size.
- Main work surfaces use opaque panels, 1px neutral borders, restrained radius, and minimal shadows. Lime is reserved for current navigation, success, selected state, and primary actions.
- Tables maintain readable headers, row hover/selection, empty state, pagination/count, keyboard focus, and an overflow menu when actions exceed three.
- Timetable blocks keep consistent grade/type colors, readable subject-first hierarchy, collision/warning icons, and unchanged geometry when selected.
- All icon-only controls have a tooltip and accessible name; errors include text; focus order follows the visual order; contrast meets 4.5:1 for normal text.
- Visual QA captures each supplied screen family plus compact shell, open profile flyout, empty state, error state, and destructive confirmation.

## Out of scope until explicitly approved

- Real login, password handling, multi-user authorization, and remote synchronization.
- Replacing the scheduling algorithm solely because the storage schema changes.
- A dark theme beyond the existing resource structure if visual QA for it has not been funded.
- Destructive reset of existing SQLite data.
