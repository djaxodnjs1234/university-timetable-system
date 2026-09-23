# 164 — Shell and sidebar against the reference

Plan 162 rebuilt the 21 screens one at a time but never touched the shell around them: the
window chrome, the sidebar and the global type scale are still what plan 160 left. Measuring the
running app against `docs/` shows the remaining gap is almost entirely in that shell.

## What was measured

The app runs on a 2560×1600 display at 150% scaling, so its layout canvas is 1707×1067 units
maximized. All percentages below are of the window, which makes them comparable across the
reference mockups (2191–2559px wide) and the app.

| | Reference | App | Note |
|---|---|---|---|
| Sidebar width | 14.5% (371 / 2559) | 22% at a 1280-unit window, 16% maximized | fixed 280 units |
| Sidebar top edge | y = 0, logo is the topmost element | starts below a full-width 72-unit bar | structural |
| Sidebar background | `#FFFFFF` on a `#F5F5F5` canvas | `#FDFDFB` on `#F7F7F2` | low contrast |
| Brand block | wordmark only | wordmark + tagline + a bare project line | |
| Nav groups on screen | 2 (MANAGEMENT / PLANNING) | up to 5 | |
| Page title band | 2.75% of window height | 4.4% at 1280×745, 3.2% maximized | fixed 34 units |

Two defects turned up while measuring:

- `AppTitleBar` lays `StepIndicator` at `Grid.Column="0" Grid.ColumnSpan="7"`, centred, on top of
  every other column. While a creation workflow is active it prints straight over the breadcrumb:
  `2026년 겨울학기 - 새 프로젝‥ 1 정보 입력 ‥2 간표준 3 — 4`.
- The sidebar's third brand line renders as a bare `a` — the school name captured at onboarding,
  shown with no label and no context.

## Steps

Each step is small enough to build, run and compare on its own.

### 1. Sidebar spans the full window height

`ShellPage.xaml` is rows `[AppTitleBar 72][sidebar | content]`. Make it columns
`[sidebar | content]`, and inside the content column rows `[AppTitleBar][Frame]`. The logo then
sits at the top-left, level with the breadcrumb, as in every reference image.

This is safe: `MainWindow` never calls `ExtendsContentIntoTitleBar` or `SetTitleBar`, so the
window keeps the OS title bar and `AppTitleBar` is an ordinary content row, not a drag region.
`TitleBarDragRegion` inside it becomes dead markup and goes with the move.

### 2. Stop the step indicator overlapping the breadcrumb

Decided: while a timetable-creation workflow is active the breadcrumb hides and the bar shows
the steps alone; otherwise the breadcrumb shows and the steps are hidden. They never share the
row, so `StepIndicator` can drop its `Grid.ColumnSpan="7"` overlay and take the `*` column.

### 3. Trim the brand block

Drop `ProductText` (`교수용 시간표 편성 시스템`). Keep the school name but label it, so it reads
`학교: a` instead of a bare letter. Swap the brand glyph from the calendar (`E787`) to a solid
triangle to match the mark in the mockups.

### 4. Sidebar proportions

- Width becomes proportional with clamps — about 15% of the window, floor 232, ceiling 300 units
  — instead of a flat 280. The existing 72-unit compact mode below 1120 stays.
- Row rhythm tightens to match the reference's density: `SidebarNavigationButtonStyle`
  `MinHeight` 44 → 40, `Padding` `14,9` → `12,8`, `Margin` `12,1` → `12,2`, and
  `SidebarSectionLabelStyle` `Margin` `26,16,26,6` → `24,14,24,6`.

### 5. Sidebar surface

Sidebar background `ChromeBrush` (`#FDFDFB`) → `SurfaceBrush` (`#FFFFFF`), so it reads as a
distinct panel against the canvas the way the reference does. Dark theme keeps its own pair.

### 6. Global type scale

The title is sized for a canvas roughly twice as wide as this app gets. Reduce `PageTitleSize`
34 → 30 and `DisplaySize` 40 → 34; leave body, caption and table sizes alone. This is one token
change, so it is easy to revert if it reads too small.

