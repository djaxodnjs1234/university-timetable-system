# 165 — Design depth review

A plan, not a change set. The ten critique points were checked against this app one by one;
each entry below says whether it lands here, with evidence from the code, and what to do about it.

Everything measured here is from `TimetableScheduler/Controls`, `Views`, `Styles` and `Dialogs`.

## Where the critique lands

### Lands hard

**2. No visual hierarchy.** Five of the card styles are the *same* style:
`DataPanelBorderStyle`, `InspectorPanelBorderStyle`, `SearchFilterBarBorderStyle` and
`EmptyStateBorderStyle` are all `BasedOn="{StaticResource SurfaceCardStyle}"`. A filter bar, a
data table, a detail inspector and an empty state therefore render with identical background,
radius and (absent) border. On a screen like 교과목 관리 or 최종 검증 nothing tells the eye which
panel is the subject and which is the control strip.

**7. The same information repeated.** Concrete instances found:
- the project name appears in the title-bar breadcrumb *and* in `CurrentProjectText`
  (`현재 프로젝트: …`) directly under the page title on 전체 시간표;
- the timetable name appeared in the breadcrumb, the page title, the viewer summary line *and* as
  a `관련 시간표` column repeated identically on every row of 변경 이력 (that column is now gone);
- 유형 (Hard/Soft/Policy) and 심각도 (오류/선호/정책) were the same fact twice on 편성 규칙, and
  `Status` on 최종 검증 was `IsError ? "미해결" : "확인 필요"` — severity again (both now gone).

**10. Inconsistent spacing and sizing.** Counted:
- **8 distinct corner radii** in use — 2, 4, 8, 10, 12, 16, 20, 24 — spread across 7 tokens
  (two of which, `RadiusPanel` and `RadiusCard`, are both 20), 3 hard-coded XAML values and
  4 hard-coded code values;
- **7 distinct icon sizes** (14, 16, 18, 20, 22, 24, 26) on top of 10 type-size tokens;
- **16 distinct hard-coded `Padding` values** in XAML, alongside 9 spacing tokens.
The tokens exist; the code routes around them.

**4. Tables as data dumps.** Partly addressed already (three redundant columns removed), but the
underlying habit remains: the table is the default answer for every list, and every column the
model has is shown.

### Lands partly

**1. No user journey.** The app does have one — the 시간표 준비 checklist drives 준비 → 설정 →
생성 → 검토 → 편집 → 검증 → 확정, and the title bar shows the four steps. But that journey only
exists *inside* the creation workflow. Outside it (전체 프로젝트, 교과목 관리, 변경 이력) a screen
opens with filters and a table and no statement of what the user is here to do or what to do next.

**3. The lead element wastes space.** Not a scatter plot, but the same failure: the right-hand
preview on 전체 프로젝트 is a near-empty panel dominated by a 72px placeholder icon; the 미리보기
panel on Excel 내보내기 and the empty state on several tables occupy the most valuable area of the
screen while carrying almost no information.

**5. Labels are not self-explanatory.** Raw internal values are shown to users: `Hard` / `Soft` /
`Policy` as badges in an otherwise Korean UI, rule codes like `SC01` / `HC12` as the secondary
line of every rule row, and `가중치 -` for every hard rule (the dash means "not applicable", which
the label does not say).

**6. The key number is buried.** 오류 0건 · 경고 0건 and the candidate 총점 are set in
`CaptionTextStyle` — the smallest, greyest style in the system — while the timetable name next to
them is 30px semibold. The number that decides whether the user can proceed is the quietest thing
on the row.

**8. Colour without a theme.** The lime/ink palette is coherent and taken from the reference, but
three unrelated colour systems now coexist with no stated rule: the lime accent, the five
severity tints (Error / Warning / Success / Info / Neutral) and the five grade pastels. Nothing
says which of the three a given surface should draw from.

### Does not land

**9. Default typeface.** Pretendard is bundled and deliberately chosen, and as of this session it
is actually applied (a file URI, verified by pixel diff). This one is already answered.

