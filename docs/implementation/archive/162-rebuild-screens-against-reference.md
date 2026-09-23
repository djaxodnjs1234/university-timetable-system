# 162 — Rebuild screens against the reference design, one at a time

## Context

Plans 160 and 161 replaced the design system: palette, radii, button shapes and dark mode now
match the reference screenshots in `docs/`. The **layouts** do not. Comparing the app against
`docs/교과목관리.png` (교과목 관리):

| | Reference | Current |
|---|---|---|
| List | **Table with a column-header row** | headerless `ListView`, different columns |
| Row | name (bold) over code (caption), badge in the last cell | one line, no badge |
| Selected row | sage fill running **to the card's edges** | left accent bar + faint tint |
| Filter | search + dropdowns inline, no labels | labelled controls, reset button, result count |
| Detail | **two-column label+field form**, wide save + cancel | read-only spec sheet |

So the remaining work is layout reconstruction per screen, not token application.

### Principles (agreed with the user)

1. **Copy the layout, keep the real fields.** Do not chase the mockup's invented data.
2. **Form-shaped, same behaviour.** Redraw as a two-column label+field grid but keep the
   existing read→edit flow and save logic untouched.
3. **Shared parts first, then screen by screen.**

### Field reality check (domain models read)

- `Course` — `Id`, `Name`, `Department`, `Grade`, `HoursPerWeek`, `CourseType`, `Section`,
  `ExpectedEnrollment`, `BlockStructure`, `IsFixed` … maps well onto the mockup's
  학과 / 대상 학년 / 주당 강의 시간 / 이수구분. The mockup's **학점 (credits) does not exist** —
  this app tracks 시수, not credits.
- `Professor` — `Id`, `Name`, `UnavailableSlots`, `UnavailableRooms` **only**. None of the
  mockup's 학과·직위·이메일·연락처·연구 분야·재직 상태 exist.
- `Room` — `Id`, `Name`, `Capacity`, `IsLab` only. No building or floor.

Where the mockup's density cannot be reproduced, that is a data limitation, not a design one.
Those screens get **real fields only — no empty columns invented to fill the shape.**

## Step 0 — shared parts

### 0.1 Table (header row + full-bleed selection)

Adopt `Styles/Tables.xaml` instead of writing a new file. Of its six styles only
`TableListViewItemStyle` is used (once, `SolutionComparisonPage.xaml:81`); the column-header
styles `TableHeaderStyle` / `TableHeaderTextStyle` have **zero** usages. Plans 160 and 161 both
recorded this as dead weight — this is what it was for.

- Header row: caption-size muted labels, 1px bottom rule.
- Rows: 1px bottom rule; the row owns its padding.
- Selection must reach the card edges, so the `ListViewItem` container carries zero horizontal
  padding/margin and the `SelectionBrush` background, and the hosting card drops its horizontal
  padding for the table region.
- First cell is two lines (name bold over code caption); trailing cell may be a `StatusBadge`.

### 0.2 `FormField` + two-column grid

New small control `Controls/FormField.xaml`: a 13px label above its content. Two-column layout
is a `Grid` convention (`ColumnSpacing`/`RowSpacing`), wide fields use `ColumnSpan=2`.

The three management pages currently differ:
- `CourseManagementPage` — detail is **built in code**; `AddField` renders a 4-column × 2-row
  label-above-value grid, and in read-only mode 운영 정보 collapses into one multi-line text blob.
- `ProfessorManagementPage` / `RoomManagementPage` — detail is **declared in XAML** (code only
  fills values), as a 2-column and a 3-column strip respectively.

Unify all three on the same two-column form grid.

### 0.3 Filter row

Drop the labels, reset button and result-count line; keep search + dropdowns inline. Move the
result count to a caption beside the card title so no information is lost.

### 0.4 `MetricTile`

New small control for the caption+value tiles used by `112636` and `112659`.

### 0.5 Remove duplicate in-page breadcrumbs

