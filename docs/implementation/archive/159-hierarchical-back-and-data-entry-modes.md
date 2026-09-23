# 159 — Hierarchical Back Navigation, Scheduling-Data Entry Modes, Project List Sorting

> On implementation, copy this file to `docs/implementation/159-hierarchical-back-and-data-entry-modes.md`
> (AGENTS.md §5), then archive it when done.

## Context

The WinUI 3 app (`TimetableScheduler/`) navigates through a single `Frame` back-stack wrapped by
`Services/NavigationService.cs`. Three problems surfaced:

1. **Project list order is not "newest first".** `ProjectListPage.ApplyFilters` sorts by
   academic year → semester → last-modified, so a project created today lands below an older
   project from a later academic year. The page's own description already promises
   "최근 작업 순서로 표시합니다".
2. **Back (상단 ←) is chronological, not hierarchical, and silently kills the creation flow.**
   `ShellPage.ShellTitleBar_BackRequested` preserves `IsTimetableCreationWorkflowActive` on only
   3 of the 6 편성 데이터 routes. Backing out of 편성 규칙 관리 / Excel 가져오기 / 준비 상태·오류 해결
   during 시간표 생성 ends the workflow: the step indicator disappears, 완료 buttons hide,
   돌아가기 buttons vanish — the flow is broken with no warning. Every other back-style button
   (`NavigationIntent.BackFallbackRoutes`) makes its own independent decision.
3. **편성 데이터 sidebar group is bound to one route.** `showDataNavigation` is
   `e.RouteKey == AppRoute.SavedTimetable`, so the group collapses the moment you click into
   교과목 관리 from it. It must instead follow the *entry mode*: hidden during 시간표 생성,
   visible when browsing data from the sidebar.

Outcome: one back rule derived from a declared screen hierarchy, one flag (`IsTimetableCreationWorkflowActive`)
that cleanly separates the two ways of reaching 편성 데이터, and a project list ordered by recency.

---

## 1. Back-navigation rules (the contract)

### 1.1 Screen hierarchy

```
project.list                                   ← root, back disabled
├─ project.new.method
│  └─ project.new.setup
├─ timetable.saved  (전체 시간표)
│  ├─ project.info
│  ├─ timetable.history
│  ├─ project.readiness  (시간표 준비)
│  │  ├─ data.courses / data.professors / data.rooms
│  │  ├─ data.rules / data.excel / data.issues        ← when 생성 흐름 active
│  │  └─ schedule.settings
│  │     ├─ schedule.progress
│  │     ├─ schedule.failure
│  │     └─ schedule.preview
│  │        └─ timetable.manual                       ← when 생성 흐름 active
│  ├─ data.courses / data.professors / data.rooms / data.rules / data.excel / data.issues
│  │                                                  ← when 생성 흐름 NOT active (사이드바 진입)
│  └─ timetable.viewer
│     ├─ timetable.manual                             ← when 생성 흐름 NOT active
│     ├─ timetable.validation
│     └─ timetable.export
└─ settings.semester / settings.backup                ← parent = timetable.saved when a project is in context
```

**Overlay routes — `settings.app`, `support.help`.** Reachable from anywhere (title bar), so they have
no fixed place in the tree. Back returns to the caller (frame stack top), falling back to `project.list`.
This is the one deliberate exception and it is the behaviour users expect from a utility page.

**Mode-dependent parents.** `data.*` and `timetable.manual` have two parents; the live value of
`SchedulerAppContext.IsTimetableCreationWorkflowActive` picks one. `timetable.saved` in
확정 시간표 모아보기 mode (`IsFinalizedTimetableCollectionActive`) has parent `project.list`.

### 1.2 Rules