## Plan

Ordered so that each step makes the next one easier. Steps 1–3 are the ones that change how the
app feels; 4–6 are cleanup.

### 1. Give the card system three weights instead of one

Split today's single surface into a small scale and apply it:

| Weight | Use | Treatment |
|---|---|---|
| Subject | the table or grid the screen exists for | white, hairline border, the only card with elevation |
| Support | inspector / detail panel | white, hairline, no elevation |
| Control | filter bar, summary strip, empty state | canvas-tinted, no border, no elevation |

That alone answers critique 2 on every screen at once, because every screen already uses these
three roles — they just share one style today.

### 2. Lead each screen with its number, not its title

Where a screen has a decision number (오류·경고 건수, 후보 점수, 준비 완료 여부) promote it out of
`CaptionTextStyle` into a `MetricTile` in the header row. `MetricTile` already exists and is
already used on 준비 현황, 자동 편성 진행 and 최종 검증 — this is applying it consistently, not new
work. Answers critique 6, and partly 1 by telling the user what state the screen is in.

### 3. Collapse the token sprawl

- Radii: 8 values → 4 (`4` inner chips, `8` controls, `12` inputs/buttons, `20` cards). Delete
  `RadiusPanel` (duplicate of `RadiusCard`) and `RadiusLarge`; replace every hard-coded radius.
- Icons: 7 sizes → 3 (`14` inline, `18` toolbar, `24` feature).
- Padding: replace the 16 hard-coded values with the existing spacing tokens; allow literals only
  where a control genuinely needs an asymmetric inset, and comment why.

Mechanical and low-risk, and it is what makes the app stop looking "both too tight and too loose".

### 4. Say what the values mean

- `Hard` / `Soft` / `Policy` → `필수` / `선호` / `정책`.
- Rule codes move from the row's secondary line into the detail panel, where they are useful for
  support and not noise in a scan.
- `가중치 -` → `가중치 해당 없음` for hard rules.

### 5. Stop repeating the same fact

Remove `현재 프로젝트: …` from 전체 시간표 (the breadcrumb already carries it), and audit the
remaining screens for the same pattern. One fact, one place, chosen by which place the user looks
at first.

### 6. Reclaim the lead area

Give the empty preview panels a useful default instead of a placeholder icon — on 전체 프로젝트
that is the selected project's timetable count, last activity and open issues, which the app
already computes.

## Not in this plan

- Adding charts, or any new data the app does not already compute.
- Changing the workflow, the routes or what any button does. This is presentation only.

## Decisions taken

1. **Step 1 runs screen by screen**, the way plan 162 did: one screen, build, run, compare,
   report, next. Not one sweeping pass.
2. **Step 4 changes display strings only.** `SchedulingRuleCatalog`'s `Type` values stay
   `Hard` / `Soft` / `Policy`, because the solver and the scoring tables read them; only what the
   badge and the filter show is translated.
3. **Step 2's lead numbers are listed below and need approval before any of them is built.**

## Step 2 — proposed lead number per screen

The rule applied: a number is promoted only if it **carries a decision** — if it tells the user
whether they may proceed, or which option to pick. A plain row count does not; it stays a caption
next to the filters, because inflating it into a tile is the same padding the critique calls out
in points 3 and 7.

### Screens that get a lead number

| Screen | Lead number | Decision it carries | Where the value already lives |
|---|---|---|---|
| 시간표 준비 | 남은 단계 N개 / 준비 완료 | gates 자동 편성 설정 | `ProjectReadinessPage` `allDone`, `steps` (already a tile, reworded) |
| 준비 상태 및 오류 해결 | 저장 차단 N건 | gates saving | `row.BlocksSave` |
| 시간표 조회 | 오류 N건 · 경고 N건 | gates 확정 | `ViewerSummaryText` (caption today) |
| 수동 편집 | 위반 N건 | gates 완료 | `ConflictGroups.Count` (only a ✅/❗ glyph today) |
| 최종 검증 | 미결 오류 N건 | gates 확정 | already the first tile — order confirmed, no change |
| 후보 미리보기 | 총점 | which candidate to save | `selected.Score.Total` (in a text block today) |
| 자동 편성 진행 | 진행률 · 생성 후보 수 | whether to wait or stop | already tiled — no change |
| Excel 가져오기 | 교과목 N · 교수 N · 강의실 N | whether to apply the import | `ExcelPreviewCountsText` (caption today) |
| Excel 내보내기 | 수업 N개 | whether this is the right timetable | `ExportStatusText` (sentence today) |

