# Persist Auto-Scheduling Runs and Candidates

## Goal

Persist project-scoped automatic scheduling settings, execution logs, ranked
candidates, and candidate assignments. Restore the latest run after restart and
create a saved timetable plus its initial version only after the user explicitly
selects a candidate.

## Assumptions

- The current solver remains authoritative. Candidate count, time limit, and
  random seed are applied directly. Diversity, existing-timetable retention,
  and preference weights are stored with the run and used as comparison/run
  metadata without redesigning the solver in this task.
- A completed run and its candidates are not saved timetables. Selection is an
  explicit, transactional promotion operation.
- `legacy-workspace` remains the active project until project selection is
  expanded.

## Steps

1. Add scheduling persistence schema and repository API.
   - Files: `Shared/TimetableScheduler.Data/SqliteSchema.cs`,
     `SqliteRepository.cs`, and new scheduling record models.
   - Data: create project-scoped runs, logs, candidates, candidate assignments,
     timetable versions, and version assignments in schema migration 4.
   - Safety: create the normal pre-migration backup; perform migration and
     candidate promotion in transactions; never alter existing saved rows.
   - Test: migration backup/version, settings round-trip, project isolation,
     logs/candidates/assignments round-trip, and failed promotion rollback.
   - Rollback: remove application use of the additive tables while retaining
     their data; restore the pre-migration backup only for migration failure.

2. Connect run lifecycle to the application context.
   - Files: `WorkspaceService.cs`, `SchedulerAppContext.cs`, and focused result
     restoration helpers.
   - Rules: create `RUNNING` before solving, append logs during progress, replace
     candidates on successful completion, and mark the run `COMPLETED`,
     `CANCELLED`, or `FAILED`. Restore the latest completed run on startup.
   - Test: lifecycle states and restored ranked solutions equal persisted rows.
   - Rollback: disable lifecycle calls; existing in-memory solver flow remains.

3. Complete settings, progress, and comparison interactions.
   - Files: `AutoScheduleSettingsPage.xaml(.cs)`,
     `AutoScheduleProgressPage.xaml(.cs)`, `SolutionComparisonPage.xaml(.cs)`,
     and `SolutionPreviewPage.xaml(.cs)`.
   - Rules: expose all requested settings; show persisted run/log context; do
     not call saved-timetable APIs at generation completion. Comparison restores
     after restart and provides explicit candidate selection/promotion.
   - Test: settings mapping, no auto-save after completion, explicit selection
     creates one timetable and version 1, repeated selection is idempotent.
   - Rollback: retain persisted runs and return pages to in-memory display.

4. Verify.
   - Run data and relevant ViewModel tests.
   - Run `dotnet build TimetableScheduler/TimetableScheduler.sln -c Debug -p:Platform=x64`.
   - Launch the app and confirm settings, progress completion, restart restore,
     comparison, and explicit timetable creation.
   - Archive this plan only after required checks pass.