| # | Rule |
|---|---|
| R1 | 상단 ← always goes to the **parent route**, never to "whatever was previously on the stack". |
| R2 | ← is **disabled only at the root** (`project.list`), not when `Frame.CanGoBack` is false. |
| R3 | If the frame's immediately preceding entry *is* the parent, use `GoBack()` so the parent's page state (scroll, selection, filters) survives; otherwise `Navigate(parent)`. |
| R4 | **The creation flow ends only when back leaves it.** `preserve = IsTimetableCreationWorkflowActive && IsCreationFlowRoute(parent)`. So ← from 편성 규칙 관리 → 시간표 준비 keeps the flow; ← from 시간표 준비 → 전체 시간표 ends it. This replaces the current 3-route allowlist. |
| R5 | Every back-style button (상단 ←, 취소, 이전, 돌아가기) runs through the same helper, so they can never disagree. |
| R6 | Sidebar clicks always exit the creation flow (unchanged) and, when moving between **siblings** (same parent, both sidebar-reachable), replace the current entry instead of pushing — so 전체 시간표 → 교과목 → 교수 → 강의실 leaves a one-entry stack and ← returns to 전체 시간표. |

### 1.3 What this fixes

- 편성 규칙 관리 / Excel 가져오기 / 준비 상태·오류 해결: ← no longer ends 시간표 생성 (R4).
- 자동 편성 설정의 취소: today it force-exits the whole workflow via a hard-coded
  `name == "CancelAutoScheduleSettingsButton"` check in `NavigationIntent`. Under R4/R5 it goes to
  시간표 준비 and keeps the flow — the user can still abandon it with one more ← from 시간표 준비.
- Sidebar-entered 교과목 관리 ← now reliably lands on 전체 시간표 instead of some leftover
  creation-flow screen (R1 + R6).
- ← disabled state no longer flickers with stack depth (R2).

---

## 2. Implementation

### 2.1 New: `TimetableScheduler/Navigation/AppBackPolicy.cs`

Single source of truth. Pure static, no UI dependencies.

```csharp
public static class AppBackPolicy
{
    // Encodes §1.1. Returns null for project.list (root) and for the overlay routes.
    public static string? GetParentRoute(string? routeKey, bool isCreationFlowActive, bool isFinalizedCollection);

    // settings.app, support.help
    public static bool IsOverlayRoute(string? routeKey);

    // data.courses/professors/rooms/rules/excel/issues
    public static bool IsSchedulingDataRoute(string? routeKey);

    // project.readiness + data.* + schedule.* + timetable.manual  → R4
    public static bool IsCreationFlowRoute(string? routeKey);

    // R6: same parent and both reachable from the sidebar
    public static bool IsSidebarSiblingNavigation(string? currentRoute, string targetRoute);
}
```

### 2.2 `TimetableScheduler/Services/NavigationService.cs`

Add one method implementing R3 + R4; leave `Navigate`, `GoBack`, `NavigateReplacingCurrent` and the
existing `NavigateToExistingBackStackRoute` rewind behaviour alone.

```csharp
public bool NavigateToParent(string parentRouteKey, bool preserveCreationWorkflow)
```
- If `_frame.BackStack[^1]` maps to `parentRouteKey` → `GoBack()`; else `Navigate(parentRouteKey)`.
- Wrap in the existing `ExitTimetableCreationWorkflowForNavigation` (lines 106-118) when
  `!preserveCreationWorkflow`; call directly otherwise.

Also add `NavigateReplacingCurrentExitingTimetableCreationWorkflow(string)` — a two-line wrapper over
the same helper, for R6.

Reuse: `LastBackStackIndexOf` (line 185) already maps back-stack entries to route keys.

### 2.3 `TimetableScheduler/Views/ShellPage.xaml.cs`

| Location | Change |
|---|---|
| `ShellTitleBar_BackRequested` (64-83) | Replace the 3-route allowlist with: resolve parent via `AppBackPolicy`; if parent is null and the route is an overlay → `GoBack()`; else `NavigationService.NavigateToParent(parent, preserve: AppBackPolicy.IsCreationFlowRoute(parent) && ctx.IsTimetableCreationWorkflowActive)`. |
| `NavigationService_Navigated` (137-164) | Extract the body into `ApplyShellChrome(string routeKey)`; `showDataNavigation` becomes `!isFinalizedCollection && !ctx.IsTimetableCreationWorkflowActive && (routeKey == AppRoute.SavedTimetable \|\| AppBackPolicy.IsSchedulingDataRoute(routeKey))` (this is §3). Back-button enabled state now comes from `GetParentRoute(...) is not null \|\| IsOverlayRoute(...)` instead of `e.CanGoBack`. |
| `ShellSidebar_NavigationRequested` (51-62) | R6: use `NavigateReplacingCurrentExitingTimetableCreationWorkflow` when `AppBackPolicy.IsSidebarSiblingNavigation(current, routeKey)`, else the existing call. Then call `ApplyShellChrome(CurrentRouteKey)` unconditionally — `NavigationService.Navigate` short-circuits at line 61 when the target equals the current route, so the workflow flag can change with no `Navigated` event and the chrome would otherwise go stale. |
| `UpdateProjectNavigationContext` (166-190) | No change needed — `data.*` already sets `_hasProjectNavigationContext = true` (line 182). |