### Screens that deliberately get none

| Screen | Why |
|---|---|
| 전체 프로젝트 · 교과목 관리 · 교수 관리 · 강의실 관리 · 편성 규칙 관리 · 변경 이력 | The only number is a row count. It answers no question, so it stays as the caption beside the filter bar. |
| 새 프로젝트 · 편성 정책 · 앱 설정 · 백업·복원 · 도움말 | Forms and settings. There is nothing to measure. |

Net effect: 9 screens gain or keep a lead number, 11 stay as they are. Three of the nine
(최종 검증, 자동 편성 진행, 시간표 준비) already have tiles and only need wording or ordering
confirmed, so the real work is six screens.

## Verification

Same as always: build for x64, both suites, compare against `docs/` at the window size the app
actually runs at, and check both themes on any step that touches colour.

Baseline going in: Data.Tests 192/194, Wpf.Tests 59/60, three known pre-existing failures.

## Step 1 as built

Step 2's lead-number list was approved as proposed. Step 1 was then checked against the reference
screenshots in `docs/` before any code was written, and the treatment in the table above does not
survive that check.

### Departure: no hairline on support, no elevation anywhere

The plan gave the subject a hairline *and* elevation and gave support a hairline. The reference
does neither. In `docs/교과목관리.png` (교과목 관리) the table card and the
inspector card are both plain white, radius 20, no border and no shadow; in `112636.png`
(준비 현황) the hierarchy inside a card is carried by fill and by a dashed outline, not by borders.
`Styles/Cards.xaml` already said as much in its own comment.

What was built instead, with the three weights kept:

| Weight | Treatment | Style |
|---|---|---|
| Subject | white, radius 20, hairline `BorderBrush`, no shadow | `SubjectCardStyle` |
| Support | white, radius 20, no border, no shadow | `SupportCardStyle` |
| Control | `SurfaceSubtleBrush`, radius 12, no border, no shadow | `ControlSurfaceStyle` |

The four role styles are re-based onto those: `DataPanelBorderStyle` → subject,
`InspectorPanelBorderStyle` and `SurfaceCardStyle` → support.

Two further departures fell out of it:

- **Empty states stay transparent.** The plan filed them under control weight, but every
  `c:EmptyState` in the app is nested inside a card, so a tint would read as a block dropped into
  the panel rather than as a level below it.
