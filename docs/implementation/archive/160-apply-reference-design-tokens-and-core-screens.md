# 160 — Apply the reference design: tokens, shell, and three core screens (light + dark)

## Context

The 23 screenshots in `docs/` are a full redesign of this app. The WinUI 3 app in
`TimetableScheduler/` uses a different visual language:

| | Current | Reference |
|---|---|---|
| Canvas | `#F5F7F5` cool grey-green | `#F7F7F2` warm off-white |
| Ink | `#162235` navy | `#1E291E` deep green-black |
| Lime | `#C8FF00` neon | `#C9E265` calmer yellow-green |
| Card | radius 16 + 1px border | radius 20, **no border**, faint shadow |
| Button | radius 10 | **full pill** (radius = height / 2) |
| Input | radius 8 + border | filled `#F7F7F0`, no border |
| Sidebar item | `CornerRadius 0`, full-bleed | inset **rounded pill**, selected `#E2E8E1` |
| Page title | 28px, description dropped | ~34px + a description line |

A token system already exists: `TimetableScheduler/Styles/` holds 10 resource dictionaries
and pages consume tokens by key rather than hardcoding values. Changing six token files
moves most of the app.

Scope decided with the user:
- **Tokens + shell + three core screens** (ProjectList / CourseManagement / SavedTimetable).
  The remaining screens repeat the same patterns and are follow-up work.
- **Restyle only** — routes and sidebar grouping stay as they are, so this does not disturb
  the hierarchical back-navigation work from plan 159.
- **Light and dark.** The reference is light-only, so the dark palette is newly designed.

The product name "TIMETABLE AI" in the screenshots is the mockup's own name. Keep the app's
name and brand copy; take only the shape and color of the logo tile.

## Steps

### 1. Palette → ThemeDictionaries

Rewrite `Styles/Colors.xaml` using `<ResourceDictionary.ThemeDictionaries>`. The app has no
theme dictionaries today and zero `ThemeResource` usage, so this file is where dark mode starts.

Use `x:Key="Light"` and `x:Key="Default"` — in the ThemeDictionaries contract **"Default" is
the dark theme**. A dictionary keyed `"Dark"` is not selected and silently falls back.

Values measured from the screenshots (modal color over flat regions):

| Token | Light | Dark |
|---|---|---|
| `CanvasBrush` | `#F7F7F2` | `#131610` |
| `SurfaceBrush` | `#FFFFFF` | `#1C201A` |
| `ChromeBrush` *(new: title bar, sidebar)* | `#FDFDFB` | `#191D17` |
| `SurfaceSubtleBrush` | `#F7F7F0` | `#23281F` |
| `SelectionBrush` *(new: selected row / nav)* | `#E2E8E1` | `#2A3128` |
| `BorderBrush` | `#E6E6DF` | `#333A30` |
| `BorderSubtleBrush` | `#EFEFE9` | `#272D24` |
| `InkBrush` | `#1E291E` | `#EDEFE8` |
| `InkSecondaryBrush` | `#5F6B5D` | `#AEB5A9` |
| `InkMutedBrush` | `#8D968B` | `#7E867B` |
| `AccentLimeBrush` | `#C9E265` | `#C9E265` |
| `AccentLimeSoftBrush` | `#E9F2CE` | `#2F3A1C` |
| `PrimaryButtonBackgroundBrush` *(new)* | `#1E291E` | `#E8EBE3` |
| `PrimaryButtonForegroundBrush` *(new)* | `#FFFFFF` | `#1E291E` |

`DarkSurfaceBrush` stays as a key (other code references it) but now tracks
`PrimaryButtonBackgroundBrush`.

Status colors — the reference uses filled pill badges (tinted background + strong text),
not the current low-contrast "subtle background, colored dot only" design. Add background /
foreground pairs:

