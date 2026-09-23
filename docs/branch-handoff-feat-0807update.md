# `feat/0807update` Branch Handoff

> Updated: 2026-08-08  
> Merge base: `main` at `f5ba07c`  
> Branch head: `e914df5` (`수동편집 화면 수정`)

This document is the source of truth for teammates and coding agents resolving conflicts with this branch. Keep the behavior described below even if a conflicting implementation uses different names or layout.

## Branch state

### Committed work

The branch is three commits ahead of `main`:

1. `f4db62d` — block-storage work and removal of the login/account/notice flow.
2. `033b17d` — manual-editor and policy-summary cleanup.
3. `e914df5` — manual-editor polish, validation separation, and persistent per-timetable activity history.

The first two commits also remove login, user management, profile flyout, and notice pages. Do not restore those pages while resolving a manual-editor or history conflict unless the product owner explicitly asks for the account flow again.

### Uncommitted work that must be included

The following change is present in the working tree and is part of this handoff:

- Change-history navigation moved from `settings.history` to `timetable.history`.
- The sidebar exposes **변경 이력** in the timetable section; it opens the currently selected timetable's history.
- `TimetableViewerPage` has a **변경 이력** button for the currently open timetable.
- `ChangeHistoryPage` no longer has a timetable picker; it only renders `Selection.SelectedTimetable`.
- Approval-page history navigation explicitly selects its timetable first.

Before merging, commit these files together so the route, sidebar, viewer button, and history page cannot become inconsistent:

- `TimetableScheduler/Controls/AppSidebar.xaml`
- `TimetableScheduler/Controls/AppSidebar.xaml.cs`
- `TimetableScheduler/Navigation/AppRoute.cs`
- `TimetableScheduler/Navigation/AppRouteRegistry.cs`
- `TimetableScheduler/Views/Pages/ApprovalPage.xaml.cs`
- `TimetableScheduler/Views/Pages/ChangeHistoryPage.xaml`
- `TimetableScheduler/Views/Pages/ChangeHistoryPage.xaml.cs`
- `TimetableScheduler/Views/Pages/TimetableViewerPage.xaml`
- `TimetableScheduler/Views/Pages/TimetableViewerPage.xaml.cs`

## Product behavior to preserve

### Manual editor

- The manual-editor page is intentionally compact: its old page header, breadcrumb, data panel, selection summary, footer selection text, inline save-name field, room view, and `100%` reset button were removed.
- The top toolbar is one line. `ManualScopeComboBox` is `150 × 40` so it aligns with the adjacent buttons.
- Professors without any scheduled class are hidden from the professor view.
- Block storage is integrated into the block editor. Keep the block-editor workflow; do not reintroduce a separate block-storage panel.
- A normal **저장** keeps the current timetable name. **다른 이름으로 저장** opens an editable dialog pre-filled with the current name. If the user keeps that name, the view model creates the next copy name.

### Validation semantics — high-priority merge invariant

There are two deliberately different validation paths. Do not merge them into one path.

| Control / path | Purpose | Retake condition | User experience |
| --- | --- | --- | --- |
| `OpenValidationStatusButton` (`❗` / `✅`) | Show current manual-edit violations | Excluded | Opens the in-page violation overlay only; never opens the final-validation dialog. |
| `RunFullValidationButton` (**최종 검증**) | Perform the full final validation | Included | Executes `ValidateAllCommand` and may open the final-validation dialog. |

Implementation rule:

- `ConflictGroups` must come from `GetManualEditVisibleConflicts(...)`.
- `ValidateAll()` must continue to use `GetFullValidationConflicts(...)`, which includes `DetectRetakeValidationConflicts()` and other final-only rules.
- The status button displays `❗` when `ConflictGroups.Count > 0`, otherwise `✅`.
- Validation-overlay rows are inspect-only; their delete action was intentionally removed.

Key files:

- `Shared/TimetableScheduler.ViewModel/Pages/ManualEditViewModel.cs`
- `TimetableScheduler/Views/Pages/ManualEditPage.xaml`
- `TimetableScheduler/Views/Pages/ManualEditPage.xaml.cs`

### Per-timetable change history

Activity history belongs to one saved timetable, not to the whole project.

1. Select a saved timetable and open **시간표 조회**.
2. Click **변경 이력**.
3. Show only that timetable's records, newest first, up to 100 rows.

If no timetable is selected, show the empty state. Do **not** silently substitute the first saved timetable. Older timetables with no persisted activity rows show one fallback **시간표 저장** record based on their original `CreatedAt` value.

The history page's row **열기** action preserves the timetable selection before navigating to its recorded route.

Persisted records are stored in `SavedTimetableActivities` with this logical shape:

```text
Id, SavedTimetableId, CreatedAt, Category, Description, RouteKey
```

`DeleteSavedTimetable` must delete associated activity rows before deleting the timetable. Backups and restores must keep the table and its rows.

Current recorded activity categories and examples:

| Category | Recorded when |
| --- | --- |
| 시간표 저장 | Automatic result is saved; manual save; or save-as copy. |
| 시간표 불러오기 | A saved timetable is opened for manual editing. |
| 수동 편집 | A class is moved, a staged block is placed or stored, or a professor is added in the block editor. |
| 교수 추가 | A professor is added from professor management while a timetable is selected. |
| 수정 요청 | An approver requests manual changes. |
| 승인 / 반려 / 확정 | Approval workflow changes the selected timetable's state. |
| 내보내기 | Excel export finishes for the selected timetable. |

Key files:

