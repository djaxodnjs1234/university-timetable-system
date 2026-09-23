# Streamline the Project and Scheduling Flow

## Scope and assumptions

- Remove the user-facing candidate-comparison step. Keep candidate data and the candidate detail page, but open candidate 1 directly after a successful automatic-scheduling run.
- Treat the existing academic-year and semester fields as the project term. Keep the project name as a separate, globally unique label so projects can be organized and selected by year and term without accidental name collisions.
- Reuse existing saved-timetable, manual-edit, and export pages; do not change the scheduling algorithm or stored timetable data.

## Step 1: Connect the four workflow stages

**Files**

- `TimetableScheduler/Navigation/AppRoute.cs`
- `TimetableScheduler/Navigation/AppRouteRegistry.cs`
- `TimetableScheduler/Controls/AppSidebar.xaml`
- `TimetableScheduler/Controls/AppSidebar.xaml.cs`
- `TimetableScheduler/Views/Pages/AutoScheduleProgressPage.xaml.cs`
- `TimetableScheduler/Views/Pages/SolutionPreviewPage.xaml`
- `TimetableScheduler/Views/Pages/SolutionPreviewPage.xaml.cs`

**Changes**

- Remove the candidate-comparison page from user navigation and route registration.
- On successful automatic scheduling, select the first generated candidate and replace the progress page with its detail page.
- Replace the obsolete comparison-back action with a return to automatic-scheduling settings. Keep candidate navigation, explicit saving, timetable viewing, manual editing, and export behavior.

**Verify**

- A successful run goes from settings to progress to candidate 1, then can create/view a saved timetable and continue to editing/export.

**Rollback**

- Restore the comparison route, sidebar entry, and progress-page target. No candidate or timetable rows are changed by navigation.

## Step 2: Make projects term-oriented and prevent duplicate names

**Files**

- `Shared/TimetableScheduler.Data/SqliteRepository.cs`
- `TimetableScheduler/Views/Pages/NewProjectSetupPage.xaml`
- `TimetableScheduler/Views/Pages/NewProjectSetupPage.xaml.cs`
- `tests/TimetableScheduler.Data.Tests/SqliteRepositoryProjectTests.cs` (or the focused project test file)

**Changes**

- Validate a project name case-insensitively before inserting a blank or copied project, without altering existing SQLite data.
- Keep the existing academic-year and semester values as the term grouping, clarify them in the setup form, and use a term-shaped default name.
- Add repository tests for duplicate blank and copied project names plus term retention.

**Verify**

- A duplicate name produces a clear save error; a unique name persists with its selected academic year and semester.

**Rollback**

- Revert the validation and label/default-name changes. No migration or existing project row is modified.

## Step 3: Complete navigation and header presentation

**Files**

- `TimetableScheduler/Views/Pages/ProjectListPage.xaml`
- `TimetableScheduler/Views/Pages/ProjectListPage.xaml.cs`
- `TimetableScheduler/Controls/AppTitleBar.xaml`
- `TimetableScheduler/Controls/AppTitleBar.xaml.cs`
- `TimetableScheduler/Views/ShellPage.xaml.cs`

**Changes**

- Double-clicking a project selects its project scope and opens its saved timetable list rather than opening manual editing.
- Replace the fixed-header page title and breadcrumb beside the hamburger button with the active project name and term.

**Verify**

- Double-clicking a project opens the timetable list for that project; changing projects updates the header without overlap.

**Rollback**

- Revert the list-page handler and title-bar presentation changes. No project data is affected.

## Step 4: Update the professor unavailable marker

**Files**

- `Shared/TimetableScheduler.ViewModel/ProjectInputMatrixModels.cs`
- `TimetableScheduler/Controls/ProfessorPreferenceMatrix.xaml`
- focused existing matrix-model tests

**Changes**

- Show unavailable cells as `🚫` while retaining Korean text in the tooltip and accessibility name.

**Verify**

- Toggling a cell persists the existing `UNAVAILABLE` state and visible cells show the requested marker.

**Rollback**

- Restore the old display label only; preference data remains unchanged.

## Step 5: Verification and delivery

**Checks**

- Run focused repository and matrix tests plus the project data test suite.
- Build the x64 Debug solution.
- Launch the app and verify project double-click, header text, the direct candidate-1 route, candidate save/view, and the unavailable marker.

**Completion criteria**

- The visible workflow is information input → automatic scheduling → review/edit → save/export.
- The comparison page is absent from user navigation, names cannot be duplicated, project term data remains usable, and all requested navigation targets work.