Plan 161 removed breadcrumb/step-indicator markup that was `Visibility="Collapsed"`. Eight pages
still render a **visible** in-page breadcrumb, duplicating the one the title bar already shows
(six also show a second step indicator): `ChangeHistory`, `ExcelImport`, `SolutionComparison`,
`ProjectInfo`, `AppSettings`, `Help`, `BackupRestore`, `SemesterSettings`.

### 0.6 Sidebar

Pin 도움말 to the bottom of the sidebar, as every reference screen shows.

The checklist row shape from `112636` stays inline on `ProjectReadinessPage` — single use, no
abstraction (AGENTS.md §2).

**verify** — step 0 changes no screen on its own; build clean and tests unchanged.

## Screen order

One reference image per step: build → run → screenshot → compare → next.

| # | Reference | Page |
|---|---|---|
| 1 | `112600` | `CourseManagementPage` — the calibration screen for table + form |
| 2 | `102448` | `ProjectListPage` |
| 3 | `112606` | `ProfessorManagementPage` |
| 4 | `112614` | `RoomManagementPage` |
| 5 | `112649` | `SavedTimetablePage` |
| 6 | `112618` | `SchedulingRulesPage` |
| 7 | `112645` | `ReadinessIssuesPage` |
| 8 | `112636` | `ProjectReadinessPage` |
| 9 | `112623` | `AutoScheduleSettingsPage` |
| 10 | `112627` | `AutoScheduleProgressPage` / `SolutionPreviewPage` |
| 11 | `112659` | `ValidationReportPage` |
| 12 | `112707` | `ChangeHistoryPage` |
| 13 | `112651` | `TimetableViewerPage` |
| 14 | `112655` | `ManualEditPage` |
| 15 | `112631` | `NewProjectMethodPage` + `NewProjectSetupPage` |
| 16 | `112640` | `ExcelImportPage` |
| 17 | `112703` | `ExportPage` |
| 18 | `112727` | `SemesterSettingsPage` |
| 19 | `112712`/`112731` | `AppSettingsPage` |
| 20 | `112716` | `BackupRestorePage` |
| 21 | `112725`/`112735` | `HelpPage` |  ← **all 21 screens done**

### Gaps already identified that are more than a restyle

- **8 `ProjectReadinessPage`** — the reference shows metric tiles plus a five-row checklist; the
  page currently has **no checklist at all**, just three cards and a 2×2 button grid (one button
  permanently `IsEnabled=False`).
- **11 `ValidationReportPage`** — the counts behind the reference's three summary tiles already
  exist (`ValidationErrorCountText` and three siblings) but are `Visibility="Collapsed"`.
- **16 `ExcelImportPage`** — no preview table exists, and the "drop zone" has no drag-and-drop
  handlers; it is an instructional box with a file-picker button.
- **6 / 7 / 11 placeholder strings** — `SchedulingRules`, `ReadinessIssues` and
  `ValidationReport` detail panels show literal dummy text to users
  (`"필수 · 활성 · 상태"`, `"저장 차단 · 상태"`). Replace with real values or remove.
- **9 `AutoScheduleSettingsPage`** — its hand-made header row's column widths do not match the
  rows beneath (`28/3*/2*` vs `20/3*/2*`); adopting 0.1 removes the mismatch.

**Report, do not touch** (AGENTS.md §3): `ProfessorManagementPage` and `RoomManagementPage` carry
never-called helpers (`BuildActionPanel`, `Surface`, `SectionTitle`, `ReadOnlyValue`,
`ReadOnlyBlock`) left over from an earlier design.

## Verification

Per screen:

```powershell
dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64
```

Build the platform you launch. `dotnet build TimetableScheduler.sln -c Debug` builds AnyCPU into
`bin/Debug/`, which leaves the `bin/x64/Debug/.../win-x64/TimetableScheduler.exe` used for the
screenshot runs untouched and silently reports success against stale output.

then run the app, navigate to the screen and compare a screenshot against the reference, in
light and dark. For screens whose table or form changes, also narrow the window below 1100px to
check the master-detail adaptive triggers.

At the end:

```powershell
dotnet test tests/TimetableScheduler.Data.Tests
dotnet test wpf/TimetableScheduler.Wpf.Tests
```