- `Shared/TimetableScheduler.Data/SavedTimetableRecord.cs`
- `Shared/TimetableScheduler.Data/SqliteSchema.cs`
- `Shared/TimetableScheduler.Data/SqliteRepository.cs`
- `Shared/TimetableScheduler.ViewModel/WorkspaceService.cs`
- `TimetableScheduler/Services/SchedulerAppContext.cs`
- `TimetableScheduler/Views/Pages/ChangeHistoryPage.xaml`
- `TimetableScheduler/Views/Pages/ChangeHistoryPage.xaml.cs`

## Conflict-resolution guidance

| Area | Files likely to conflict | Resolution rule |
| --- | --- | --- |
| Manual layout and events | `ManualEditPage.xaml`, `ManualEditPage.xaml.cs` | Keep the compact toolbar and event wiring above. Retain incoming changes only when they do not restore removed controls or make `!` run final validation. |
| Validation engine | `ManualEditViewModel.cs` | Preserve separate manual and final conflict builders. Retake validation is final-only. |
| Saved-timetable persistence | `SqliteSchema.cs`, `SqliteRepository.cs`, `WorkspaceService.cs`, `SchedulerAppContext.cs` | Preserve `SavedTimetableActivities`, per-timetable queries, deletion cleanup, and backup/restore behavior. Never replace the table with in-memory-only history. |
| Navigation | `AppRoute.cs`, `AppRouteRegistry.cs`, `AppSidebar.*`, `NavigationIntent.cs` | Keep the `timetable.history` route and the sidebar history item in the timetable section. It must render only the currently selected timetable. Integrate any incoming route additions without duplicating a page type or route key. |
| History UI | `TimetableViewerPage.*`, `ChangeHistoryPage.*`, `ApprovalPage.xaml.cs` | Entry must start from an already selected timetable. Keep the viewer button and remove the history-page picker. |
| Sidebar items | `AppSidebar.*` | **전체 검증 보고서** is intentionally absent. **변경 이력** remains in the timetable section and uses the selected timetable. |

Useful conflict checks after merging:

```powershell
rg -n "settings\.history|HistoryTimetableComboBox" TimetableScheduler Shared tests
rg -n "GetManualEditVisibleConflicts|GetFullValidationConflicts|DetectRetakeValidationConflicts" Shared\TimetableScheduler.ViewModel\Pages\ManualEditViewModel.cs
```

The first command should return no matches. The second should show both validation paths.

## Test cases

### Automated tests

Run from the repository root:

```powershell
dotnet test tests\TimetableScheduler.Data.Tests\TimetableScheduler.Data.Tests.csproj --no-restore
```

Expected result: **4 passed, 0 failed**.

| Test | What it protects |
| --- | --- |
| `FormattedTimetableExporterTests.Export_WritesWorkbookThatRoundTripsAssignmentRows` | Exported Excel rows can be imported without losing assignment data. |
| `FormattedTimetableExporterTests.Export_WritesExpectedPreviewSheetsAndHiddenDataSheet` | Export contains expected timetable sheets and hides the data sheet. |
| `SqliteRepositorySavedTimetableTests.ReplaceWith_BackupFilePreservesSavedTimetableSnapshotPolicyLunchAndManualLinks` | Backup/restore preserves snapshot, policy, lunch periods, and manual cross links. |
| `SqliteRepositorySavedTimetableTests.SavedTimetableActivities_AreStoredPerTimetableAndIncludedInBackup` | New activity history is tied to one timetable and survives backup/restore. |

Build the WinUI project with an isolated output directory when the desktop app is open and locks the normal `bin` files:

```powershell
dotnet build TimetableScheduler\TimetableScheduler.csproj --no-restore -p:Platform=x64 -p:BaseOutputPath=C:\tmp\university-timetable-build\
```

Expected result: **0 warnings, 0 errors**.

### Manual smoke tests

| Scenario | Steps | Expected result |
| --- | --- | --- |
| Status indicator | Open a manual timetable with and without an ordinary violation; click `❗` or `✅`. | The overlay says either the violation details or that no violations exist. It does not open the final-validation dialog. |
| Retake validation | Configure a retake-only conflict, then inspect `!` and run **최종 검증**. | `!` does not list the retake conflict; final validation does. |
| Saving | Click **저장**, then **다른 이름으로 저장**. | Normal save retains the current name. Save-as shows the current name and permits editing. |
| Manual toolbar | Inspect the manual editor. | No inline name field, room view, `100%` button, separate block-storage panel, selection footer, or validation delete control. |
| Professor view | Select professor view with a professor who has no scheduled class. | The unscheduled professor is absent. |
| Timetable history | Open one saved timetable in **시간표 조회**, click **변경 이력** from the viewer or sidebar, and compare it with another timetable. | Only the selected timetable's records appear; the history picker is absent and the sidebar item remains available. |
| History navigation | Click **열기** on a history row. | The corresponding page opens with the same timetable selected. |
| Legacy timetable | Open change history for a previously saved timetable with no activity rows. | A single fallback save record is shown. |

## Verification already completed

On 2026-08-08, both commands completed successfully:

- WinUI build in an isolated output directory: 0 warnings, 0 errors.
- `TimetableScheduler.Data.Tests`: 4 passed, 0 failed.

## Related implementation plans

- `docs/implementation/archive/60-polish-manual-editor-and-timetable-history.md`
- `docs/implementation/archive/61-refine-manual-editor-validation-and-save-flow.md`
- `docs/implementation/archive/62-open-timetable-history-from-saved-timetables.md`
