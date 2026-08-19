# Visual Parity and Interaction QA

## Scope and evidence

- Treat every supplied image as a visual reference only. Do not copy names, dates, counts, identities, or sample data into the product.
- Preserve the project-scoped SQLite model, migration safety, solver, candidate promotion, saved-timetable, and manual-edit behavior already present in the worktree.
- Validate the running WinUI application, not only XAML, at 1707x1019, 1268x739, and 692x739.

## Baseline difference log

| Screen group | Current visual gap to reference | Planned correction |
| --- | --- | --- |
| Shell | Current shell is functional but has an oversized desktop title region and weak grouping of search, context, and utility actions. | Normalize title-bar proportions, sidebar groups/selection, breadcrumbs, responsive collapse, and stage indicator. |
| Project and data input | Several pages mix editor surfaces with table pages, so filters, metrics, and inspector placement are inconsistent. | Use shared page-header, filter, table, badge, and right-detail patterns while retaining each page's existing controls. |
| Auto scheduling | Settings, progress, and comparison need the reference order: summary, settings/logs/candidates, table, then inspector. | Recompose the existing controls into that order and preserve current commands and persisted run state. |
| Timetable and validation | Viewer/editor toolbars, timetable legend, and supporting panels need consistent spacing and compact behavior. | Use shared toolbar/table/timetable styles; retain internal horizontal scroll for non-shrinkable grids and keep save/edit actions visible. |
| Auxiliary/settings pages | Less-used routes do not consistently use the same panel/table hierarchy. | Apply the shared shell and style resources, add honest empty/disabled explanations where no existing behavior exists, and avoid inventing workflows. |

## Steps

1. Capture baseline application screens and record visual differences.
   - Files: this plan and a QA capture directory under `docs/implementation/visual-qa/70/`.
   - Verify: capture each target route or closest existing route at all three requested window sizes; compare each to the matching reference composition.
   - Rollback: captures and this plan are documentation only.

2. Correct the shared shell and visual primitives first.
   - Files: `MainWindow.xaml`, `AppTitleBar.xaml(.cs)`, `AppSidebar.xaml(.cs)`, `ShellPage.xaml(.cs)`, `AppBreadcrumb`, `StepIndicator`, and shared files under `Styles/`.
   - Verify: selected navigation, project selection, global search entry point, icon names/tooltips, and shell collapse work at all widths.
   - Rollback: revert only shell/style changes; no persisted data is changed.

3. Align project and project-scoped input pages.
   - Files: project, course, professor, room, rule, import, readiness, and issue page XAML/code-behind only where required by existing bindings.
   - Verify: filters, table rows, matrix editors, issue navigation, and project-scoped save/reload flows remain operational.
   - Rollback: revert affected page layout files while retaining normalized project data.

4. Align automatic scheduling and candidate pages.
   - Files: `AutoScheduleSettingsPage`, `AutoScheduleProgressPage`, `SolutionComparisonPage`, and `SolutionPreviewPage` plus shared display controls if necessary.
   - Verify: existing run settings, progress/log display, candidate selection, and explicit timetable promotion still use persisted state.
   - Rollback: revert page presentation only; do not alter run/candidate records.

5. Align timetable, validation, and auxiliary pages.
   - Files: saved timetable, viewer, manual editor, validation, approval, export, change-history, backup, and application-setting pages; shared timetable controls/styles as needed.
   - Verify: existing selection, editing, validation, export, and safe backup/restore entry points remain reachable; unavailable capabilities remain honest rather than simulated.
   - Rollback: revert the corresponding visual layer without deleting SQLite data.

6. Repeat visual QA and run regression checks.
   - Files: focused tests only if behavior changes need coverage; capture artifacts and this plan.
   - Verify: actual route navigation and required controls are reachable at 1707x1019, 1268x739, and 692x739; run data tests, relevant view-model tests, and the x64 Debug build.
   - Completion: document resolved and remaining differences, capture locations, and archive this plan only if all required checks pass.

## Completion criteria

- The actual screenshots show the reference information hierarchy for home, scheduling settings/progress, comparison, viewer, and manual edit.
- All remaining routes use the same shell, table, panel, badge, button, and timetable vocabulary.
- No required action is clipped at the three target sizes; wide/regular pages use side inspectors and narrow pages stack or scroll them.
- No placeholder data, fake success result, new authorization flow, or SQLite reset is introduced.