Contract tests pin layout strings and will break as screens change; update the pinned
assertions to the new structure.

Pre-existing failures unrelated to this work: timetable default name in `SchedulerAppContext`,
manual-cross layout in `AutoScheduleSettingsPage`, and WPF `ResultsViewTests` grid rendering.
`SchedulingRunPersistenceTests.LatestRun_IsProjectScoped` reads the real workspace database and
fails intermittently if the app is running, so close the app before running tests.

## Progress

All 21 screens are rebuilt and verified against their reference images.

Field coverage notes for screen 12 (`ChangeHistoryPage`):

- The reference's **사용자** column has no counterpart in the data — `SchedulerActivityRecord` records
  no actor — so it is omitted rather than filled with an invented name.
- The reference's **기록 내보내기** call to action is omitted for the same reason: nothing in the app
  exports an activity log, and the existing export path produces timetables, not history.
- **관련 시간표** is real: `SchedulerActivityRecord.Title` already carries the timetable name.
- Badge colours map the real category strings (`시간표 저장`, `교수 추가`, `수동 편집`,
  `시간표 확정`, `시간표 확정 취소`, `시간표 불러오기`) onto the existing `StatusBadge` variants.

Screen 13 (`TimetableViewerPage`) — toolbar only, as decided; `RealTimetableGrid` was not touched.

- The view modes became a segmented control on an inset track (`SegmentedTrackStyle` plus
  `SegmentedButtonStyle` / `SegmentedButtonSelectedStyle`, new and shared with screen 14), and
  `Excel 내보내기` became the lime call to action pinned at the right of the toolbar.
- `필터 펼치기` is an icon now; its label moved into the tooltip and the automation name, which
  `SetViewerFiltersVisible` keeps in sync.
- The reference fits every control on one toolbar row because its canvas is ~400px wider than
  this app's content area at 1920px. `목록으로`, `변경 이력`, `최종 검증` and `수정하기`
  therefore stay in the header row rather than being squeezed into the toolbar as bare icons.
- Beware of WinUI's default `MinWidth` (296 on text inputs, 120 on buttons): it wins over an
  explicit `Width`, which is what silently overflowed the first two toolbar attempts.
- `NavigationRegressionTests` pinned `ViewerZoomOutButton" Grid.Column="8"`; the toolbar is a flow
  row now, so that assertion was replaced with name-based ones plus `SegmentedTrackStyle`.

Screen 14 (`ManualEditPage`) — toolbar only, same decision as screen 13.

- The 12-item scrolling toolbar became one row: undo/redo, the shared segmented control, the
  scope dropdown, then zoom, the violation badge, `블럭 편집기`, `검증 실행`, `완료` and an
  overflow button on the right.
- `초기화`, `다른 이름으로 저장`, `Excel 내보내기` and the `강의실 상세` toggle moved into
  that overflow flyout; the footer button row is gone, which gives the grid its height back.
- `RunFullValidationButton` was labelled `최종 검증` but runs `ValidateAllCommand`, so it is now
  `검증 실행`, matching both the reference and what the button actually does.
- `완료` keeps its label: `ManualEditCompleteReturnsToTimetableList` pins `Content="완료"`.
  The reference says `저장`.
- Only the left half of the toolbar scrolls; the action group is `Auto`-sized so it never clips
  when the scope dropdown appears in `학년별` / `교수별` mode.
- Still different from the reference, and out of scope by the toolbar-only decision: the
  reference is a three-column screen (미배정 교과목 list · grid · a tabbed 충돌 내역 /
  임시 보관함 panel). This app has both panels, but as a floating overlay opened from
  `블럭 편집기` / the violation badge, and it has no unassigned-course list at all.

Screen 15 (`NewProjectMethodPage` + `NewProjectSetupPage`) — kept as two pages, as decided.

- Page 1: the three start methods are now whole-card buttons with an icon tile, title and
  centred description, matching the reference. The `DataPanel` wrapper and the per-card
  `선택하기` buttons are gone, and `취소` moved to the centre.