### 2.4 `TimetableScheduler/Views/Pages/NavigationIntent.cs` (R5)

In the `BackFallbackRoutes` branch (lines 86-100), drop the `GoBack()`-first / fallback-second pattern
and the `name == "CancelAutoScheduleSettingsButton"` special case. Call
`NavigationService.NavigateToParent(fallbackRoute, preserve: …)` with the same R4 predicate.
`BackFallbackRoutes` stays as the per-button override table — `PreviousExcelStepButton` genuinely
targets `project.new.setup`, which is not `data.excel`'s hierarchical parent.

Also remove the dead `["BackToAutoScheduleSettingsButton"]` entry from `Routes` (line 28): the
`BackFallbackRoutes` lookup at line 86 runs first, so the `Routes` entry can never fire.

`NewProjectSetupPage.xaml:65` has **both** `Click="PreviousSetupButton_Click"` and a NavigationIntent
handler on the same button — two handlers, two navigations. Delete the XAML `Click` attribute and
`PreviousSetupButton_Click` (`NewProjectSetupPage.xaml.cs:255-259`); the intent table already maps it.

### 2.5 `Shared/TimetableScheduler.ViewModel/WorkflowStepResolver.cs`

Add `"data.rules"` to the step-1 arm (line 11). Today 편성 규칙 관리 returns `null`, so the step
indicator hides itself mid-flow (`StepIndicator.ApplyRouteStep`, lines 83-86) — the same
"flow looks broken" symptom as R4.

---

## 3. 편성 데이터 — the two entry modes

The discriminator is `SchedulerAppContext.IsTimetableCreationWorkflowActive`. It is already set
exclusively by `SavedTimetablePage.CreateTimetableButton_Click` (line 243) and cleared by every
sidebar click, so no new state is needed.

| | ① 시간표 생성 중 (flow active) | ② 사이드바 진입 (flow inactive) |
|---|---|---|
| 우측 아래 **완료** 버튼 | 보임 | 숨김 |
| 사이드바 **편성 데이터** 그룹 | 숨김 | 보임 |
| 상단 ← 목적지 | 시간표 준비 | 전체 시간표 |
| ← 가 흐름을 끝내는가 | 아니오 (R4) | 해당 없음 |
| 헤더 단계 표시 | 1/4 정보 입력 | 숨김 |

**① is already correct** — `CompleteInputButton.Visibility = _context.IsTimetableCreationWorkflowActive`
in `CourseManagementPage.xaml.cs:45`, `ProfessorManagementPage.xaml.cs:44`,
`RoomManagementPage.xaml.cs:40`. Leave them as-is.

**② needs the sidebar change** in §2.3 plus two gaps closed:

- `ReadinessIssuesPage.xaml:18` — its 돌아가기 button is unconditionally visible. Mirror
  `SchedulingRulesPage.xaml.cs:30-32`: gate on `IsTimetableCreationWorkflowActive` in `OnNavigatedTo`.
- `AppSidebar.xaml` has no button for `data.excel` / `data.issues`, so they are mode-① only.
  The section header still highlights correctly because `SetSelectedRoute` simply finds no match.
  No change; noted so it is not mistaken for a bug.

`AppSidebar.SetProjectNavigationVisible` and `UpdateCompactPresentation` need **no change** — they
already derive `DataSectionText` visibility from `DataNavigationSection.Visibility`.

---

## 4. Project list sorting

`TimetableScheduler/Views/Pages/ProjectListPage.xaml.cs:107-110` — drop the two leading keys:

```csharp
.OrderByDescending(item => item.LastModifiedAt)
.ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
```