| | Light bg / fg | Dark bg / fg |
|---|---|---|
| Success (재직, Soft) | `#DCFCE7` / `#166534` | `#1E3524` / `#A7D8B4` |
| Error (오류, Hard) | `#FEE2E2` / `#991B1B` | `#3A1F1F` / `#E8A7A7` |
| Warning (경고) | `#FEF3D7` / `#92610B` | `#3A2E14` / `#E8C77A` |
| Info (정보) | `#E3EDF9` / `#1E4976` | `#1D2A3A` / `#A7C2E8` |

Class-block colors in `Styles/Timetable.xaml` become desaturated neutrals:
Blue `#D7DFE2`, Mint `#D8E2D7`, Lilac `#DED7E2`, Sand `#E2DDD7`
(dark: `#2A3136`, `#2A342A`, `#322A36`, `#363029`).

Domain brushes (`ManualCross*`, `Professor*`) follow the lime / sage ramp.

**verify** — build, run, toggle the theme on `AppSettingsPage`; canvas and cards change.

### 2. `StaticResource` → `ThemeResource` for brushes

A brush defined in ThemeDictionaries but referenced with `StaticResource` is resolved once at
load and never updates. Convert brush-key references only:

- XAML: `{StaticResource *Brush}` → `{ThemeResource *Brush}` — 516 references across 178 files.
  Mechanical; restricted to keys ending in `Brush`. Spacing, radius and typography tokens are
  theme-independent and stay `StaticResource`.
- Code-behind: `Application.Current.Resources["*Brush"]` — 34 lookups across 8 files
  (`AppSidebar`, `StatusBadge`, `StepIndicator`, `ProfessorPreferenceMatrix`,
  `FixedSlotEditorControl`, `Course`/`Professor`/`RoomManagementPage`). These resolve once.
  Hook `ActualThemeChanged` to re-run the existing apply method on each control. Reuse what is
  already there; do not add an abstraction (AGENTS.md §2).

**verify** — switch to dark: sidebar selection, status badges and the step indicator follow.

### 3. Shape and typography tokens

`Styles/Spacing.xaml`: `RadiusCard` / `RadiusPanel` 16 → 20, `RadiusInput` 8 → 12,
new `RadiusPill` = 999, `CardPadding` 20 → 24, new `SidebarWidth` = 280 and
`TitleBarHeight` = 72. Put the already-defined-but-unused `ShadowBlurWeak` /
`ShadowOpacityWeak` to work on cards.

`Styles/Typography.xaml`: `PageTitleSize` 28 → 34, `CardTitleSize` 18 → 20,
`SectionTitleSize` 16 → 18 (today it is smaller than `CardTitleSize` despite being the more
prominent style), `BodyStrongSize` 14 → 15.

**verify** — buttons read as pills, card corners visibly rounder.

### 4. Core styles

- `Styles/Cards.xaml` — drop borders from `SurfaceCardStyle` / `DataPanelBorderStyle` /
  `InspectorPanelBorderStyle`, radius 20. `StatusBadgeBorderStyle` becomes a pill with a
  filled background.
- `Styles/Buttons.xaml` — `RadiusPill` everywhere; `PrimaryButtonStyle` uses the new
  `PrimaryButton*Brush` pair; `IconButtonStyle` / `HeaderIconButtonStyle` become circular.
- `Styles/Inputs.xaml` — filled `SurfaceSubtleBrush`, no border, radius 12.
- `Styles/Navigation.xaml` — `SidebarNavigationButtonStyle` gets `CornerRadius 12`,
  `Margin 12,2`, left padding 28 → 16, selected background `SelectionBrush`.

The implicit `NavigationViewItem` style in `Navigation.xaml` is dead code (the app uses no
`NavigationView`). Report it; do not delete it (AGENTS.md §3).

**verify** — `dotnet build`, then both test projects; contract tests pin style strings.

### 5. Shell

- `Views/ShellPage.xaml` — sidebar 248 → 280, title bar 76 → 72, both moved out of the XAML
  as tokens.