- Page 2: the 13:7 split collapsed into one form column — `프로젝트명` full width, then
  `학년도` / `학기` side by side, with the old `시작 범위` side panel folded into the card as an
  inset. The `DB 항목` checkbox card became two columns; it is still shown only for the
  duplicate and Excel methods.
- The in-content `<c:AppBreadcrumb />` is gone from both pages. These were the last two
  duplicates of the title bar's breadcrumb; the other pages lost theirs in step 0.
- Not copied from the reference: the `출처 정보 (선택사항)` field (a project has no description
  field) and the `다음 단계로 이동` call to action on page 1. The reference selects a method and
  then continues; this app navigates on the card itself — the duplicate path goes to the project
  list to pick a source and the Excel path opens a file picker, neither of which can be deferred
  behind a later button without new behaviour.

Screen 16 (`ExcelImportPage`) — the parser was not extended, as decided.

- The 13:7 split with two side cards became the reference's single column: status bar, a large
  drop-zone empty state, then the preview table, then the actions.
- The preview table is new but shows only values the parser already returns:
  교과목명 / 담당 교수 / 수강학과 / 학년 / 분반 / 시수 / 이수구분.
- The reference's 상태 and 설명 columns are omitted: `ExcelImportPreview.Issues` is a file-level
  list, not per row, and producing row-level verdicts is exactly the parser extension that was
  ruled out. File-level issues stay in a strip under the table.
- The 교과목코드 column was tried and removed. `XlsxLoader` remaps the sheet's code onto a
  sequential internal id (`importedBaseId`, optionally `-NN` per section), so `Course.Id` renders
  as 1, 2, 3 — a column headed 교과목코드 would have shown a number the user never typed.
- Also not copied: `첫 행을 헤더로 사용` (the loader always treats row 1 as the header) and drag and
  drop (no drop handler exists, so the drop zone says click, not drag).
- `ExcelImportStatusText` became an `InfoBar` (`ExcelImportInfoBar`) with severity, which is what
  the reference's green analysis bar is. The drop zone still collapses once a file is chosen —
  `ExcelImportAppliesThenReturnsToTheAppropriateDestinationWithoutObsoleteActions` pins that.
- Verified by generating a sample .xlsx (8 courses) and running the real picker; `데이터 가져오기`
  was never pressed, so the workspace database was not modified.

Screen 17 (`ExportPage`).

- The two loose cards became one card split the way the reference splits it: preview on the left
  with the "layout may differ" caption under it, file settings stacked on the right, actions at
  the bottom right, and the export button is the lime call to action.
- `파일명` lost its `Header` in favour of a caption label above the box, matching the reference.
- Not copied from the reference:
  - the `CSV (.csv)` format choice — `FormattedTimetableExporter` writes .xlsx only, so the format
    row shows the single supported format instead of a two-way segmented control;
  - the three `내보내기 옵션` toggles (메타데이터 포함 / 연속된 교시 셀 병합 / 강의실별 시트 분리)
    — the exporter takes no such parameters. Its one real option, `expandAllGrades`, is left alone:
    surfacing it would change what the file contains, which is behaviour, not layout;
  - the conversion progress bar and the `지금 다운로드` strip — the export is synchronous, writes
    straight to the path the save dialog returns, launches the file and navigates away, so there
    is no pending download to offer.
- The `미리보기` here is the real `RealTimetableGrid`, not the reference's placeholder skeleton.

Screen 18 (`SemesterSettingsPage`).

- The 3:2 split became the reference's single column: header, a project context line, the policy
  card, then the DB scope as its own strip.
- The policy card follows the reference order — section title, the dropdown, the sentence that
  explains what the policy does, then a `현재 적용 중인 정책` inset with a check mark.
  `SchedulePolicyDescriptionText` used to print `현재 점심시간 정책: {LunchMode}` (the raw enum);
  it now shows the same `Display` string the dropdown uses.
- The project context line is new but real: the active project name, year and semester, which is
  what the reference shows there.