`LastModifiedAt` is already computed by `CreateProjectTimetableItem` (line 141) as the newest
saved-timetable activity, falling back to `ProjectRecord.CreatedAt` for projects with no timetable —
so brand-new projects sort to the top correctly.

The 학년도 / 학기 **filters** (lines 105-106) stay. `SemesterOrder` **stays too** — this plan
originally called it orphaned, which was wrong: `InitializeFilterOptions` (line 72) still uses it to
order the 학기 filter dropdown. Only its use as a sort key is removed. `ProjectListPage.xaml:29`'s
description already reads "최근 작업 순서로 표시합니다", so no copy change.

---

## 5. Tests to update

These are string-matching contract tests that pin the current expressions; they will fail otherwise.

| File | Assertion | Action |
|---|---|---|
| `tests/TimetableScheduler.Data.Tests/NavigationRegressionTests.cs:506-508` | `"e.RouteKey == AppRoute.SavedTimetable"`, `"&& !isFinalizedCollection"` | Update to the new `showDataNavigation` expression |
| `wpf/TimetableScheduler.Wpf.Tests/WinUiNavigationAndLayoutContractTests.cs:71-72` | `"preserveCreationWorkflow"`, `"NavigationService.Instance.CurrentRouteKey is AppRoute.CourseManagement"` | Replace with assertions on `AppBackPolicy.IsCreationFlowRoute` / `NavigateToParent` |
| `wpf/TimetableScheduler.Wpf.Tests/WinUiNavigationAndLayoutContractTests.cs:103-104` | `"var showDataNavigation = e.RouteKey == AppRoute.SavedTimetable"` | Same as above |
| `wpf/TimetableScheduler.Wpf.Tests/WinUiNavigationAndLayoutContractTests.cs:80` | `"name == \"CancelAutoScheduleSettingsButton\""` in NavigationIntent | Remove — the special case is gone |

New tests:
- `AppBackPolicyTests` (added to `tests/TimetableScheduler.Data.Tests/`) — a real unit test, not a string
  match. That project is `net8.0` and cannot reference the WinUI app, so its csproj `<Compile Include>`s
  `Navigation/AppRoute.cs` and `Navigation/AppBackPolicy.cs` directly; both are dependency-free static
  classes. Covers: parent for every one of the 25 routes in both flow modes; `project.list` → null;
  `IsCreationFlowRoute` covers all `data.*`; `IsSidebarSiblingNavigation` true for
  `data.courses`→`data.professors`, false for `timetable.saved`→`data.courses`.
- `WorkflowStepResolver` returns `1` for `"data.rules"`.

Pre-existing unrelated failure: `WinUiNavigationAndLayoutContractTests.cs:192` asserts
`BrandPanel Height="86"` but `AppSidebar.xaml:39` says `Height="Auto"`. Out of scope — report, do not fix.

---

## 6. Verification

```powershell
dotnet test tests/TimetableScheduler.Data.Tests
dotnet build TimetableScheduler/TimetableScheduler.sln -c Debug
```

Then run the app and walk both entry modes:

**A. 생성 흐름** — 전체 프로젝트 → 프로젝트 선택 → 전체 시간표 → ＋새 시간표 만들기 → 시간표 준비.
For each of 교과목 / 교수 / 강의실 / 편성 규칙 / Excel 가져오기 / 준비 상태·오류 해결:
enter it and confirm (1) 완료 or 돌아가기 button visible, (2) sidebar 편성 데이터 group **hidden**,
(3) title-bar step reads **1/4 정보 입력**, (4) ← returns to 시간표 준비 **with the step indicator
still showing**. Then ← from 시간표 준비 → 전체 시간표, step indicator gone.

**B. 사이드바** — from 전체 시간표 click 교과목 관리: 완료 button **hidden**, sidebar 편성 데이터 group
**visible**. Click 교수 관리 → 강의실 관리 → press ← once: lands on **전체 시간표** (R6).

**C. 자동 편성** — 시간표 준비 → 자동 편성 설정 → 취소: lands on 시간표 준비, step indicator still 1/4.

**D. 프로젝트 목록** — create a new project in a *past* academic year; it must appear at the top of
전체 프로젝트. Apply a 학년도 filter and confirm filtering still works.

**E. 루트** — on 전체 프로젝트 the ← button is disabled.
```