- `Controls/AppSidebar.xaml` — lime rounded-square logo tile + wordmark (keep the app's name),
  uppercase letter-spaced group labels, `ChromeBrush` background.
- `Controls/AppSidebar.xaml.cs` — nav icons are Unicode glyphs baked into the `Content` string
  (`"▣   전체 프로젝트"`), which forces the compact mode to truncate to the first character.
  Replace with a `FontIcon` + text two-column layout.
- `Controls/AppTitleBar.xaml` — circular icon buttons, `ChromeBrush` background.
- `Controls/PageHeader.xaml` — **render `Description`**, which every page passes and the control
  silently drops today. Add an `ActionContent` slot; five pages hand-roll that title-with-actions
  row.

`Eyebrow` is passed by every page and rendered by nothing. The reference has no eyebrow —
leave the property alone and report it.

**verify** — sidebar and title bar match the reference side by side.

### 6. Three core screens

Reference: `102448` (ProjectList), `112600` (CourseManagement), `112649` (SavedTimetable).
All three are already master-detail, so the skeleton holds; this is styling plus:

1. `ProjectListPage` — centered empty state (icon circle, title, description, two buttons).
2. `CourseManagementPage` — the right-hand form is built in code-behind
   (`CourseDetailEditorPanel`, 32 KB). Tokens flow through because it looks styles up by key,
   but the two-column label+input grid needs the builder to be adjusted.
3. `SavedTimetablePage` — list plus `RealTimetableGrid` preview.

Delete the dead `<c:AppBreadcrumb Visibility="Collapsed" />` and
`<c:StepIndicator Visibility="Collapsed" />` markup from these three pages only
(`AppTitleBar` owns both now; the same leftovers exist in 10 other pages).

**verify** — compare each page against its screenshot, in light and dark.

### 7. `RealTimetableGrid` color extraction

`Controls/RealTimetableGrid.xaml.cs` draws the whole timetable from 71 KB of code-behind with
**32 hardcoded `Color.FromArgb` values**, on a different neutral ramp (`#111827`, `#94A3B8`,
`#64748B`) and its own six-color class palette. It is the one place that escapes the token
system, and without this the timetable stays white in dark mode.

Replace the hardcoded colors with resource lookups and hook `ActualThemeChanged` to the
existing re-render path. **Do not touch layout logic** (AGENTS.md §3).

`ManualEditPage.xaml.cs` (8) and `TimeSlotPickerControl.xaml.cs` (7) have the same problem but
are outside the three screens — record as follow-up.

**verify** — on SavedTimetable, switching to dark repaints grid background, gridlines and blocks.

## Verification

```powershell
dotnet build TimetableScheduler/TimetableScheduler.sln -c Debug
dotnet test tests/TimetableScheduler.Data.Tests
dotnet test wpf/TimetableScheduler.Wpf.Tests
```

Contract tests assert on style and layout strings, so breakage is expected — update the pinned
assertions to the new values.

Pre-existing failures unrelated to this work (confirmed during plan 159): timetable default name
in `SchedulerAppContext`, manual-cross layout in `AutoScheduleSettingsPage`, `BrandPanel Height`
in `AppSidebar`, and WPF `ResultsViewTests` grid rendering. The `BrandPanel Height` one may
resolve here since step 5 rewrites the sidebar.

Manual pass: walk ProjectList → CourseManagement → SavedTimetable against the screenshots,
toggle dark and walk them again looking for un-themed white areas, then exercise the sidebar
compact toggle and narrow the window below 1100px for the master-detail adaptive triggers.

## Out of scope (follow-up)

- The other 20 screens — same tokens and patterns, repeated.
- 15 hardcoded colors in `ManualEditPage` / `TimeSlotPickerControl`.
- Unused assets: `Tables.xaml` (6 styles, while every page hand-rolls its list rows), the unused
  `SearchFilterBar` and `InspectorPanel` controls, and the un-keyed "inset spec block" Border
  duplicated in 19 places.
- Dead breadcrumb / step-indicator markup in the remaining 10 pages.