- `SaveSemesterSettingsButton` is gone. It was permanently disabled, had no handler and no
  navigation intent, and read `자동 저장됨`. Selecting a policy already writes straight through
  (`OnSelectedLunchPolicyChanged` calls `UpdateSchedulePolicy`), so the reference's `저장` button
  would do nothing. A caption next to the remaining button states the auto-save instead, and
  `취소` is now `돌아가기` — nothing is pending to cancel. The button keeps its
  `CancelSemesterSettingsButton` name, which is what `NavigationIntent` routes on.

Screen 19 (`AppSettingsPage`) — built against `112731`, the richer of the two references.

- Two side-by-side `DataPanel`s became one card of ruled sections: a `테마` heading with a hairline,
  then one settings row (label plus description on the left, control on the right), then the same
  for `언어`, followed by the language footnote.
- The reference's theme control is a two-state dark-mode switch. The page keeps its dropdown:
  the app has three real states (`시스템 설정 사용` / `밝은 테마` / `어두운 테마`), and a switch
  cannot express "follow Windows".
- No `변경사항 저장` button, same reason as screen 18: `ThemeComboBox_SelectionChanged` already
  calls `SaveTheme` and `ApplyTheme`. A caption states that instead.
- Dark mode was checked here and on the viewer, which exercises the segmented control styles
  added in screen 13; both read correctly. The theme preference was left at `System`, which is
  what an absent `theme.txt` means, so the user setting is unchanged.

Screen 20 (`BackupRestorePage`).

- The two half-width cards plus a trailing `최근 작업 파일` card became the reference's two full-width
  sections: `데이터 백업` (icon heading, paragraph, lime call to action, then the last backup or
  restore path as a checked inset) and `데이터 복원` (a drop-zone panel with a cloud tile,
  `백업 파일 선택 (.db)` and the `파일에서 불러오기` button, then the amber warning).
- The standing warning moved from the page-level `InfoBar` into the restore card, where the
  reference puts it. `BackupRestoreInfoBar` now starts closed and carries only the result of the
  last backup or restore, which is what the code already writes into it.
- The reference says the backup file is `.json`; this app writes and reads a SQLite `.db`, so the
  drop zone and the copy say `.db`.
- The reference's `복원 실행` button and its confirm dialog are already there in a different order:
  `RestoreFromFileAsync` confirms first and then opens the picker, so there is no separate
  execute button to add. That order was left alone.
- Reported, not changed: `RenderWorkspaceScope()` in `BackupRestorePage.xaml.cs` has an empty
  body and is still called twice. It predates this work.

Screen 21 (`HelpPage`) — built against `112735`.

- The page was one column of stacked static cards (주요 사용법, 자주 묻는 질문, 문제 해결,
  version). It is now the reference's two panes: a topic list on the left and the selected
  article on the right, with the article laid out as title, rule, paragraphs, a numbered step
  block, a closing note, rule, contact line and version line.
- Topic selection is new. This page has no domain logic and saves nothing, so the selector is
  navigation inside one static page rather than a behaviour change.
- The eight topics and their text describe what this app actually does, naming the real screens
  and button labels (`시간표 준비` checklist, `검증 실행`, `완료`, `.xlsx` only, and so on), not
  the reference's invented copy about an AI optimiser.
- The contact address is the one the page already carried; no support address was invented.
- The article is built in code, so `ActualThemeChanged` rebuilds it, the same guard
  `ProjectReadinessPage` uses.

## Final verification

- `dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64` — clean.
- `dotnet test tests/TimetableScheduler.Data.Tests` — 192 of 194.
- `dotnet test wpf/TimetableScheduler.Wpf.Tests` — 59 of 60.
- The three failures are the pre-existing ones listed above; no test broke because of this work.
  Two contract assertions were updated as the layout changed, both recorded with their screen.
- Dark mode checked on `AppSettingsPage` and `TimetableViewerPage`, which covers the segmented
  control styles added in screen 13; the shared table, badge and card styles were checked in dark
  earlier in the plan.
- Narrow window checked at 1100px on `ProjectListPage` and `TimetableViewerPage`: the sidebar
  collapses to icons, the master-detail split holds, and the viewer toolbar keeps the export call
  to action pinned while the control cluster scrolls, which is the intended fallback.
