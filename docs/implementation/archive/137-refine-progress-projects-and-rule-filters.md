# Refine Progress, Projects, and Rule Filters

## Goal

Improve scheduling progress readability, reorganize the sidebar, provide a
searchable/filterable master-detail project library, and label every scheduling
rule filter without changing underlying workflows.

## Completed work

1. Scheduling progress logs now sort by descending sequence and timestamp, so
   the newest status appears at the top.
2. Sidebar navigation is grouped into project, timetable, scheduling data,
   settings, and support sections.
   - Timetable and project-specific settings hide outside a project context.
   - Global app settings remain available.
3. The project library now uses a master-detail layout.
   - All projects are visible by default in one scrollable list.
   - Name search, academic-year filter, and semester filter combine.
   - The right preview shows academic information, department, timetable count,
     and latest activity time.
   - The last active project is marked and initially selected but is not opened
     automatically.
   - Open, delete, duplicate-source, create, and finalized collection workflows
     remain available.
4. Every scheduling-rule dropdown now has a horizontal Korean label.
5. Added navigation/UI regression assertions for all requested behavior.

## Verification

- WinUI build: passed with 0 warnings and 0 errors.
- Navigation regression tests: 39 passed.
- Full shared data test suite: 121 passed, 0 failed.
- `git diff --check`: passed (line-ending notices only).
