# Complete the Project Readiness Workflow

## Scope and assumption

Treat the current `ProjectReadinessPage` (shown as "프로젝트 준비 개요") as the project-management overview mentioned in the request. The page already links to course, professor, and room input; this work completes the existing project flow without adding a new data model or changing any project data.

## Step 1: Expose the remaining workflow actions

**Files**

- `TimetableScheduler/Views/Pages/ProjectReadinessPage.xaml`

**Changes**

- Add a project-creation entry point and a compact next-actions panel for project information, Excel import, rule setup, readiness validation, and automatic-scheduling setup.
- Reuse the existing page styles and keep every action as a text-labelled, accessible button.

**Verify**

- Confirm that the overview presents the input, validation, and scheduling order without hiding the existing course, professor, or room actions.

**Rollback**

- Revert the page XAML only. No data is written by this step.

## Step 2: Connect the new action to the existing route

**Files**

- `TimetableScheduler/Views/Pages/NavigationIntent.cs`

**Changes**

- Map the new project-creation button to the existing new-project method route. Reuse existing route mappings for all other actions.

**Verify**

- Open each button target and confirm that the selected project context remains intact for project-scoped destinations.

**Rollback**

- Remove the one route mapping and its button. Existing navigation remains unchanged.

## Step 3: Build and interaction verification

**Checks**

- Run the focused data tests to guard current SQLite behavior.
- Build the x64 Debug solution.
- Launch the application and use the readiness overview buttons to open project creation, project information, Excel import, rule management, readiness issues, and auto-scheduling settings.

**Completion criteria**

- The project overview gives a clear, clickable path from input through validation to scheduling.
- All added actions use existing working pages and retain accessible labels.
- Tests and build pass.
