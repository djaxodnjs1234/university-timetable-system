# WinUI Migration Steps 1-8 Implementation Plan

## Objective

Implement the first eight steps of `137-winui-migration-plan.md`: connect the
WinUI app to the existing WPF functional core, replace mock scheduling data on
the main workflow pages, and support data input, readiness checks, solving,
solution comparison, solution save, and saved timetable listing.

## Scope

Included:
- Shared project references from WinUI to WPF functional projects.
- WinUI app service bootstrap.
- Real workspace-backed data pages for courses, professors, rooms, rules, and
  readiness.
- Real auto-schedule settings/progress and solver invocation.
- Real solution comparison and save flow.
- Real saved timetable list and basic preview summary.

Not included:
- Manual edit page behavior.
- Full WinUI timetable rendering controls, drag/drop, cross connector overlays,
  and zoom controls. These remain Step 9/10 work.
- New business behavior for project, login, user, notice, or approval pages.

## Steps

1. Add shared references and services.
   Verify: WinUI solution builds and can resolve WorkspaceService.

2. Add a small WinUI migration context.
   Verify: all migrated pages share the same DataInputViewModel, ResultsViewModel,
   and WorkspaceService instances.

3. Replace mock data on course/professor/room pages.
   Verify: list and detail data come from the real workspace.

4. Replace mock data on scheduling rules and readiness pages.
   Verify: diagnostics are produced from real TimetableDiagnostics.

5. Connect auto scheduling settings/progress.
   Verify: solve starts, reports status, can cancel, and stores ranked results.

6. Connect solution comparison and keep/save behavior.
   Verify: ranked solutions are listed and a selected solution saves through
   WorkspaceService.SaveTimetable.

7. Connect saved timetable listing.
   Verify: newly saved timetables appear after navigation/reload.

8. Build and test.
   Verify: `dotnet build TimetableScheduler\TimetableScheduler.sln`,
   `dotnet test wpf\TimetableScheduler.Tests`, and
   `dotnet test wpf\TimetableScheduler.Wpf.Tests` are run or any blockers are
   documented.

## Current Status

- Steps 1-8 implementation is complete for the WinUI shell workflow.
- WinUI build passed with `dotnet build TimetableScheduler\TimetableScheduler.csproj`.
- `dotnet test wpf\TimetableScheduler.Tests\TimetableScheduler.Tests.csproj`
  was run and currently fails in pre-existing WPF ViewModel/manual edit
  policy tests: 75 failed, 701 passed, 776 total.
- `dotnet test wpf\TimetableScheduler.Wpf.Tests\TimetableScheduler.Wpf.Tests.csproj`
  was run and currently fails in `ResultsViewTests.TimetableGridChip_ShowsCourseTypeProfessorAndRoomAfterRender`:
  1 failed, 45 passed, 46 total.
- The plan file is intentionally left unarchived until the failing WPF tests are
  triaged or accepted as unrelated baseline failures.

## Questions to Ask If Encountered

- If a designer-only WinUI flow asks for behavior that did not exist in WPF.
- If a page requires a new persistence model beyond the existing SQLite data.
- If a WinUI page wants to save or mutate project/user/approval state that has
  no WPF baseline.
- If a real timetable grid is required before Step 9.
