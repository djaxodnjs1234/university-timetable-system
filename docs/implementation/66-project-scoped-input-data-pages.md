# Project-Scoped Course, Professor, and Room Input Pages

## Goal

Implement the first project-scoped input-data slice for the existing WinUI
application. Align the course/section, professor availability/preference, and
room availability pages with the supplied reference screens while reusing the
existing Shell, navigation, styles, controls, and routes. Add readiness errors
for missing required data. Do not add UI for identity, roles, approval, or
unrelated screens.

## Assumptions

- The only selectable project currently available is the legacy project created
  by migration (`legacy-workspace`). A project selector is out of scope; the
  data services must nevertheless require and carry this project ID so later
  project selection can supply a different ID safely.
- The legacy input tables continue to support the solver during this slice.
  Normalized project-scoped tables become the source for these three pages and
  readiness checks; a later solver-adapter milestone will consume them.
- The supplied images are visual references for density, table/list layouts,
  filters, matrix editing, and wording hierarchy. They do not authorize
  unrelated global-shell, user/profile, or workflow changes.

## Steps

1. Extend the SQLite project-input schema and repository API.
   - Files: `Shared/TimetableScheduler.Data/SqliteSchema.cs`,
     `SqliteRepository.cs`, new project-input records/repository methods.
   - Data migration: create project-scoped courses, sections, blocks,
     instructor preferences, rooms, and room availability. Seed normalized rows
     from the legacy project once, preserving legacy IDs and section numbers.
   - Test: migration/round-trip, project isolation, and legacy-row preservation.
   - Rollback: leave the legacy tables untouched; restore the pre-migration
     backup if the new database must be abandoned.

2. Add an active-project context and project-scoped view-model operations.
   - Files: `SchedulerAppContext.cs`, `WorkspaceService.cs`, input display
     models/view models, readiness issue builder.
   - Data migration: no rewrite after step 1; every new query/write receives
     the active project ID.
   - Test: queries and mutations cannot read/write a different project; missing
     section/block/instructor/room availability rows produce actionable issues.
   - Rollback: stop using the normalized repository and keep legacy workspace
     behavior available.

3. Rework the three existing WinUI pages using shared styles and navigation.
   - Files: `CourseManagementPage.xaml(.cs)`,
     `ProfessorManagementPage.xaml(.cs)`, `RoomManagementPage.xaml(.cs)`, and
     only required shared controls/styles.
   - Data migration: pages edit the normalized project rows; no implicit global
     `SaveAll` call or cross-project delete is permitted.
   - Test: page/view-model tests for filters, save commands, preference matrix,
     availability matrix, and readiness navigation target; build and manual
     visual checks at wide/standard widths.
   - Rollback: retain existing routes and controls; revert only these page
     implementations while the new data remains intact.

4. Verify and archive.
   - Files: data tests, relevant view-model/UI tests, this plan.
   - Data migration: validate normalized/legacy counts and preserve backups.
   - Test: data and application test suites, x64 solution build, and the three
     reference-screen visual checklist.
   - Rollback: use the migration backup/recovery path; do not delete backups.

## Acceptance criteria

- Course parent, section, and block are separately persisted and scoped to one
  project.
- Professor day/period states persist as available, preferred, discouraged, or
  unavailable, scoped to one project.
- Room type, capacity, and day/period availability persist per project.
- The three pages display and edit only active-project rows, and readiness
  presents missing data as errors linked to the relevant route.
- Existing shared shell/styles/navigation remain in use; tests, x64 build, and
  visual QA pass.
