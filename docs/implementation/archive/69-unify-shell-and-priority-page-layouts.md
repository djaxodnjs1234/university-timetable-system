# Unify the Shell and Priority Page Layouts

## Scope and assumptions

- Treat the supplied mockups as visual references only. Do not implement features that exist only as text inside the images.
- Preserve the current navigation, selected-project state, scheduling, candidate promotion, timetable viewing, manual editing, and accessibility behavior.
- Reuse the existing WinUI controls and event handlers. This task changes presentation and responsive composition; it does not redesign persistence or scheduling logic.
- Wide means at least 1440 px, regular means 1000–1439 px, and narrow means below 1000 px for visual-state decisions.

## Step 1: Establish shared shell and visual primitives

**Files**

- `TimetableScheduler/Styles/Cards.xaml`
- `TimetableScheduler/Styles/Buttons.xaml`
- `TimetableScheduler/Styles/Tables.xaml`
- `TimetableScheduler/Styles/Timetable.xaml`
- `TimetableScheduler/Styles/Navigation.xaml`
- `TimetableScheduler/Controls/DataPanel.xaml`
- `TimetableScheduler/Controls/StatusBadge.xaml`
- `TimetableScheduler/Controls/StepIndicator.xaml`

**Changes**

- Standardize panel padding, table headers/rows, badges, button heights, toolbar buttons, and timetable block surfaces.
- Make the step indicator responsive while retaining text labels and accessible names.
- Keep status meaning available through text and automation properties, not color alone.

**Verify**

- Build XAML resources and inspect representative panels, tables, badges, buttons, and timetable blocks.

**Rollback**

- Revert the resource dictionaries and control XAML; no data or behavior changes are involved.

## Step 2: Align the common shell

**Files**

- `TimetableScheduler/Views/ShellPage.xaml`
- `TimetableScheduler/Views/ShellPage.xaml.cs`
- `TimetableScheduler/Controls/AppTitleBar.xaml`
- `TimetableScheduler/Controls/AppTitleBar.xaml.cs`
- `TimetableScheduler/Controls/AppSidebar.xaml`
- `TimetableScheduler/Controls/AppSidebar.xaml.cs`

**Changes**

- Present the selected project as a clear top-bar selector using the existing current-project context.
- Align global search, page context, and shell actions with the mockup hierarchy.
- Collapse the sidebar automatically at regular/narrow widths while retaining the manual toggle and all navigation destinations.
- Keep icon-only controls named and tooltipped.

**Verify**

- Navigate through all priority routes, switch projects through the existing selector behavior, and confirm sidebar selection and back navigation.

**Rollback**

- Revert shell/control XAML and the small responsive-state handlers; navigation and stored data remain unchanged.

## Step 3: Recompose the priority pages

**Files**

- `TimetableScheduler/Views/Pages/HomeDashboardPage.xaml`
- `TimetableScheduler/Views/Pages/AutoScheduleSettingsPage.xaml`
- `TimetableScheduler/Views/Pages/AutoScheduleProgressPage.xaml`
- `TimetableScheduler/Views/Pages/SolutionComparisonPage.xaml`
- `TimetableScheduler/Views/Pages/TimetableViewerPage.xaml`
- `TimetableScheduler/Views/Pages/ManualEditPage.xaml`

**Changes**

- Apply a consistent page header, action placement, panel hierarchy, table treatment, and responsive stacking.
- Keep scheduling settings, run logs, candidate selection/promotion, timetable filters, and manual-edit commands wired to their current handlers.
- Add horizontal scrolling or stacked inspector placement where tables cannot safely shrink.

**Verify**

- Exercise every existing action on each priority page and confirm no controls are clipped at wide, regular, and narrow widths.

**Rollback**

- Revert page XAML only; persisted runs, candidates, timetables, and project data are unaffected.

## Step 4: Automated and visual verification

**Files**

- Existing relevant test projects; add focused tests only if presentation changes require testable behavior.

**Checks**

- `dotnet test tests/TimetableScheduler.Data.Tests/TimetableScheduler.Data.Tests.csproj --no-restore`
- Relevant ViewModel/UI-adjacent tests.
- `dotnet build TimetableScheduler/TimetableScheduler.sln -c Debug -p:Platform=x64`
- Run the actual app and inspect home, scheduling settings/progress, candidate comparison, timetable viewer, and manual editor at wide, regular, and narrow widths.
- Confirm keyboard-accessible controls, automation names, tooltips, horizontal scrolling, and selected navigation state.

**Rollback**

- If visual verification reveals clipping or behavioral regressions, revert the affected XAML layer without modifying the data model.

## Completion criteria

- Common shell and priority pages visually follow the supplied mockup hierarchy.
- Project selector, search, step indicator, sidebar, panels, tables, badges, buttons, and timetable blocks are consistent.
- Existing functionality and accessibility remain intact.
- Tests and x64 Debug build pass, and all three window sizes are visually checked.
- Archive this plan under `docs/implementation/archive/` only after all checks pass.