- **`SearchFilterBarBorderStyle` held a white surface until its last page was migrated.** Seven
  pages mounted a filter bar directly on the canvas, which the reference never does.
  `SurfaceSubtleBrush` (#F7F7F0) against `CanvasBrush` (#F7F7F2) is a two-step difference, so
  tinting those bars would have erased them and the filled inputs inside them. They were folded
  into their subject cards one at a time onto `CardControlStripStyle` — transparent, hairline
  underneath — and the style has since been deleted.

### The subject was narrower than the support panel

Four list/detail screens gave the wider column to the detail panel: 교과목 관리, 교수 관리,
강의실 관리 and 전체 프로젝트 were all `2*` list / `3*` detail. The reference is the other way
round — the table is 888px against the inspector's 650px — and the other five split screens
(준비 상태, 후보 비교, 편성 규칙, 최종 검증, 후보 미리보기) already used `3*` / `2*`. The four
were swapped to match. This is the most direct answer to critique 2 on those screens: the panel the
screen exists for is now the larger one.

`NavigationRegressionTests.ProjectListDoesNotDisplayLastModifiedTime` pinned the old ratio; the
assertion was updated to the new markup.

### First screen folded: 편성 규칙 관리

`SchedulingRulesPage` lost its canvas-mounted filter bar; the filters now sit inside the table card
on `CardControlStripStyle`, separated from the rows by the same hairline the table header uses,
which is the shape 교과목 관리 already had and the reference shows. The six filter controls were
too wide for the narrower card, so the strip is two rows: search with the result count and the
reset button above, the four combo boxes below. All control names, handlers and automation names
are unchanged.

### The remaining six screens

| Screen | What it needed |
|---|---|
| 변경 이력 | Filter strip straight into the table card; one row, it already fitted. |
| 준비 상태 및 오류 해결 | The list card had no header row, so the strip became its first row. Search, count and reset above; the five combo boxes below. |
| 최종 검증 | Same two-row split. The four hidden count `TextBlock`s that feed the summary tiles moved with it, still collapsed, so code-behind keeps writing to them. The tile row stays on the canvas — tiles are not cards. |
| 후보 비교 | The subject here is a `c:DataPanel`, which already pads its sides, so the strip carries only the gap above its rule. |
| 시간표 조회 | The toolbar (view modes, search, zoom, export) folded into the timetable card above the grid. |
| 수동 편집 | The timetable had no card at all, unlike the viewer's. It was given one, the toolbar folded into it, and `ManualToolOverlay` now floats over the grid row rather than over the whole page, so it can no longer cover the toolbar. |

With the last page migrated, `SearchFilterBarBorderStyle` had one user left — `Controls/SearchFilterBar.xaml`,
which no page instantiates. That control was pointed at `CardControlStripStyle` and the style deleted.

### A bug in the ratio swap, found on screen

The swap above changed the `ColumnDefinition` declarations, but 교수 관리 and 강의실 관리
also set those same widths from a `VisualState`:

```xml
<Setter Target="RoomListColumn.Width" Value="2*" />
<Setter Target="RoomDetailColumn.Width" Value="3*" />
```

The visual state wins at runtime, so on those two screens the change was inert in the wide state.
Both `Wide*Workspace` states now set `3*` / `2*` to match their declarations. Nothing in the
codebase reads the named columns from code-behind except `SolutionComparisonPage`, which collapses
its detail column and is unaffected.

### Verification

Build clean for x64, 0 warnings. Data.Tests 192 of 194, Wpf.Tests 59 of 60 — the same three
pre-existing failures as the baseline (timetable default name, manual-cross layout, WPF grid
rendering), and no new ones.

Checked in the running app at 1707×1067. A scanline across the project list confirms the weights
render as intended: canvas `F7F7F2` → subject hairline `E6E6DF` at x=428 → card `FFFFFF` → hairline
again at x=1656 → canvas gap → support panel `FFFFFF` at x=1694 with no hairline of its own.

### Retracted and explained: there is no horizontal overflow

The screenshots this plan was checked against were captured from a DPI-unaware PowerShell host.
On this machine the display runs at 150%: the monitor is 2560x1600 physical, which Windows reports
to an unaware process as 1707x1067. `GetWindowRect` therefore returned 1707x1067 for a window whose
real size was 2561x1601, the capture allocated a bitmap that size, and `PrintWindow` rendered the
window into it **clipped**, not scaled. Every screenshot was the left two thirds of the window. The
support panel was not off-screen; it was outside the bitmap.

Nothing was wrong with the layout. A temporary probe on `RoomWorkspaceGrid` walking up the visual
tree confirmed it, on the same window the scanlines were taken from:

```
Grid    RoomWorkspaceGrid   actual=1390.7   desired=579.3   halign=Stretch
Grid                        actual=1438.7   desired=627.3   halign=Stretch
RoomManagementPage          actual=1438.7   ...
Frame   ShellContentFrame   actual=1438.7   ...
Grid    ShellContentHost    actual=1438.7   ...
Grid                        actual=1692.7   ...   <- shell root, window client
RoomListColumn.ActualWidth   = 820.0  (Width=3*)
RoomDetailColumn.ActualWidth = 546.7  (Width=2*)
```

820 + 24 + 546.7 = 1390.7, exactly the grid's own width, and 820 : 546.7 is 3 : 2. The columns
divide the available width correctly; nothing overflows anywhere in the chain. The sidebar takes
1692.7 - 1438.7 = 254 units, which is `clamp(1692.7 * 0.15, 232, 300)` as designed.

Re-captured with `SetProcessDpiAwarenessContext(PER_MONITOR_AWARE_V2)`, the window is 2561x1601 and
one scanline across 강의실 관리 reads the whole screen:

| x (physical) | What |
|---|---|
| 11-391 | sidebar, `FFFFFF` |
| 392-427 | canvas, page padding (24 units) |
| 428-429 | subject card hairline, `E6E6DF` |
| 430-1655 | subject card, `FFFFFF` (1226px = 818 units) |
| 1656-1657 | subject card hairline |
| 1658-1693 | canvas, column spacing (24 units) |
| 1694-2513 | support panel, `FFFFFF` (820px = 547 units), no hairline |
| 2514-2549 | canvas, page padding |

Which is the three-weight system rendering exactly as intended, with both halves fully on screen.

The lesson for later passes: any screenshot of this app has to come from a DPI-aware capture, or it
silently lies about layout. `AppTitleBar.SetAvailableWidth` is unrelated to this — it only toggles
visibility at a width threshold and sets no width; reading it as a workaround for an overflow was
part of the same mistake.

What did survive from that investigation is the `VisualState` bug above, which was real: it was
found while chasing the phantom overflow and is fixed.

### Verification, after the six screens

Build clean for x64, 0 warnings. Data.Tests 192 of 194, Wpf.Tests 59 of 60 — the same three
pre-existing failures, no new ones. Checked in the running app on 전체 프로젝트, 전체 시간표 and 강의실 관리,
full screen at 2561×1601, captured DPI-aware.

## Step 2 as built — the lead numbers

The list approved at the top of this plan was built as proposed. One placement rule was needed and
is not in the plan: **a single lead number sits in the page header row; several numbers, or a
header row that already carries actions, get a tile row directly under the header** — which is what
최종 검증, 자동 편성 진행 and 시간표 준비 already did.

| Screen | Lead number | Placement | Was |
|---|---|---|---|
| 시간표 준비 | 남은 단계 N개 / 준비 완료 | existing tile, reworded | `상태` / `준비 중` |
| 준비 상태 및 오류 해결 | 저장 차단 N건 | header row | nothing; only a filter |
| 시간표 조회 | 오류 N건 · 경고 N건 | tile row (header row is full) | `CaptionTextStyle` line |
| 수동 편집 | 위반 N건 | header row | a ✅/❗ glyph on a toolbar button |
| 후보 미리보기 | 총점 | header row | first line of the quality block |
| Excel 가져오기 | 교과목 N · 교수 N · 강의실 N | tile row, shown once a file is picked | caption right of the preview header |
| Excel 내보내기 | 수업 N개 | header row | middle of a sentence |
| 최종 검증 · 자동 편성 진행 | — | already tiled | unchanged, as planned |

Two details worth keeping:

- **준비 상태's number counts every blocking issue, not the filtered ones.** Filtering them out of
  view does not make saving possible, so the tile ignores the filter while the caption beside the
  filter keeps reporting the filtered count.
- **Promoting a number removed it from where it used to sit**, which is step 5 landing early:
  the viewer caption no longer repeats 오류·경고, the export sentence no longer repeats 수업 N개,
  the candidate quality block starts at the SC breakdown, and the Excel preview header lost its
  counts caption entirely.

## Step 3 as built — the token scale

### Radii: 8 values, 7 tokens → 4 values, 4 tokens

```xml
<CornerRadius x:Key="RadiusChip">4</CornerRadius>
<CornerRadius x:Key="RadiusSmall">8</CornerRadius>
<CornerRadius x:Key="RadiusInput">12</CornerRadius>
<CornerRadius x:Key="RadiusCard">20</CornerRadius>
```

`RadiusPanel` (a duplicate of `RadiusCard`) and `RadiusLarge` went, as planned. `RadiusButton` (10)
and `RadiusFlyout` (16) also went, because neither value is in the surviving set: buttons take the
input radius and the dialog takes the card radius. Every hard-coded radius is gone — 0 left in
XAML, 0 fixed ones left in code.

Code-behind that hand-builds a `Border` now reads the scale through a new
`Services/AppRadii.cs`, the same shape as `ThemeBrushes` but without the theme lookup, since radii
are not theme-dependent. That is what stops the next hand-built panel from inventing a ninth radius.

The one exception is `RealTimetableGrid`, whose radii are `ScaleValue(...)` — they scale with the
zoom level, so they are a function of the zoom, not a choice from the scale, and they stay.

### Icons: 7 sizes → 3 tokens

```xml
<x:Double x:Key="IconSizeInline">14</x:Double>
<x:Double x:Key="IconSizeToolbar">18</x:Double>
<x:Double x:Key="IconSizeFeature">24</x:Double>
```

30 icons, 0 literals: 16 inline, 7 toolbar, 7 feature. 16 rounded up to the toolbar step where it
sat on a toolbar and down to inline elsewhere; 20, 22 and 26 all became the feature size.
`RealTimetableGrid`'s `FontSize="18"` is the panel title, a type size, and was left alone.

### Padding: 24 literals, 17 distinct values → 12 literals, all explained

The `Thickness` set now mirrors the spacing scale it was supposed to be drawing from —
`CardPadding` 24, `InsetPadding16`, `InsetPadding12`, `InsetPadding8`, `InsetPadding4` — plus
`ButtonPadding`, `InputPadding`, and a new `StripPadding` (16,12) that replaced the same literal in
three places: `ControlSurfaceStyle`, `CardControlStripStyle` and the step indicator.

What is left is 12 literals, and every one of them is either `0` (2) or a genuinely asymmetric
inset, each now carrying a comment saying why in place: the sidebar brand block and the title bar
(both tuned against the reference in plan 164), a chip around an 11px checkbox, four one-sided
insets that only open a gap above or below, and the splash gutter on 학교 등록, which has no sidebar.

### Dead tokens removed

`ShadowBlurWeak` and `ShadowOpacityWeak` were never referenced and never will be: the card weights
decided against elevation.

### Verification

Build clean for x64, 0 warnings. Data.Tests 192 of 194, Wpf.Tests 59 of 60 — the same three
pre-existing failures, no new ones.

Four contract assertions were updated to the new markup, none deleted: the candidate score moved
from the quality block to `SolutionTotalScoreTile`; `Buttons.xaml` asserts `RadiusInput` and now
also asserts `RadiusButton` is gone; the title bar's icon count and the two zoom-icon assertions
read the icon tokens.

Checked in the running app, DPI-aware at 2561×1601: 시간표 조회 leads with 오류 0건 / 경고 0건 above
a card whose toolbar is folded in under a hairline, and its caption reads only
"최근 편집 일시 … · 수업 70개"; 수동 편집 leads with 위반 0건 and its timetable now sits in the same
card the viewer gives it.

## Steps 4, 5 and 6 as built

### Step 4 — say what the values mean

`Hard` / `Soft` / `Policy` now read `필수` / `선호` / `정책` on the rule badge and in the 유형 filter.
Per decision 2 the catalogue is untouched: `RuleDisplayRow.Category` still holds the raw value, the
badge tint still switches on it, and a new `CategoryLabel` is the only thing the UI shows.
`SearchText` carries both, so searching either the English type or the Korean label works.

Rule codes left the table row. A row is one line — the rule name — and the code sits in the detail
panel, which already opened with `HC01 · 강의실 시간 중복 금지`. Search still matches the code.

`가중치 -` became `가중치 해당 없음`. The dash meant "a hard rule cannot be traded off, so it has no
weight", which is now what it says.

### Step 5 — stop repeating the same fact

**전체 시간표 lost `현재 프로젝트: …`,** as planned. The breadcrumb carries the project name, and
when this screen is the finalized collection the page title already says so instead.

The audit turned up three more instances, all on 편성 규칙 관리, and all of them the same fact
wearing a second name:

| Repeat | Why it is the same fact |
|---|---|
| 필수 filter | `IsRequired` was defined as `Type == "Hard"`, which is exactly what the 유형 filter now selects |
| 상태 filter | `Status` was defined as `Enabled ? "적용" : "비활성"`, which is what the 활성 filter selects |
| detail line `필수 · 활성 · 적용` | the 유형 badge directly above already says 필수, and 적용 is 활성 again |

So the screen had four filters carrying two questions. It now has two, and the detail line is just
the enabled state. `MatchesRequired` and `RuleDisplayRow.IsRequired` were left unreferenced by that
and were deleted rather than left as dead code.

Steps 2 and 6 removed more of the same as a side effect, recorded in their own sections.

### Step 6 — reclaim the lead area

전체 프로젝트's preview panel dropped the 72px placeholder icon and the centred layout. It is now
top-aligned and leads with what answers "which project do I open": the project name, the
마지막 작업 badge, two tiles (저장된 시간표 N개, 학년도 · 학기), 최근 작업, and then the actions.
The summary sentence used to repeat the term and the count that are now tiles, so it says what
opening the project gets you instead.

**One departure.** The plan listed "open issues" among the numbers to show. The app does not
compute that per project — `GetReadinessIssues` runs against the *active* project, and getting a
count for an arbitrary row in the list would mean switching the active workspace as a side effect of
selecting a row. `ProjectTimetableItem` carries the timetable count, the term and the last-modified
time, and those are what the panel shows.

### Verification

Build clean for x64, 0 warnings. Data.Tests 192 of 194, Wpf.Tests 59 of 60 — the same three
pre-existing failures, no new ones.

Three contract assertions were updated, none deleted. All three pinned the duplication these steps
removed: the rule filter labels (now 유형 and 활성, with the two retired filters asserted absent),
and the two that pinned `현재 프로젝트: …` in `SavedTimetablePage`, which now assert it is gone and
that the page title carries the finalized collection instead.

Checked in the running app, DPI-aware at 2561×1601:

- 편성 규칙 관리 shows 필수 / 선호 / 정책 badges, one-line rows, two filters, `가중치 해당 없음`, and
  a detail 적용 상태 of just `활성`;
- 전체 시간표 no longer carries the `현재 프로젝트` caption under its title;
- 전체 프로젝트's preview leads with 저장된 시간표 3개 and 2026년 · 2학기 as tiles.

### The saved-timetable row, reduced to a name and a status

A saved-timetable row and the preview beside it both said `수업 70개 · 오류 0건 · 경고 0건`.
This was first left alone as the list/detail pattern rather than a duplicated caption, but on review
the call went the other way: the row is for scanning and those three counts are not what picks one
timetable out of a list, so `QualityLine` came off the row and the preview keeps reporting them for
the row you picked. A row is now its name, its status badge and when it was created. `QualityLine`
had no other reader and was deleted with it.

The creation date followed it for the same reason. A row now carries only what picks one
— the name and whether it is 확정됨 — and everything that describes the timetable itself
(생성, 수업, 오류, 경고) is in the preview beside the list, in that order.
`CreatedLine` became a plain `CreatedAtDisplay` the preview composes with, and the row's
stacked panel collapsed to the single horizontal one it now needs.

## Plan 165 complete

All six steps are built and verified. What this plan did not touch, as stated at the top: no charts,
no new data, no change to the workflow, the routes or what any button does.