### 7. Sidebar grouping

Decided: collapse five groups into three. TIMETABLE merges into PLANNING, SYSTEM merges into
SUPPORT, MANAGEMENT stays. Only the section headings and their order change; every nav item, its
`x:Name`, its `Tag` route and its context-visibility rule stay exactly as they are.

## Decisions taken

- Title bar: breadcrumb and steps never share the row; the steps replace the breadcrumb while a
  creation workflow is running.
- Sidebar: three groups (MANAGEMENT / PLANNING / SUPPORT).
- The school name stays, with a `학교:` label.

## Out of scope

Per-screen layout, which plan 162 already covered and which is archived.

## Verification

```powershell
dotnet build TimetableScheduler/TimetableScheduler.csproj -c Debug -p:Platform=x64
dotnet test tests/TimetableScheduler.Data.Tests
dotnet test wpf/TimetableScheduler.Wpf.Tests
```

Contract tests pin the shell heavily — `Padding="0,4,0,16"`, `Background="{ThemeResource
ChromeBrush}"`, `Padding="20,20,16,14"`, `Margin="26,16,26,6"`, `Padding="14,9"`,
`new Thickness(14, 9, 14, 9)`, `x:Name="BrandMark"` and the sidebar section ordering all appear in
`WinUiNavigationAndLayoutContractTests` and `NavigationRegressionTests`. Expect to update roughly
eight assertions; none should be deleted.

Baseline before this plan: Data.Tests 192/194, Wpf.Tests 59/60, with three known pre-existing
failures (timetable default name, manual-cross layout, WPF grid rendering).

Compare each step against the reference at the window size the app actually runs at, and check
both themes on the sidebar step.

## Implementation record

All seven steps are in. Build clean; Data.Tests 192/194, Wpf.Tests 59/60 — the same three
pre-existing failures as before (timetable default name, manual-cross layout, WPF grid rendering).

Nine contract assertions moved with the markup and none were deleted:

| Pinned | Now |
|---|---|
| `Grid.ColumnSpan="7"` on the steps | `TitleWorkflowSteps` in column 3 + the breadcrumb guard |
| `Background="{ThemeResource ChromeBrush}"` | `SurfaceBrush` |
| `MinHeight 44` / `Padding 14,9` ×2 / `Margin 26,16,26,6` | `40` / `12,8` / `24,14,24,6` |
| `new Thickness(14, 9, 14, 9)` | `new Thickness(12, 8, 12, 8)` |
| `ProjectContextText.Text = SchoolOnboardingSettings.SchoolName;` | the labelled form |
| `DataSectionText.Visibility = !IsCompact` | heading assertions against the markup |
| `SupportSectionText.Visibility = descriptionVisibility;` | `DoesNotContain("SupportSectionText")` |

Two departures from the plan as written:

- The brand mark is a drawn `Path` triangle, not a glyph. `E96E` turned out to be a chevron;
  Segoe Fluent Icons has no solid triangle, so the shape is drawn.
- `SidebarWidthFor` clamps to `[232, 300]`, so on this machine's 1280-unit test window the
  sidebar lands on the 232 floor rather than the 15% target (192). That is deliberate: below
  about 230 units the nav labels start to clip.

Verified in the running app: sidebar at full height with the logo level with the breadcrumb, the
labelled school name, the drawn triangle mark, the white sidebar against the canvas, the tighter
rows and the smaller page title.

Verified from the code rather than on screen, because reaching those states needs UI clicks and
the app cannot be pulled to the foreground from the automation shell:

- The `PLANNING` heading covers both nav groups. `SetProjectNavigationVisible` sets
  `DataNavigationSection.Visibility = isVisible && showDataNavigation`, so the data group is only
  ever visible when the timetable group above it is, and the surviving heading always sits above
  both.
- The breadcrumb and the steps never appear together: `AppBreadcrumb.Refresh` collapses on
  exactly the condition `StepIndicator.ApplyRouteStep` uses to show itself
  (`IsTimetableCreationWorkflowActive` and a resolvable step).
